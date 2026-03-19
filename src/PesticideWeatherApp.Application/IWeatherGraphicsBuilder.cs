using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Application;

public interface IWeatherGraphicsBuilder
{
    WeatherGraphicDescriptor BuildCurrentGraphic(CurrentConditions currentConditions);
    WeatherGraphicDescriptor BuildForecastGraphic(string label, string shortForecast, int temperatureFahrenheit, int? precipitationProbabilityPercent, double windSpeedMph);
}
