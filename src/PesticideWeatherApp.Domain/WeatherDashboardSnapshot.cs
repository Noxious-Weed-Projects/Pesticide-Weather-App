namespace PesticideWeatherApp.Domain;

public sealed record WeatherDashboardSnapshot(
    ResolvedLocation Location,
    CurrentConditions CurrentConditions,
    IReadOnlyList<NwsAlert> NwsAlerts,
    IReadOnlyList<CustomOperationalAlert> CustomAlerts,
    SprayVerdict SprayVerdict,
    SprayOutlook SprayOutlook,
    IReadOnlyList<HourlyForecastPoint> HourlyForecast,
    IReadOnlyList<ForecastPeriod> DailyForecast,
    WeatherGraphicDescriptor CurrentGraphic,
    DateTimeOffset GeneratedAt);
