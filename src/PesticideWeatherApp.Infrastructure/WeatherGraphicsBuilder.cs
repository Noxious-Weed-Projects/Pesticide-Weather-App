using PesticideWeatherApp.Application;
using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Infrastructure;

public sealed class WeatherGraphicsBuilder : IWeatherGraphicsBuilder
{
    public WeatherGraphicDescriptor BuildCurrentGraphic(CurrentConditions currentConditions)
    {
        var background = "#DCEBFF";
        var accent = "#2C6EAF";
        var symbol = "MILD";

        if (currentConditions.TemperatureFahrenheit >= 90)
        {
            background = "#FFE6D8";
            accent = "#C95A1A";
            symbol = "HOT";
        }
        else if (currentConditions.TemperatureFahrenheit <= 50)
        {
            background = "#DDEEFF";
            accent = "#1F5E9F";
            symbol = "COLD";
        }

        if (currentConditions.WindSpeedMph > 15)
        {
            symbol = "WIND";
            accent = "#8E3A7A";
            background = "#F6E1F2";
        }

        if ((currentConditions.PrecipitationProbabilityPercent ?? 0) >= 45 || currentConditions.Summary.Contains("rain", StringComparison.OrdinalIgnoreCase))
        {
            symbol = "RAIN";
            accent = "#276678";
            background = "#D7F0F7";
        }

        var fillPercent = Math.Clamp((currentConditions.TemperatureFahrenheit + 10) / 120d, 0, 1);
        return new WeatherGraphicDescriptor("Current Conditions", symbol, background, accent, fillPercent, currentConditions.Summary);
    }

    public WeatherGraphicDescriptor BuildForecastGraphic(string label, string shortForecast, int temperatureFahrenheit, int? precipitationProbabilityPercent, double windSpeedMph)
    {
        var background = "#EFF3E7";
        var accent = "#557C3E";
        var symbol = "FAIR";

        if ((precipitationProbabilityPercent ?? 0) >= 45 || shortForecast.Contains("rain", StringComparison.OrdinalIgnoreCase) || shortForecast.Contains("showers", StringComparison.OrdinalIgnoreCase))
        {
            background = "#D8EEF6";
            accent = "#27718A";
            symbol = "RAIN";
        }
        else if (temperatureFahrenheit >= 90)
        {
            background = "#FFE7D7";
            accent = "#C36323";
            symbol = "HOT";
        }
        else if (temperatureFahrenheit <= 50)
        {
            background = "#E3EEFF";
            accent = "#2A5E98";
            symbol = "COLD";
        }
        else if (windSpeedMph > 15)
        {
            background = "#F4E4F1";
            accent = "#8D4380";
            symbol = "WIND";
        }

        var fillPercent = Math.Clamp((precipitationProbabilityPercent ?? temperatureFahrenheit) / 100d, 0, 1);
        return new WeatherGraphicDescriptor(label, symbol, background, accent, fillPercent, shortForecast);
    }
}
