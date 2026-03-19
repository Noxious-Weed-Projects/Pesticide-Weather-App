using PesticideWeatherApp.Application;
using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Infrastructure;

public sealed class GeofenceService : IGeofenceService
{
    public GeofenceEvaluation Evaluate(ResolvedLocation location)
    {
        if (location.IsRushCountyZone)
        {
            return new GeofenceEvaluation(
                true,
                $"GPS confirmed for {location.ForecastZoneName} ({location.ForecastZoneId}).",
                location);
        }

        return new GeofenceEvaluation(
            false,
            $"This app currently works only inside Rush County, Kansas (NWS zone KSZ046). Your device resolved to {location.ForecastZoneName} ({location.ForecastZoneId}).",
            location);
    }
}
