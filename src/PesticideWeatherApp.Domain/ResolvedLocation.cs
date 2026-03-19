namespace PesticideWeatherApp.Domain;

public sealed record ResolvedLocation(
    GeoCoordinate Coordinate,
    string ForecastOffice,
    string ForecastZoneId,
    string ForecastZoneName,
    string CountyZoneId,
    string CountyName,
    string ForecastUrl,
    string HourlyForecastUrl,
    string ObservationStationsUrl)
{
    public bool IsRushCountyZone => string.Equals(ForecastZoneId, "KSZ046", StringComparison.OrdinalIgnoreCase);
}
