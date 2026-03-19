namespace PesticideWeatherApp.Domain;

public sealed record HourlyForecastPoint(
    DateTimeOffset StartTime,
    DateTimeOffset EndTime,
    int TemperatureFahrenheit,
    int? RelativeHumidityPercent,
    int? PrecipitationProbabilityPercent,
    double WindSpeedMph,
    string WindDirection,
    string ShortForecast,
    WeatherGraphicDescriptor Graphic)
{
    public string TemperatureDisplay => $"{TemperatureFahrenheit} F";
    public string HourDisplay => $"{StartTime:h tt}";
    public string WindDisplay => WindSpeedMph <= 0.1 ? "Calm" : $"{Math.Round(WindSpeedMph):0} mph {WindDirection}";
}
