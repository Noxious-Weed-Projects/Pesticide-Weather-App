namespace PesticideWeatherApp.Domain;

public sealed record CurrentConditions(
    double TemperatureFahrenheit,
    double? RelativeHumidityPercent,
    double WindSpeedMph,
    double? WindGustMph,
    string WindDirection,
    string Summary,
    string Source,
    DateTimeOffset Timestamp,
    int? PrecipitationProbabilityPercent,
    bool IsDaytime)
{
    public string TemperatureDisplay => $"{Math.Round(TemperatureFahrenheit):0} F";
    public string HumidityDisplay => RelativeHumidityPercent is null ? "N/A" : $"{Math.Round(RelativeHumidityPercent.Value):0}%";
    public string WindDisplay => WindSpeedMph <= 0.1 ? "Calm" : $"{Math.Round(WindSpeedMph):0} mph {WindDirection}";
    public string GustDisplay => WindGustMph is null ? "N/A" : $"{Math.Round(WindGustMph.Value):0} mph";
}
