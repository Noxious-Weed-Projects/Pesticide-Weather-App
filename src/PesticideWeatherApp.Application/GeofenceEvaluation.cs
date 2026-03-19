using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Application;

public sealed record GeofenceEvaluation(
    bool IsAllowed,
    string Message,
    ResolvedLocation Location);
