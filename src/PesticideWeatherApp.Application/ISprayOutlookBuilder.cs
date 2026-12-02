using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Application;

public interface ISprayOutlookBuilder
{
    /// <summary>
    /// Grades each forecast hour and finds the next Go window. <paramref name="currentVerdict"/>
    /// decides whether a window is open now and supplies the current time.
    /// </summary>
    SprayOutlook Build(
        SprayVerdict currentVerdict,
        IReadOnlyList<HourlyForecastPoint> hourlyForecast,
        IReadOnlyList<NwsAlert> nwsAlerts,
        GeoCoordinate coordinate);
}
