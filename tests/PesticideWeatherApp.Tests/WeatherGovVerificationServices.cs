using System.Net.Http.Headers;
using System.Text.Json;
using PesticideWeatherApp.Application;
using PesticideWeatherApp.Domain;
using PesticideWeatherApp.Infrastructure;

namespace PesticideWeatherApp.Tests;

internal sealed class WeatherGovPublicPageClient(HttpClient httpClient, WeatherGovPublicPageParser parser)
{
    public async Task<WeatherGovSnapshot> GetSnapshotAsync(GeoCoordinate coordinate, CancellationToken cancellationToken)
    {
        var forecastUrl = BuildForecastPageUrl(coordinate);
        var hourlyGraphUrl = BuildHourlyGraphUrl(coordinate);

        var forecastPageHtml = await GetHtmlAsync(forecastUrl, cancellationToken);
        var hourlyGraphHtml = await GetHtmlAsync(hourlyGraphUrl, cancellationToken);

        return parser.Parse(forecastPageHtml, hourlyGraphHtml, forecastUrl, hourlyGraphUrl, DateTimeOffset.UtcNow);
    }

    private async Task<string> GetHtmlAsync(string url, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("PesticideWeatherApp", "1.0"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    private static string BuildForecastPageUrl(GeoCoordinate coordinate) =>
        $"https://forecast.weather.gov/MapClick.php?lat={coordinate.Latitude:F4}&lon={coordinate.Longitude:F4}";

    private static string BuildHourlyGraphUrl(GeoCoordinate coordinate) =>
        $"https://forecast.weather.gov/MapClick.php?lat={coordinate.Latitude:F4}&lon={coordinate.Longitude:F4}&unit=0&lg=english&FcstType=graphical";
}

internal sealed class WeatherGovSnapshotNormalizer
{
    private static readonly TimeZoneInfo CentralTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time");

    public NormalizedWeatherSnapshot NormalizeApiSnapshot(ApiWeatherSnapshot snapshot)
    {
        return new NormalizedWeatherSnapshot(
            "NWS API",
            new[]
            {
                snapshot.PointsUrl,
                snapshot.ForecastUrl,
                snapshot.HourlyForecastUrl,
                snapshot.AlertsUrl
            },
            new NormalizedCurrentConditions(
                NormalizeText(snapshot.CurrentConditions.Summary),
                NormalizeInteger(snapshot.CurrentConditions.TemperatureFahrenheit),
                NormalizeInteger(snapshot.CurrentConditions.RelativeHumidityPercent),
                NormalizeInteger(snapshot.CurrentConditions.WindSpeedMph),
                NormalizeDirection(snapshot.CurrentConditions.WindDirection),
                snapshot.CurrentConditions.Timestamp),
            snapshot.HourlyForecast
                .Select(point => new NormalizedHourlyForecastEntry(
                    ToLocalHour(point.StartTime),
                    point.TemperatureFahrenheit,
                    point.RelativeHumidityPercent,
                    NormalizeInteger(point.WindSpeedMph),
                    NormalizeDirection(point.WindDirection),
                    point.PrecipitationProbabilityPercent))
                .ToList(),
            snapshot.DailyForecast
                .Select(period => new NormalizedDailyForecastEntry(
                    NormalizeText(period.Name),
                    period.TemperatureFahrenheit,
                    NormalizeText(period.ShortForecast)))
                .ToList(),
            snapshot.ActiveAlerts
                .Select(alert => NormalizeAlert(alert.Headline))
                .Where(alert => alert.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList(),
            Array.Empty<string>());
    }

    public NormalizedWeatherSnapshot NormalizeWeatherGovSnapshot(WeatherGovSnapshot snapshot)
    {
        return new NormalizedWeatherSnapshot(
            "weather.gov",
            new[]
            {
                snapshot.ForecastPageUrl,
                snapshot.HourlyGraphUrl
            },
            snapshot.CurrentConditions is null
                ? null
                : new NormalizedCurrentConditions(
                    NormalizeText(snapshot.CurrentConditions.Summary),
                    snapshot.CurrentConditions.TemperatureFahrenheit,
                    snapshot.CurrentConditions.RelativeHumidityPercent,
                    snapshot.CurrentConditions.WindSpeedMph,
                    NormalizeDirection(snapshot.CurrentConditions.WindDirection),
                    snapshot.CurrentConditions.LastUpdated),
            snapshot.HourlyForecast
                .Select(point => new NormalizedHourlyForecastEntry(
                    ToLocalHour(point.LocalTime),
                    point.TemperatureFahrenheit,
                    point.RelativeHumidityPercent,
                    point.WindSpeedMph,
                    NormalizeDirection(point.WindDirection),
                    point.PrecipitationProbabilityPercent))
                .ToList(),
            snapshot.DailyForecast
                .Select(period => new NormalizedDailyForecastEntry(
                    NormalizeText(period.PeriodName),
                    period.TemperatureFahrenheit,
                    NormalizeText(period.Summary)))
                .ToList(),
            snapshot.ActiveAlertHeadlines
                .Select(NormalizeAlert)
                .Where(alert => alert.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList(),
            snapshot.ParserWarnings);
    }

    internal static string NormalizeText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value.Trim().ToLowerInvariant();
        normalized = normalized.Replace(" and ", " ", StringComparison.Ordinal);
        normalized = normalized.Replace("-", " ", StringComparison.Ordinal);
        normalized = string.Concat(normalized.Select(character => char.IsLetterOrDigit(character) || char.IsWhiteSpace(character) ? character : ' '));
        return string.Join(" ", normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    internal static string NormalizeAlert(string? value)
    {
        var normalized = NormalizeText(value);
        return normalized.Replace(" in effect", string.Empty, StringComparison.Ordinal);
    }

    internal static string NormalizeDirection(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return value.Trim().ToUpperInvariant() switch
        {
            "CALM" => "CALM",
            "NORTH" => "N",
            "SOUTH" => "S",
            "EAST" => "E",
            "WEST" => "W",
            _ => value.Trim().ToUpperInvariant()
        };
    }

    private static int? NormalizeInteger(double? value) => value is null ? null : (int)Math.Round(value.Value);

    private static DateTime ToLocalHour(DateTimeOffset value)
    {
        var local = TimeZoneInfo.ConvertTime(value, CentralTimeZone).DateTime;
        return new DateTime(local.Year, local.Month, local.Day, local.Hour, 0, 0, DateTimeKind.Unspecified);
    }
}

internal sealed class WeatherGovSnapshotComparer
{
    public ComparisonReport Compare(NormalizedWeatherSnapshot apiSnapshot, NormalizedWeatherSnapshot publicSnapshot)
    {
        var mismatches = new List<ComparisonMismatch>();
        var notes = new List<string>();
        notes.AddRange(publicSnapshot.Notes);
        notes.Add($"API current: {FormatCurrent(apiSnapshot.CurrentConditions)}");
        notes.Add($"Public current: {FormatCurrent(publicSnapshot.CurrentConditions)}");
        notes.Add($"API hourly: {FormatHourly(apiSnapshot.HourlyForecast)}");
        notes.Add($"Public hourly: {FormatHourly(publicSnapshot.HourlyForecast)}");
        notes.Add($"API daily: {FormatDaily(apiSnapshot.DailyForecast)}");
        notes.Add($"Public daily: {FormatDaily(publicSnapshot.DailyForecast)}");
        notes.Add($"API alerts: {FormatAlerts(apiSnapshot.ActiveAlerts)}");
        notes.Add($"Public alerts: {FormatAlerts(publicSnapshot.ActiveAlerts)}");

        CompareCurrentConditions(apiSnapshot.CurrentConditions, publicSnapshot.CurrentConditions, mismatches);
        CompareHourlyForecast(apiSnapshot.HourlyForecast, publicSnapshot.HourlyForecast, mismatches);
        CompareDailyForecast(apiSnapshot.DailyForecast, publicSnapshot.DailyForecast, mismatches);
        CompareAlerts(apiSnapshot.ActiveAlerts, publicSnapshot.ActiveAlerts, mismatches);

        var sourceUrls = apiSnapshot.SourceUrls.Concat(publicSnapshot.SourceUrls).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return new ComparisonReport(mismatches.Count == 0, sourceUrls, notes, mismatches);
    }

    private static void CompareCurrentConditions(
        NormalizedCurrentConditions? api,
        NormalizedCurrentConditions? publicSite,
        ICollection<ComparisonMismatch> mismatches)
    {
        if (publicSite is null)
        {
            mismatches.Add(new ComparisonMismatch("current", "section", "available", "missing", "parsing drift", "weather.gov current conditions section was not parsed."));
            return;
        }

        AddIfDifferent(mismatches, "current", "summary", api?.Summary, publicSite.Summary, comparer: (a, b) => a == b, "data mismatch", "Current summary should match after normalization.");
        AddIfDifferent(mismatches, "current", "temperature", FormatNullable(api?.TemperatureFahrenheit), FormatNullable(publicSite.TemperatureFahrenheit), comparer: (a, b) => a == b, "data mismatch", "Current temperature should match after whole-number normalization.");
        AddIfDifferent(mismatches, "current", "humidity", FormatNullable(api?.RelativeHumidityPercent), FormatNullable(publicSite.RelativeHumidityPercent), comparer: WithinTolerance(5), "data mismatch", "Humidity can drift slightly due to rounding.");
        AddIfDifferent(mismatches, "current", "windSpeed", FormatNullable(api?.WindSpeedMph), FormatNullable(publicSite.WindSpeedMph), comparer: WithinTolerance(5), "data mismatch", "Wind speed can drift slightly due to rounding.");
        AddIfDifferent(mismatches, "current", "windDirection", api?.WindDirection, publicSite.WindDirection, comparer: (a, b) => a == b, "data mismatch", "Wind direction should match after normalization.");

        if (api?.LastUpdated is not null && publicSite.LastUpdated is not null)
        {
            var diff = (api.LastUpdated.Value - publicSite.LastUpdated.Value).Duration();
            if (diff > TimeSpan.FromMinutes(90))
            {
                mismatches.Add(new ComparisonMismatch(
                    "current",
                    "lastUpdated",
                    api.LastUpdated.Value.ToString("u"),
                    publicSite.LastUpdated.Value.ToString("u"),
                    "data mismatch",
                    "Current observation timestamps drifted by more than 90 minutes."));
            }
        }
    }

    private static void CompareHourlyForecast(
        IReadOnlyList<NormalizedHourlyForecastEntry> apiEntries,
        IReadOnlyList<NormalizedHourlyForecastEntry> publicEntries,
        ICollection<ComparisonMismatch> mismatches)
    {
        if (apiEntries.Count == 0 && publicEntries.Count == 0)
        {
            return;
        }

        if (publicEntries.Count == 0)
        {
            mismatches.Add(new ComparisonMismatch("hourly", "section", "available", "missing", "site omission", "weather.gov hourly graph data was unavailable."));
            return;
        }

        var publicByHour = publicEntries.ToDictionary(entry => entry.LocalHour, entry => entry);

        foreach (var apiEntry in apiEntries.Take(6))
        {
            if (!publicByHour.TryGetValue(apiEntry.LocalHour, out var publicEntry))
            {
                mismatches.Add(new ComparisonMismatch(
                    "hourly",
                    apiEntry.LocalHour.ToString("yyyy-MM-dd HH:mm"),
                    "available",
                    "missing",
                    "site omission",
                    "weather.gov did not expose this hourly forecast bucket."));
                continue;
            }

            AddIfDifferent(mismatches, "hourly", $"{apiEntry.LocalHour:HH}:00 temperature", FormatNullable(apiEntry.TemperatureFahrenheit), FormatNullable(publicEntry.TemperatureFahrenheit), (a, b) => a == b, "data mismatch", "Hourly temperature should match after normalization.");
            AddIfDifferent(mismatches, "hourly", $"{apiEntry.LocalHour:HH}:00 humidity", FormatNullable(apiEntry.RelativeHumidityPercent), FormatNullable(publicEntry.RelativeHumidityPercent), WithinTolerance(5), "data mismatch", "Hourly humidity can drift slightly due to rounding.");
            AddIfDifferent(mismatches, "hourly", $"{apiEntry.LocalHour:HH}:00 windSpeed", FormatNullable(apiEntry.WindSpeedMph), FormatNullable(publicEntry.WindSpeedMph), WithinTolerance(5), "data mismatch", "Hourly wind speed can drift slightly due to rounding.");
            AddIfDifferent(mismatches, "hourly", $"{apiEntry.LocalHour:HH}:00 windDirection", apiEntry.WindDirection, publicEntry.WindDirection, (a, b) => a == b, "data mismatch", "Hourly wind direction should match after normalization.");
            AddIfDifferent(mismatches, "hourly", $"{apiEntry.LocalHour:HH}:00 precip", FormatNullable(apiEntry.PrecipitationProbabilityPercent), FormatNullable(publicEntry.PrecipitationProbabilityPercent), WithinTolerance(10), "data mismatch", "Precipitation probability can drift slightly between displays.");
        }
    }

    private static void CompareDailyForecast(
        IReadOnlyList<NormalizedDailyForecastEntry> apiEntries,
        IReadOnlyList<NormalizedDailyForecastEntry> publicEntries,
        ICollection<ComparisonMismatch> mismatches)
    {
        if (apiEntries.Count == 0 && publicEntries.Count == 0)
        {
            return;
        }

        if (publicEntries.Count == 0)
        {
            mismatches.Add(new ComparisonMismatch("daily", "section", "available", "missing", "parsing drift", "weather.gov extended forecast section was not parsed."));
            return;
        }

        var pairs = apiEntries.Take(4).Zip(publicEntries.Take(4));
        foreach (var (apiEntry, publicEntry) in pairs)
        {
            AddIfDifferent(mismatches, "daily", $"{apiEntry.PeriodName} period", apiEntry.PeriodName, publicEntry.PeriodName, (a, b) => a == b, "data mismatch", "Forecast period names should align.");
            AddIfDifferent(mismatches, "daily", $"{apiEntry.PeriodName} temperature", FormatNullable(apiEntry.TemperatureFahrenheit), FormatNullable(publicEntry.TemperatureFahrenheit), (a, b) => a == b, "data mismatch", "Daily temperatures should match after normalization.");
            AddIfDifferent(mismatches, "daily", $"{apiEntry.PeriodName} summary", apiEntry.Summary, publicEntry.Summary, (a, b) => a == b, "data mismatch", "Short forecast text should match after normalization.");
        }
    }

    private static void CompareAlerts(
        IReadOnlyList<string> apiAlerts,
        IReadOnlyList<string> publicAlerts,
        ICollection<ComparisonMismatch> mismatches)
    {
        foreach (var publicAlert in publicAlerts)
        {
            if (apiAlerts.Any(apiAlert => apiAlert.Contains(publicAlert, StringComparison.OrdinalIgnoreCase) || publicAlert.Contains(apiAlert, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            mismatches.Add(new ComparisonMismatch(
                "alerts",
                "headline",
                string.Join(", ", apiAlerts),
                publicAlert,
                "data mismatch",
                "Visible weather.gov alert headline did not overlap with any active NWS API alert."));
        }
    }

    private static void AddIfDifferent(
        ICollection<ComparisonMismatch> mismatches,
        string section,
        string field,
        string? apiValue,
        string? publicValue,
        Func<string, string, bool> comparer,
        string classification,
        string details)
    {
        var left = apiValue ?? string.Empty;
        var right = publicValue ?? string.Empty;

        if (comparer(left, right))
        {
            return;
        }

        mismatches.Add(new ComparisonMismatch(section, field, left, right, classification, details));
    }

    private static Func<string, string, bool> WithinTolerance(int tolerance)
    {
        return (left, right) =>
        {
            if (!int.TryParse(left, out var leftValue) || !int.TryParse(right, out var rightValue))
            {
                return string.Equals(left, right, StringComparison.Ordinal);
            }

            return Math.Abs(leftValue - rightValue) <= tolerance;
        };
    }

    private static string FormatNullable(int? value) => value?.ToString() ?? string.Empty;

    private static string FormatCurrent(NormalizedCurrentConditions? current)
    {
        if (current is null)
        {
            return "missing";
        }

        return $"summary={current.Summary}, temp={FormatNullable(current.TemperatureFahrenheit)}, humidity={FormatNullable(current.RelativeHumidityPercent)}, wind={FormatNullable(current.WindSpeedMph)} {current.WindDirection}, updated={(current.LastUpdated?.ToString("u") ?? "n/a")}";
    }

    private static string FormatHourly(IReadOnlyList<NormalizedHourlyForecastEntry> entries)
    {
        if (entries.Count == 0)
        {
            return "missing";
        }

        return string.Join(" | ", entries.Take(6).Select(entry =>
            $"{entry.LocalHour:MM-dd HH}: temp={FormatNullable(entry.TemperatureFahrenheit)}, rh={FormatNullable(entry.RelativeHumidityPercent)}, wind={FormatNullable(entry.WindSpeedMph)} {entry.WindDirection}, pop={FormatNullable(entry.PrecipitationProbabilityPercent)}"));
    }

    private static string FormatDaily(IReadOnlyList<NormalizedDailyForecastEntry> entries)
    {
        if (entries.Count == 0)
        {
            return "missing";
        }

        return string.Join(" | ", entries.Take(4).Select(entry =>
            $"{entry.PeriodName}: temp={FormatNullable(entry.TemperatureFahrenheit)}, summary={entry.Summary}"));
    }

    private static string FormatAlerts(IReadOnlyList<string> alerts) =>
        alerts.Count == 0 ? "none" : string.Join(", ", alerts);
}

internal sealed class WeatherGovLiveVerifier(
    INwsWeatherService nwsWeatherService,
    WeatherGovPublicPageClient publicPageClient,
    WeatherGovSnapshotNormalizer normalizer,
    WeatherGovSnapshotComparer comparer)
{
    public async Task<ComparisonReport> VerifyAsync(GeoCoordinate coordinate, CancellationToken cancellationToken)
    {
        var resolvedLocation = await nwsWeatherService.ResolveLocationAsync(coordinate, cancellationToken);
        var currentTask = nwsWeatherService.GetCurrentConditionsAsync(resolvedLocation, cancellationToken);
        var hourlyTask = nwsWeatherService.GetHourlyForecastAsync(resolvedLocation, cancellationToken);
        var dailyTask = nwsWeatherService.GetDailyForecastAsync(resolvedLocation, cancellationToken);
        var alertsTask = nwsWeatherService.GetActiveAlertsAsync(resolvedLocation, cancellationToken);
        var publicSnapshotTask = publicPageClient.GetSnapshotAsync(coordinate, cancellationToken);

        await Task.WhenAll(currentTask, hourlyTask, dailyTask, alertsTask, publicSnapshotTask);

        var apiSnapshot = new ApiWeatherSnapshot(
            $"https://api.weather.gov/points/{coordinate.Latitude:F4},{coordinate.Longitude:F4}",
            resolvedLocation.ForecastUrl,
            resolvedLocation.HourlyForecastUrl,
            $"https://api.weather.gov/alerts/active?zone={resolvedLocation.ForecastZoneId}",
            await currentTask,
            await hourlyTask,
            await dailyTask,
            await alertsTask);

        var normalizedApi = normalizer.NormalizeApiSnapshot(apiSnapshot);
        var normalizedPublic = normalizer.NormalizeWeatherGovSnapshot(await publicSnapshotTask);

        return comparer.Compare(normalizedApi, normalizedPublic);
    }

    public static WeatherGovLiveVerifier Create()
    {
        var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var weatherApiClient = new HttpClient
        {
            BaseAddress = new Uri("https://api.weather.gov/")
        };
        var publicPageClient = new HttpClient();

        return new WeatherGovLiveVerifier(
            new NwsWeatherService(weatherApiClient, jsonOptions, new WeatherGraphicsBuilder()),
            new WeatherGovPublicPageClient(publicPageClient, new WeatherGovPublicPageParser()),
            new WeatherGovSnapshotNormalizer(),
            new WeatherGovSnapshotComparer());
    }
}
