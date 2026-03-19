using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Application;

public interface IGeofenceService
{
    GeofenceEvaluation Evaluate(ResolvedLocation location);
}
