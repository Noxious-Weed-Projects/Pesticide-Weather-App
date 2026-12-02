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
    /// <summary>
    /// Grades a forecast hour as a stand-in for conditions now, when there is no current observation.
    /// Alerts, the rainfast window and the inversion period are checked against the current time,
    /// not the start of the hour.
    /// </summary>
    SprayVerdict EvaluateForecastNow(
        HourlyForecastPoint hour,
        IReadOnlyList<HourlyForecastPoint> hourlyForecast,
        IReadOnlyList<NwsAlert> nwsAlerts,
        GeoCoordinate coordinate);

    SprayVerdict EvaluateForecastHour(
        HourlyForecastPoint hour,
        IReadOnlyList<HourlyForecastPoint> hourlyForecast,
        IReadOnlyList<NwsAlert> nwsAlerts,
        GeoCoordinate coordinate);
}
