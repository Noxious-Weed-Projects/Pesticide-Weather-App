namespace PesticideWeatherApp.Domain;

public sealed record ForecastPeriod(
    string Name,
    DateTimeOffset StartTime,
    DateTimeOffset EndTime,
    bool IsDaytime,
    int TemperatureFahrenheit,
    string WindText,
    int? PrecipitationProbabilityPercent,
    string ShortForecast,
    string DetailedForecast,
    WeatherGraphicDescriptor Graphic)
{
    public string TemperatureDisplay => $"{TemperatureFahrenheit} F";
    public string PrecipitationDisplay => PrecipitationProbabilityPercent is null ? "N/A" : $"{PrecipitationProbabilityPercent}%";
    public string TimeRangeDisplay => $"{StartTime:ddd h tt} - {EndTime:h tt}";
}
