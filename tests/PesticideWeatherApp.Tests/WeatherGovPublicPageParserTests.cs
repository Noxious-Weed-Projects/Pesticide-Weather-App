using System.Text;

namespace PesticideWeatherApp.Tests;

public sealed class WeatherGovPublicPageParserTests
{
    private readonly WeatherGovPublicPageParser parser = new();

    [Fact]
    public void Parse_ExtractsCurrentDailyAlertsAndHourlyForecast_FromFixtureHtml()
    {
        var mainHtml = ReadFixture("weathergov-main-sample.html");
        var hourlyHtml = ReadFixture("weathergov-graphical-sample.html");

        var snapshot = parser.Parse(
            mainHtml,
            hourlyHtml,
            "https://forecast.weather.gov/MapClick.php?lat=38.4704&lon=-99.3093",
            "https://forecast.weather.gov/MapClick.php?lat=38.4704&lon=-99.3093&FcstType=graphical",
            new DateTimeOffset(2026, 3, 20, 15, 30, 0, TimeSpan.Zero));

        Assert.NotNull(snapshot.CurrentConditions);
        Assert.Equal("Fair", snapshot.CurrentConditions!.Summary);
        Assert.Equal(63, snapshot.CurrentConditions.TemperatureFahrenheit);
        Assert.Equal(28, snapshot.CurrentConditions.RelativeHumidityPercent);
        Assert.Equal(10, snapshot.CurrentConditions.WindSpeedMph);
        Assert.Equal("NW", snapshot.CurrentConditions.WindDirection);
        Assert.Contains("Fire Weather Watch", snapshot.ActiveAlertHeadlines);
        Assert.Equal(2, snapshot.DailyForecast.Count);
        Assert.Equal("Today", snapshot.DailyForecast[0].PeriodName);
        Assert.Equal(89, snapshot.DailyForecast[0].TemperatureFahrenheit);
        Assert.Equal("Sunny", snapshot.DailyForecast[0].Summary);
        Assert.Equal(2, snapshot.HourlyForecast.Count);
        Assert.Equal(64, snapshot.HourlyForecast[0].TemperatureFahrenheit);
        Assert.Equal(33, snapshot.HourlyForecast[0].RelativeHumidityPercent);
        Assert.Equal("NNW", snapshot.HourlyForecast[0].WindDirection);
        Assert.Empty(snapshot.ParserWarnings);
    }

    [Fact]
    public void Parse_AddsWarnings_WhenMajorSectionsAreMissing()
    {
        var snapshot = parser.Parse(
            "<html><body><div>No weather content</div></body></html>",
            "<html><body><div>No hourly graph</div></body></html>",
            "https://example.test/forecast",
            "https://example.test/hourly",
            new DateTimeOffset(2026, 3, 20, 15, 30, 0, TimeSpan.Zero));

        Assert.Null(snapshot.CurrentConditions);
        Assert.Empty(snapshot.DailyForecast);
        Assert.Empty(snapshot.HourlyForecast);
        Assert.Contains(snapshot.ParserWarnings, warning => warning.Contains("Current conditions", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(snapshot.ParserWarnings, warning => warning.Contains("Seven-day forecast", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(snapshot.ParserWarnings, warning => warning.Contains("Hourly weather graph", StringComparison.OrdinalIgnoreCase));
    }

    private static string ReadFixture(string fileName)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", fileName);
        return File.ReadAllText(path, Encoding.UTF8);
    }
}
