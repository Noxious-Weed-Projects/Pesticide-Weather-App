using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Application;

public sealed class WeatherDashboardService(
    ILocationService locationService,
    INwsWeatherService nwsWeatherService,
    IGeofenceService geofenceService,
    ICustomAlertService customAlertService,
    ISprayRuleEngine sprayRuleEngine,
    ISprayOutlookBuilder sprayOutlookBuilder,
    IWeatherGraphicsBuilder weatherGraphicsBuilder) : IWeatherDashboardService
{
    public async Task<DashboardLoadResult> LoadAsync(CancellationToken cancellationToken)
    {
        try
        {
            var locationResult = await locationService.GetCurrentLocationAsync(cancellationToken);
            if (locationResult.Availability != LocationAvailability.Success || locationResult.Coordinate is null)
            {
                return new DashboardLoadResult(DashboardStatus.LocationUnavailable, null, locationResult.Message);
            }

            var resolvedLocation = await nwsWeatherService.ResolveLocationAsync(locationResult.Coordinate, cancellationToken);
            var geofence = geofenceService.Evaluate(resolvedLocation);
            if (!geofence.IsAllowed)
            {
                return new DashboardLoadResult(DashboardStatus.OutOfArea, null, geofence.Message);
            }

            var currentConditionsTask = nwsWeatherService.GetCurrentConditionsAsync(resolvedLocation, cancellationToken);
            var hourlyForecastTask = nwsWeatherService.GetHourlyForecastAsync(resolvedLocation, cancellationToken);
            var dailyForecastTask = nwsWeatherService.GetDailyForecastAsync(resolvedLocation, cancellationToken);
            var alertsTask = nwsWeatherService.GetActiveAlertsAsync(resolvedLocation, cancellationToken);

            await Task.WhenAll(currentConditionsTask, hourlyForecastTask, dailyForecastTask, alertsTask);

            var currentConditions = await currentConditionsTask;
            var hourlyForecast = await hourlyForecastTask;
            var dailyForecast = await dailyForecastTask;
            var nwsAlerts = await alertsTask;
            var customAlerts = customAlertService.Evaluate(currentConditions, hourlyForecast);
            var sprayVerdict = sprayRuleEngine.Evaluate(currentConditions, hourlyForecast, nwsAlerts, resolvedLocation.Coordinate);
            var sprayOutlook = sprayOutlookBuilder.Build(sprayVerdict, hourlyForecast, nwsAlerts, resolvedLocation.Coordinate);

            var snapshot = new WeatherDashboardSnapshot(
                resolvedLocation,
                currentConditions,
                nwsAlerts,
                customAlerts,
                sprayVerdict,
                sprayOutlook,
                hourlyForecast,
                dailyForecast,
                weatherGraphicsBuilder.BuildCurrentGraphic(currentConditions),
                DateTimeOffset.Now);

            return new DashboardLoadResult(DashboardStatus.Ready, snapshot, "Forecast loaded for Rush County, Kansas.");
        }
        catch (Exception exception)
        {
            return new DashboardLoadResult(
                DashboardStatus.Error,
                null,
                $"Weather data could not be loaded from the NWS API. {exception.Message}");
        }
    }
}
