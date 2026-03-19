using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Application;

public interface ICustomAlertService
{
    IReadOnlyList<CustomOperationalAlert> Evaluate(CurrentConditions currentConditions, IReadOnlyList<HourlyForecastPoint> hourlyForecast);
}
