using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Application;

public sealed record DashboardLoadResult(
    DashboardStatus Status,
    WeatherDashboardSnapshot? Snapshot,
    string Message);
