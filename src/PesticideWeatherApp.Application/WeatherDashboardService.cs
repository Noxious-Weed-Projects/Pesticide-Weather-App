using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Application;

public sealed class WeatherDashboardService(
    ILocationService locationService,
    ISavedFieldStore savedFieldStore,
    INwsWeatherService nwsWeatherService,
    ISprayRuleEngine sprayRuleEngine,
    ISprayOutlookBuilder sprayOutlookBuilder,
    IWeatherGraphicsBuilder weatherGraphicsBuilder) : IWeatherDashboardService
{
    public async Task<DashboardLoadResult> LoadAsync(CancellationToken cancellationToken)
    {
        // Read once so the whole load is for one location even if the user switches part-way through.
        var field = savedFieldStore.ActiveField;

        try
        {
            GeoCoordinate coordinate;
            if (field is not null)
            {
                coordinate = field.Coordinate;
            }
            else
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

            var resolvedLocation = await nwsWeatherService.ResolveLocationAsync(coordinate, cancellationToken);

            var currentConditionsTask = nwsWeatherService.GetCurrentConditionsAsync(resolvedLocation, cancellationToken);
            var hourlyForecastTask = nwsWeatherService.GetHourlyForecastAsync(resolvedLocation, cancellationToken);
            var dailyForecastTask = nwsWeatherService.GetDailyForecastAsync(resolvedLocation, cancellationToken);
            var alertsTask = nwsWeatherService.GetActiveAlertsAsync(resolvedLocation, cancellationToken);

            await Task.WhenAll(currentConditionsTask, hourlyForecastTask, dailyForecastTask, alertsTask);

            var currentConditions = await currentConditionsTask;
            var hourlyForecast = await hourlyForecastTask;
            var dailyForecast = await dailyForecastTask;
            var nwsAlerts = await alertsTask;
            var sprayVerdict = sprayRuleEngine.Evaluate(currentConditions, hourlyForecast, nwsAlerts, resolvedLocation.Coordinate);
            var sprayOutlook = sprayOutlookBuilder.Build(sprayVerdict, hourlyForecast, nwsAlerts, resolvedLocation.Coordinate);

            var snapshot = new WeatherDashboardSnapshot(
                resolvedLocation,
                currentConditions,
                nwsAlerts,
                sprayVerdict,
                sprayOutlook,
                hourlyForecast,
                dailyForecast,
                weatherGraphicsBuilder.BuildCurrentGraphic(currentConditions),
                DateTimeOffset.Now,
                field);

            var place = field is null
                ? $"your location near {resolvedLocation.ForecastZoneName}"
                : $"{field.Name}, near {resolvedLocation.ForecastZoneName}";
            return new DashboardLoadResult(DashboardStatus.Ready, snapshot, $"Forecast loaded for {place}.");
        }
        catch (LocationOutsideServiceAreaException exception)
        {
            var where = field is null ? "Your device location" : $"\"{field.Name}\"";
            return new DashboardLoadResult(
                DashboardStatus.OutOfArea,
                null,
                $"{where} ({exception.Coordinate.DisplayLabel}) is outside the area served. Version 0.1 covers the United States only, where the National Weather Service provides forecasts. Choose another location under Locations.");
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
