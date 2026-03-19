using PesticideWeatherApp.Application;
using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Tests;

public sealed class CustomAlertServiceTests
{
    private readonly CustomAlertService service = new(new WeatherAlertRuleOptions());

    [Fact]
    public void Evaluate_ReturnsRainHighTemperatureAndWindAlerts_WhenThresholdsAreMet()
    {
        var current = new CurrentConditions(95, 40, 18, 24, "S", "Hot and windy", "Test", DateTimeOffset.Now, 20, true);
        var hourly = new[]
        {
            new HourlyForecastPoint(
                DateTimeOffset.Now.AddHours(2),
                DateTimeOffset.Now.AddHours(3),
                89,
                50,
                70,
                12,
                "SE",
                "Chance Rain Showers",
                new WeatherGraphicDescriptor("Soon", "RAIN", "#D8EEF6", "#27718A", 0.7, "Chance Rain Showers"))
        };

        var alerts = service.Evaluate(current, hourly);

        Assert.Contains(alerts, alert => alert.Type == "temperature-high");
        Assert.Contains(alerts, alert => alert.Type == "wind-high");
        Assert.Contains(alerts, alert => alert.Type == "rain-approaching");
    }

    [Fact]
    public void Evaluate_ReturnsLowTemperatureAndCalmAlerts_WhenConditionsAreCoolAndStill()
    {
        var current = new CurrentConditions(42, 60, 2, null, "N", "Cold and calm", "Test", DateTimeOffset.Now, 10, false);

        var alerts = service.Evaluate(current, Array.Empty<HourlyForecastPoint>());

        Assert.Contains(alerts, alert => alert.Type == "temperature-low");
        Assert.Contains(alerts, alert => alert.Type == "wind-calm");
    }
}
