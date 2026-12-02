namespace PesticideWeatherApp.Domain;

/// <summary>Everything loaded from the weather provider for one location in one go.</summary>
/// <param name="RetrievedAt">When the data was loaded from the provider.</param>
public sealed record WeatherReport(
    ResolvedLocation Location,
    CurrentConditions CurrentConditions,
    IReadOnlyList<HourlyForecastPoint> HourlyForecast,
    IReadOnlyList<ForecastPeriod> DailyForecast,
    IReadOnlyList<NwsAlert> NwsAlerts,
    DateTimeOffset RetrievedAt);
