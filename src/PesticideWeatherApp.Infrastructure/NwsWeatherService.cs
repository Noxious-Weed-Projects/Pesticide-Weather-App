using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using PesticideWeatherApp.Application;
using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Infrastructure;

public sealed class NwsWeatherService(
    HttpClient httpClient,
    JsonSerializerOptions jsonOptions,
    IWeatherGraphicsBuilder graphicsBuilder,
    TimeProvider? timeProvider = null,
    TimeSpan? retryDelay = null) : INwsWeatherService
{
    /// <summary>A station observation older than this no longer describes current conditions.</summary>
    public static readonly TimeSpan MaximumObservationAge = WeatherDashboardService.MaximumObservationAge;

    /// <summary>
    /// How long the station requests may take before the forecast stands in. Shorter than the
    /// overall request timeout so a hanging station service does not hold up the forecast and alerts.
    /// </summary>
    public static readonly TimeSpan ObservationTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Extra attempts after a server error or a failed connection. NWS often recovers on the next try.</summary>
    public const int MaximumRetries = 2;

    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;
    private readonly TimeSpan retryPause = retryDelay ?? TimeSpan.FromMilliseconds(600);

    private const string LiveObservationSource = "NWS live station observation";
    private const string HourlyForecastFallbackSource = "NWS hourly forecast fallback";

    // The 48-hour spray outlook, the hour already under way, and the rain look-ahead past the last hour.
    private const int HourlyPeriodsToLoad = 54;

    public async Task<ResolvedLocation> ResolveLocationAsync(GeoCoordinate coordinate, CancellationToken cancellationToken)
    {
        // Invariant formatting: a comma decimal separator would break the URL.
        var point = string.Create(CultureInfo.InvariantCulture, $"points/{coordinate.Latitude:F4},{coordinate.Longitude:F4}");

        NwsPointResponse payload;
        try
        {
            using var response = await SendAsync(point, cancellationToken);
            payload = await DeserializeAsync<NwsPointResponse>(response, cancellationToken);
        }
        catch (HttpRequestException exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            // NWS answers 404 for points it does not forecast for, which is everywhere outside the United States.
            throw new LocationOutsideServiceAreaException(coordinate);
        }

        var properties = payload.Properties ?? throw new InvalidOperationException("NWS point response did not include properties.");
        if (string.IsNullOrWhiteSpace(properties.Forecast) || string.IsNullOrWhiteSpace(properties.ForecastHourly))
        {
            // Offshore and other points NWS knows about but issues no land forecast for.
            throw new LocationOutsideServiceAreaException(coordinate);
        }

        var forecastZoneId = properties.ForecastZone?.Split('/').LastOrDefault() ?? string.Empty;
        var countyZoneId = properties.County?.Split('/').LastOrDefault() ?? string.Empty;

        return new ResolvedLocation(
            coordinate,
            properties.Cwa ?? "Unknown",
            forecastZoneId,
            properties.RelativeLocation?.Properties?.City is { Length: > 0 } city
                ? $"{city}, {properties.RelativeLocation.Properties.State}"
                : forecastZoneId,
            countyZoneId,
            countyZoneId,
            properties.Forecast,
            properties.ForecastHourly,
            properties.ObservationStations ?? throw new InvalidOperationException("NWS point response did not include observation stations URL."));
    }

    public async Task<CurrentConditions> GetCurrentConditionsAsync(ResolvedLocation location, CancellationToken cancellationToken)
    {
        var observed = await TryGetObservationAsync(location, cancellationToken);
        if (observed is not null)
        {
            return observed;
        }

        // No usable observation: the forecast for the hour under way stands in for it.
        var now = clock.GetUtcNow();
        var hourly = await GetHourlyForecastAsync(location, cancellationToken);
        var firstHour = hourly.FirstOrDefault(hour => hour.StartTime <= now && hour.EndTime > now)
            ?? hourly.FirstOrDefault()
            ?? throw new InvalidOperationException("Hourly forecast data was unavailable.");

        return new CurrentConditions(
            firstHour.TemperatureFahrenheit,
            firstHour.RelativeHumidityPercent,
            firstHour.WindSpeedMph,
            null,
            firstHour.WindDirection,
            firstHour.ShortForecast,
            FormatHourlyFallbackSource(location.ForecastZoneName),
            firstHour.StartTime,
            firstHour.PrecipitationProbabilityPercent,
            true,
            IsForecast: true);
    }

    /// <summary>
    /// The nearest station's latest observation, or null when it is missing, incomplete, too old to
    /// describe current conditions, or the station service is failing.
    /// </summary>
    private async Task<CurrentConditions?> TryGetObservationAsync(ResolvedLocation location, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(ObservationTimeout);

        try
        {
            var stationCollection = await GetStationsAsync(location.ObservationStationsUrl, limit.Token);
            var firstStation = stationCollection.Features?.FirstOrDefault()?.Properties?.StationIdentifier;
            if (string.IsNullOrWhiteSpace(firstStation))
            {
                return null;
            }

            using var response = await SendAsync($"stations/{firstStation}/observations/latest", limit.Token);
            var payload = await DeserializeAsync<NwsObservationResponse>(response, limit.Token);
            var properties = payload.Properties;

            // Wind is the first thing a spray decision needs; a report without it cannot be graded.
            if (properties?.Temperature?.Value is not { } temperature ||
                properties.WindSpeed?.Value is null ||
                properties.Timestamp is not { } timestamp ||
                clock.GetUtcNow() - timestamp > MaximumObservationAge)
            {
                return null;
            }

            return new CurrentConditions(
                CelsiusToFahrenheit(temperature),
                properties.RelativeHumidity?.Value,
                ToMilesPerHour(properties.WindSpeed),
                properties.WindGust?.Value is null ? null : ToMilesPerHour(properties.WindGust),
                DegreesToCardinal(properties.WindDirection?.Value),
                properties.TextDescription ?? "Current observation",
                FormatObservationSource(firstStation, location.ForecastZoneName),
                timestamp,
                null,
                true);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or InvalidOperationException)
        {
            // The forecast endpoints may still be working when the station service is not.
            return null;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // The station service did not answer in time; the caller did not cancel.
            return null;
        }
    }

    public async Task<IReadOnlyList<HourlyForecastPoint>> GetHourlyForecastAsync(ResolvedLocation location, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(location.HourlyForecastUrl, cancellationToken);
        var payload = await DeserializeAsync<NwsForecastResponse>(response, cancellationToken);

        return payload.Properties?.Periods?
            .Take(HourlyPeriodsToLoad)
            .Select(period => new HourlyForecastPoint(
                period.StartTime ?? DateTimeOffset.Now,
                period.EndTime ?? DateTimeOffset.Now.AddHours(1),
                period.Temperature ?? 0,
                ToNullableWholeNumber(period.RelativeHumidity?.Value),
                ToNullableWholeNumber(period.ProbabilityOfPrecipitation?.Value),
                ParseWindSpeed(period.WindSpeed),
                period.WindDirection ?? "N/A",
                period.ShortForecast ?? "Forecast unavailable",
                graphicsBuilder.BuildForecastGraphic(
                    period.Name ?? "Hour",
                    period.ShortForecast ?? "Forecast unavailable",
                    period.Temperature ?? 0,
                    ToNullableWholeNumber(period.ProbabilityOfPrecipitation?.Value),
                    ParseWindSpeed(period.WindSpeed))))
            .ToList() ?? [];
    }

    public async Task<IReadOnlyList<ForecastPeriod>> GetDailyForecastAsync(ResolvedLocation location, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(location.ForecastUrl, cancellationToken);
        var payload = await DeserializeAsync<NwsForecastResponse>(response, cancellationToken);

        return payload.Properties?.Periods?
            .Take(8)
            .Select(period => new ForecastPeriod(
                period.Name ?? "Period",
                period.StartTime ?? DateTimeOffset.Now,
                period.EndTime ?? DateTimeOffset.Now.AddHours(12),
                period.IsDaytime ?? true,
                period.Temperature ?? 0,
                ComposeWindText(ParseWindSpeed(period.WindSpeed), period.WindDirection),
                ToNullableWholeNumber(period.ProbabilityOfPrecipitation?.Value),
                period.ShortForecast ?? "Forecast unavailable",
                period.DetailedForecast ?? period.ShortForecast ?? "Forecast unavailable",
                graphicsBuilder.BuildForecastGraphic(
                    period.Name ?? "Period",
                    period.ShortForecast ?? "Forecast unavailable",
                    period.Temperature ?? 0,
                    ToNullableWholeNumber(period.ProbabilityOfPrecipitation?.Value),
                    ParseWindSpeed(period.WindSpeed))))
            .ToList() ?? [];
    }

    public async Task<IReadOnlyList<NwsAlert>> GetActiveAlertsAsync(ResolvedLocation location, CancellationToken cancellationToken)
    {
        using var response = await SendAsync($"alerts/active?zone={location.ForecastZoneId}", cancellationToken);
        var payload = await DeserializeAsync<NwsAlertsResponse>(response, cancellationToken);

        return payload.Features?
            .Select(feature => new NwsAlert(
                feature.Id ?? Guid.NewGuid().ToString("N"),
                feature.Properties?.Event ?? "Weather Alert",
                feature.Properties?.Headline ?? feature.Properties?.Event ?? "Weather Alert",
                MapSeverity(feature.Properties?.Severity),
                feature.Properties?.Urgency ?? "Unknown",
                // "effective" is when the alert was issued and "ends" is often absent, so prefer the
                // hazard's own start and fall back to the message expiry for its end.
                feature.Properties?.Onset ?? feature.Properties?.Effective,
                feature.Properties?.Ends ?? feature.Properties?.Expires,
                feature.Properties?.Description ?? "No description provided.",
                feature.Properties?.Instruction ?? "Monitor official NWS guidance."))
            .OrderByDescending(alert => alert.Severity)
            .ToList() ?? [];
    }

    private async Task<NwsStationCollectionResponse> GetStationsAsync(string url, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(url, cancellationToken);
        return await DeserializeAsync<NwsStationCollectionResponse>(response, cancellationToken);
    }

    /// <summary>Sends a GET for a relative or absolute NWS URL, trying again after a server error or failed connection.</summary>
    private async Task<HttpResponseMessage> SendAsync(string url, CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            var isLastAttempt = attempt >= MaximumRetries;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.UserAgent.Add(new ProductInfoHeaderValue("PesticideWeatherApp", "1.0"));
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/geo+json"));

                var response = await httpClient.SendAsync(request, cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    return response;
                }

                var status = response.StatusCode;
                response.Dispose();
                if ((int)status < 500 || isLastAttempt)
                {
                    throw new HttpRequestException($"NWS answered {(int)status} for {url}.", null, status);
                }
            }
            catch (HttpRequestException exception) when (exception.StatusCode is null && !isLastAttempt)
            {
                // The connection failed before NWS answered; try again.
            }

            await Task.Delay(retryPause * (attempt + 1), cancellationToken);
        }
    }

    private async Task<T> DeserializeAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await using var content = await response.Content.ReadAsStreamAsync(cancellationToken);
        var payload = await JsonSerializer.DeserializeAsync<T>(content, jsonOptions, cancellationToken);
        return payload ?? throw new InvalidOperationException("NWS returned an empty response.");
    }

    private static double CelsiusToFahrenheit(double value) => (value * 9d / 5d) + 32d;

    private static double ToMilesPerHour(QuantifiedValue? value)
    {
        if (value?.Value is null)
        {
            return 0;
        }

        return value.UnitCode switch
        {
            "wmoUnit:km_h-1" => value.Value.Value * 0.621371192d,
            "wmoUnit:kt" => value.Value.Value * 1.15077945d,
            _ => value.Value.Value * 2.23693629d
        };
    }

    private static string DegreesToCardinal(double? value)
    {
        if (value is null)
        {
            return "N/A";
        }

        var directions = new[] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
        var index = (int)Math.Round((((value.Value % 360) + 360) % 360) / 45, MidpointRounding.AwayFromZero) % 8;
        return directions[index];
    }

    private static double ParseWindSpeed(string? windSpeed)
    {
        if (string.IsNullOrWhiteSpace(windSpeed))
        {
            return 0;
        }

        var parts = windSpeed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return 0;
        }

        var numericToken = parts[0];
        if (numericToken.Contains('-'))
        {
            var range = numericToken.Split('-', StringSplitOptions.RemoveEmptyEntries);
            if (range.Length == 2 &&
                double.TryParse(range[0], out var low) &&
                double.TryParse(range[1], out var high))
            {
                return (low + high) / 2d;
            }
        }

        return double.TryParse(numericToken, out var value) ? value : 0;
    }

    private static int? ToNullableWholeNumber(double? value)
    {
        return value is null ? null : (int)Math.Round(value.Value);
    }

    private static string ComposeWindText(double windSpeedMph, string? windDirection)
    {
        return windSpeedMph <= 0.1 ? "Calm" : $"{Math.Round(windSpeedMph):0} mph {windDirection}";
    }

    private static string FormatObservationSource(string stationIdentifier, string cityName)
    {
        var citySuffix = FormatCitySuffix(cityName);
        return string.IsNullOrWhiteSpace(stationIdentifier)
            ? $"{LiveObservationSource}{citySuffix}"
            : $"{LiveObservationSource} ({stationIdentifier}){citySuffix}";
    }

    private static string FormatHourlyFallbackSource(string cityName) =>
        $"{HourlyForecastFallbackSource}{FormatCitySuffix(cityName)} because no station observation was available";

    private static string FormatCitySuffix(string cityName) =>
        string.IsNullOrWhiteSpace(cityName) ? string.Empty : $" from {cityName}";

    private static AlertSeverity MapSeverity(string? severity) =>
        severity?.ToLowerInvariant() switch
        {
            "extreme" => AlertSeverity.Critical,
            "severe" => AlertSeverity.Warning,
            "moderate" => AlertSeverity.Advisory,
            _ => AlertSeverity.Information
        };

    private sealed record NwsPointResponse([property: JsonPropertyName("properties")] NwsPointProperties? Properties);

    private sealed record NwsPointProperties(
        [property: JsonPropertyName("cwa")] string? Cwa,
        [property: JsonPropertyName("forecast")] string? Forecast,
        [property: JsonPropertyName("forecastHourly")] string? ForecastHourly,
        [property: JsonPropertyName("forecastZone")] string? ForecastZone,
        [property: JsonPropertyName("county")] string? County,
        [property: JsonPropertyName("observationStations")] string? ObservationStations,
        [property: JsonPropertyName("relativeLocation")] NwsRelativeLocation? RelativeLocation);

    private sealed record NwsRelativeLocation([property: JsonPropertyName("properties")] NwsRelativeLocationProperties? Properties);

    private sealed record NwsRelativeLocationProperties(
        [property: JsonPropertyName("city")] string? City,
        [property: JsonPropertyName("state")] string? State);

    private sealed record NwsForecastResponse([property: JsonPropertyName("properties")] NwsForecastProperties? Properties);

    private sealed record NwsForecastProperties([property: JsonPropertyName("periods")] List<NwsForecastPeriod>? Periods);

    private sealed record NwsForecastPeriod(
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("startTime")] DateTimeOffset? StartTime,
        [property: JsonPropertyName("endTime")] DateTimeOffset? EndTime,
        [property: JsonPropertyName("isDaytime")] bool? IsDaytime,
        [property: JsonPropertyName("temperature")] int? Temperature,
        [property: JsonPropertyName("windSpeed")] string? WindSpeed,
        [property: JsonPropertyName("windDirection")] string? WindDirection,
        [property: JsonPropertyName("shortForecast")] string? ShortForecast,
        [property: JsonPropertyName("detailedForecast")] string? DetailedForecast,
        [property: JsonPropertyName("probabilityOfPrecipitation")] QuantifiedValue? ProbabilityOfPrecipitation,
        [property: JsonPropertyName("relativeHumidity")] QuantifiedValue? RelativeHumidity);

    private sealed record NwsAlertsResponse([property: JsonPropertyName("features")] List<NwsAlertFeature>? Features);

    private sealed record NwsAlertFeature(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("properties")] NwsAlertProperties? Properties);

    private sealed record NwsAlertProperties(
        [property: JsonPropertyName("event")] string? Event,
        [property: JsonPropertyName("headline")] string? Headline,
        [property: JsonPropertyName("severity")] string? Severity,
        [property: JsonPropertyName("urgency")] string? Urgency,
        [property: JsonPropertyName("effective")] DateTimeOffset? Effective,
        [property: JsonPropertyName("onset")] DateTimeOffset? Onset,
        [property: JsonPropertyName("ends")] DateTimeOffset? Ends,
        [property: JsonPropertyName("expires")] DateTimeOffset? Expires,
        [property: JsonPropertyName("description")] string? Description,
        [property: JsonPropertyName("instruction")] string? Instruction);

    private sealed record NwsStationCollectionResponse([property: JsonPropertyName("features")] List<NwsStationFeature>? Features);

    private sealed record NwsStationFeature([property: JsonPropertyName("properties")] NwsStationProperties? Properties);

    private sealed record NwsStationProperties([property: JsonPropertyName("stationIdentifier")] string? StationIdentifier);

    private sealed record NwsObservationResponse([property: JsonPropertyName("properties")] NwsObservationProperties? Properties);

    private sealed record NwsObservationProperties(
        [property: JsonPropertyName("timestamp")] DateTimeOffset? Timestamp,
        [property: JsonPropertyName("textDescription")] string? TextDescription,
        [property: JsonPropertyName("temperature")] QuantifiedValue? Temperature,
        [property: JsonPropertyName("windSpeed")] QuantifiedValue? WindSpeed,
        [property: JsonPropertyName("windDirection")] QuantifiedValue? WindDirection,
        [property: JsonPropertyName("windGust")] QuantifiedValue? WindGust,
        [property: JsonPropertyName("relativeHumidity")] QuantifiedValue? RelativeHumidity);

    private sealed record QuantifiedValue(
        [property: JsonPropertyName("value")] double? Value,
        [property: JsonPropertyName("unitCode")] string? UnitCode);
}
