using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Application;

public interface INwsWeatherService
{
    Task<ResolvedLocation> ResolveLocationAsync(GeoCoordinate coordinate, CancellationToken cancellationToken);
    Task<CurrentConditions> GetCurrentConditionsAsync(ResolvedLocation location, CancellationToken cancellationToken);
    Task<IReadOnlyList<HourlyForecastPoint>> GetHourlyForecastAsync(ResolvedLocation location, CancellationToken cancellationToken);
    Task<IReadOnlyList<ForecastPeriod>> GetDailyForecastAsync(ResolvedLocation location, CancellationToken cancellationToken);
    Task<IReadOnlyList<NwsAlert>> GetActiveAlertsAsync(ResolvedLocation location, CancellationToken cancellationToken);
}
