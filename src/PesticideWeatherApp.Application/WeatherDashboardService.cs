using System.Text.Json;
using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Application;

public sealed class WeatherDashboardService(
    ILocationService locationService,
    ISavedFieldStore savedFieldStore,
    INwsWeatherService nwsWeatherService,
    ISprayRuleEngine sprayRuleEngine,
    ISprayOutlookBuilder sprayOutlookBuilder,
    IWeatherGraphicsBuilder weatherGraphicsBuilder,
    IWeatherReportCache reportCache,
    TimeProvider timeProvider) : IWeatherDashboardService
{
    /// <summary>Saved data older than this is not shown at all.</summary>
    public static readonly TimeSpan MaximumSavedDataAge = TimeSpan.FromHours(12);

    /// <summary>
    /// How long after it was saved an observation may still be graded as "now". Past this, the saved
    /// forecast for the current hour is graded instead and the verdict is held at Caution or worse.
    /// </summary>
    public static readonly TimeSpan SavedObservationFreshFor = TimeSpan.FromMinutes(60);

    /// <summary>A station observation taken longer ago than this no longer describes current conditions.</summary>
    public static readonly TimeSpan MaximumObservationAge = TimeSpan.FromMinutes(90);

    /// <summary>Saved data for the device's location is only used this close to where it was loaded.</summary>
    public const double DeviceSavedDataRangeMiles = 10;

    private const string DeviceLocationKey = "device";

    public async Task<DashboardLoadResult> LoadAsync(CancellationToken cancellationToken)
    {
        // Read once so the whole load is for one location even if the user switches part-way through.
        var field = savedFieldStore.ActiveField;
        GeoCoordinate? coordinate = field?.Coordinate;

        try
        {
            if (coordinate is null)
            {
                var locationResult = await locationService.GetCurrentLocationAsync(cancellationToken);
                if (locationResult.Availability != LocationAvailability.Success || locationResult.Coordinate is null)
                {
                    return new DashboardLoadResult(
                        DashboardStatus.LocationUnavailable,
                        null,
                        $"{locationResult.Message} You can also pick or add a saved field under Locations.");
                }

                coordinate = locationResult.Coordinate;
            }

            var report = await FetchAsync(coordinate, cancellationToken);
            reportCache.Save(LocationKey(field), report);

            var graded = Grade(report, report.RetrievedAt, savedAge: null)
                ?? throw new InvalidOperationException("The forecast does not cover the current hour.");
            var snapshot = BuildSnapshot(report, graded.Conditions, graded.Verdict, field, savedDataReason: null);

            var place = field is null
                ? $"your location near {report.Location.ForecastZoneName}"
                : $"{field.Name}, near {report.Location.ForecastZoneName}";
            return new DashboardLoadResult(DashboardStatus.Ready, snapshot, $"Forecast loaded for {place}.");
        }
        catch (LocationOutsideServiceAreaException exception)
        {
            var where = field is null ? "Your device location" : $"\"{field.Name}\"";
            return new DashboardLoadResult(
                DashboardStatus.OutOfArea,
                null,
                $"{where} ({exception.Coordinate.DisplayLabel}) is outside the area served. This version covers the United States only, where the National Weather Service provides forecasts. Choose another location under Locations.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return LoadSaved(field, coordinate, DescribeFailure(exception));
        }
    }

    private async Task<WeatherReport> FetchAsync(GeoCoordinate coordinate, CancellationToken cancellationToken)
    {
        var resolvedLocation = await nwsWeatherService.ResolveLocationAsync(coordinate, cancellationToken);

        var currentConditionsTask = nwsWeatherService.GetCurrentConditionsAsync(resolvedLocation, cancellationToken);
        var hourlyForecastTask = nwsWeatherService.GetHourlyForecastAsync(resolvedLocation, cancellationToken);
        var dailyForecastTask = nwsWeatherService.GetDailyForecastAsync(resolvedLocation, cancellationToken);
        var alertsTask = nwsWeatherService.GetActiveAlertsAsync(resolvedLocation, cancellationToken);

        await Task.WhenAll(currentConditionsTask, hourlyForecastTask, dailyForecastTask, alertsTask);

        return new WeatherReport(
            resolvedLocation,
            await currentConditionsTask,
            await hourlyForecastTask,
            await dailyForecastTask,
            await alertsTask,
            timeProvider.GetLocalNow());
    }

    /// <summary>Falls back to the last good result for the location when fresh data cannot be loaded.</summary>
    private DashboardLoadResult LoadSaved(SavedField? field, GeoCoordinate? coordinate, string failure)
    {
        var saved = reportCache.Find(LocationKey(field));

        // The device may have moved since its last good result; a field never moves.
        if (saved is null ||
            coordinate is null ||
            (field is null && saved.Location.Coordinate.DistanceMilesTo(coordinate) > DeviceSavedDataRangeMiles))
        {
            return new DashboardLoadResult(DashboardStatus.Error, null, $"{failure} No saved data is available for this location.");
        }

        var now = timeProvider.GetLocalNow();
        var savedAt = saved.RetrievedAt.ToOffset(now.Offset);
        var age = now - saved.RetrievedAt;
        if (age < TimeSpan.Zero)
        {
            // The clock was set back since the data was saved, so its real age is unknown.
            return TooOld();
        }

        if (age > MaximumSavedDataAge)
        {
            return TooOld();
        }

        try
        {
            return Grade(saved, now, age) is { } graded
                ? Ready(graded.Conditions, graded.Verdict)
                : new DashboardLoadResult(
                    DashboardStatus.Error,
                    null,
                    $"{failure} The saved data for this location does not cover the current hour and could not be used.");
        }
        catch (Exception)
        {
            // Saved data that cannot be graded is no better than no saved data.
            return new DashboardLoadResult(DashboardStatus.Error, null, $"{failure} The saved data for this location could not be used.");
        }

        DashboardLoadResult Ready(CurrentConditions conditions, SprayVerdict verdict)
        {
            var snapshot = BuildSnapshot(saved, conditions, verdict, field, failure);
            return new DashboardLoadResult(
                DashboardStatus.Ready,
                snapshot,
                $"{failure} Showing the data saved at {FormatSavedTime(savedAt, now)}.");
        }

        DashboardLoadResult TooOld() =>
            new(
                DashboardStatus.Error,
                null,
                $"{failure} The saved data for this location is from {FormatSavedTime(savedAt, now)} and is too old to use.");
    }

    private WeatherDashboardSnapshot BuildSnapshot(
        WeatherReport report,
        CurrentConditions currentConditions,
        SprayVerdict sprayVerdict,
        SavedField? field,
        string? savedDataReason)
    {
        var sprayOutlook = sprayOutlookBuilder.Build(sprayVerdict, report.HourlyForecast, report.NwsAlerts, report.Location.Coordinate);

        return new WeatherDashboardSnapshot(
            report.Location,
            currentConditions,
            report.NwsAlerts,
            sprayVerdict,
            sprayOutlook,
            report.HourlyForecast,
            report.DailyForecast,
            weatherGraphicsBuilder.BuildCurrentGraphic(currentConditions),
            report.RetrievedAt,
            field,
            savedDataReason);
    }

    /// <summary>
    /// Grades a report as of <paramref name="now"/>. A recent station observation is graded as measured.
    /// Otherwise the forecast for the hour under way stands in, and because a forecast is not a
    /// measurement the verdict is held at Caution or worse. Returns null when the report has neither.
    /// </summary>
    /// <param name="savedAge">How long ago the report was saved, or null for a report just loaded.</param>
    private Graded? Grade(WeatherReport report, DateTimeOffset now, TimeSpan? savedAge)
    {
        var conditions = report.CurrentConditions;
        var coordinate = report.Location.Coordinate;

        var observationIsCurrent =
            !conditions.IsForecast &&
            now - conditions.Timestamp <= MaximumObservationAge &&
            (savedAge is null || savedAge <= SavedObservationFreshFor);
        if (observationIsCurrent)
        {
            return new Graded(conditions, sprayRuleEngine.Evaluate(conditions, report.HourlyForecast, report.NwsAlerts, coordinate));
        }

        var currentHour = report.HourlyForecast.FirstOrDefault(hour => hour.StartTime <= now && hour.EndTime > now);
        if (currentHour is null)
        {
            return null;
        }

        var savedAt = report.RetrievedAt.ToOffset(now.Offset);
        var source = savedAge is null
            ? $"NWS hourly forecast for {report.Location.ForecastZoneName}; no current station observation"
            : $"NWS hourly forecast saved at {savedAt:h:mm tt}; no current observation";
        var forecastConditions = new CurrentConditions(
            currentHour.TemperatureFahrenheit,
            currentHour.RelativeHumidityPercent,
            currentHour.WindSpeedMph,
            null,
            currentHour.WindDirection,
            currentHour.ShortForecast,
            source,
            currentHour.StartTime,
            currentHour.PrecipitationProbabilityPercent,
            conditions.IsDaytime,
            IsForecast: true);

        var caution = savedAge is { } age && age > SavedObservationFreshFor
            ? new SprayFactorResult(
                "data-age",
                "Data age",
                SprayStatus.Caution,
                $"Weather data is {SprayWindowDescriber.FormatDuration(age)} old. This is the forecast saved at {FormatSavedTime(savedAt, now)}, not a current observation, and alerts issued since then are not included.",
                null,
                string.Empty)
            : new SprayFactorResult(
                "no-observation",
                "Current observation",
                SprayStatus.Caution,
                "No current station observation is available. This is the forecast for this hour, not a measurement, and gusts are not included.",
                null,
                string.Empty);

        var verdict = sprayRuleEngine.EvaluateForecastNow(currentHour, report.HourlyForecast, report.NwsAlerts, coordinate);
        return new Graded(forecastConditions, WithCaution(verdict, caution));
    }

    private static SprayVerdict WithCaution(SprayVerdict verdict, SprayFactorResult caution)
    {
        var factors = verdict.Factors
            .Append(caution)
            .OrderByDescending(factor => factor.Status)
            .ThenBy(factor => factor.Title, StringComparer.Ordinal)
            .ToList();

        return verdict with { Status = factors[0].Status, Factors = factors };
    }

    private sealed record Graded(CurrentConditions Conditions, SprayVerdict Verdict);

    private static string LocationKey(SavedField? field) =>
        field is null ? DeviceLocationKey : $"field:{field.Id}";

    private static string FormatSavedTime(DateTimeOffset savedAt, DateTimeOffset now) =>
        savedAt.Date == now.Date ? $"{savedAt:h:mm tt}" : $"{savedAt:h:mm tt} on {savedAt:dddd}";

    private static string DescribeFailure(Exception exception) =>
        exception switch
        {
            HttpRequestException { StatusCode: null } =>
                "The National Weather Service could not be reached. Check the internet connection.",
            HttpRequestException { StatusCode: { } status } when (int)status >= 500 =>
                $"The National Weather Service is having problems (error {(int)status}).",
            HttpRequestException { StatusCode: { } status } =>
                $"The National Weather Service refused the request (error {(int)status}).",
            OperationCanceledException or TimeoutException =>
                "The National Weather Service did not answer in time.",
            JsonException or InvalidOperationException =>
                "The National Weather Service sent data that could not be read.",
            _ => $"Weather data could not be loaded. {exception.Message}"
        };
}
