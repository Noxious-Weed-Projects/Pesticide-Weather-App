namespace PesticideWeatherApp.Domain;

/// <param name="IsForecast">
/// True when no usable station observation was available and these values are the forecast for the
/// hour under way. Forecast values are not a measurement and must not be graded as one.
/// </param>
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
    bool IsDaytime,
    bool IsForecast = false)
{
    public string TemperatureDisplay => $"{Math.Round(TemperatureFahrenheit):0} F";
    public string HumidityDisplay => RelativeHumidityPercent is null ? "N/A" : $"{Math.Round(RelativeHumidityPercent.Value):0}%";
    public string WindDisplay => WindSpeedMph <= 0.1 ? "Calm" : $"{Math.Round(WindSpeedMph):0} mph {WindDirection}";
    public string GustDisplay => WindGustMph is null ? "N/A" : $"{Math.Round(WindGustMph.Value):0} mph";
}
