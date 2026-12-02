namespace PesticideWeatherApp.Domain;

/// <param name="GeneratedAt">When the weather data was loaded from the provider. For saved data this is in the past.</param>
/// <param name="SavedDataReason">
/// Null when the data was just loaded. Otherwise the data is the last good result saved on this device,
/// and this says why fresh data could not be loaded.
/// </param>
public sealed record WeatherDashboardSnapshot(
    ResolvedLocation Location,
    CurrentConditions CurrentConditions,
    IReadOnlyList<NwsAlert> NwsAlerts,
    SprayVerdict SprayVerdict,
    SprayOutlook SprayOutlook,
    IReadOnlyList<HourlyForecastPoint> HourlyForecast,
    IReadOnlyList<ForecastPeriod> DailyForecast,
    WeatherGraphicDescriptor CurrentGraphic,
    DateTimeOffset GeneratedAt,
    SavedField? Field,
    string? SavedDataReason = null)
{
    public bool IsSavedData => SavedDataReason is not null;
}
