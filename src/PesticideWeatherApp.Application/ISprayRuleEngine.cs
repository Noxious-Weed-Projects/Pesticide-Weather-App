using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Application;

public interface ISprayRuleEngine
{
    SprayVerdict Evaluate(
        CurrentConditions currentConditions,
        IReadOnlyList<HourlyForecastPoint> hourlyForecast,
        IReadOnlyList<NwsAlert> nwsAlerts,
        GeoCoordinate coordinate);
}
