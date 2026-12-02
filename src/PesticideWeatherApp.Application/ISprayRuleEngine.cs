using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Application;

public interface ISprayRuleEngine
{
    /// <summary>Grades the conditions being observed now.</summary>
    SprayVerdict Evaluate(
        CurrentConditions currentConditions,
        IReadOnlyList<HourlyForecastPoint> hourlyForecast,
        IReadOnlyList<NwsAlert> nwsAlerts,
        GeoCoordinate coordinate);

    /// <summary>
    /// Grades one forecast hour as of its start time. <paramref name="hourlyForecast"/> is the full
    /// forecast, used to look ahead for rain inside the rainfast window.
    /// </summary>
    SprayVerdict EvaluateForecastHour(
        HourlyForecastPoint hour,
        IReadOnlyList<HourlyForecastPoint> hourlyForecast,
        IReadOnlyList<NwsAlert> nwsAlerts,
        GeoCoordinate coordinate);
}
