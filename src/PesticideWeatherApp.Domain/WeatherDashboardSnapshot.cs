namespace PesticideWeatherApp.Domain;

public sealed record WeatherDashboardSnapshot(
    ResolvedLocation Location,
    CurrentConditions CurrentConditions,
    IReadOnlyList<NwsAlert> NwsAlerts,
    IReadOnlyList<CustomOperationalAlert> CustomAlerts,
    SprayVerdict SprayVerdict,
    IReadOnlyList<HourlyForecastPoint> HourlyForecast,
    IReadOnlyList<ForecastPeriod> DailyForecast,
    WeatherGraphicDescriptor CurrentGraphic,
    DateTimeOffset GeneratedAt);
