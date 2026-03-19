using PesticideWeatherApp.Domain;
using PesticideWeatherApp.Infrastructure;

namespace PesticideWeatherApp.Tests;

public sealed class WeatherGraphicsBuilderTests
{
    private readonly WeatherGraphicsBuilder builder = new();

    [Fact]
    public void BuildCurrentGraphic_UsesRainSymbol_WhenRainRiskIsHigh()
    {
        var current = new CurrentConditions(72, 50, 8, null, "E", "Light rain expected", "Test", DateTimeOffset.Now, 60, true);

        var graphic = builder.BuildCurrentGraphic(current);

        Assert.Equal("RAIN", graphic.Symbol);
    }

    [Fact]
    public void BuildForecastGraphic_UsesHotSymbol_WhenForecastIsHot()
    {
        var graphic = builder.BuildForecastGraphic("Afternoon", "Sunny", 97, 5, 10);

        Assert.Equal("HOT", graphic.Symbol);
    }
}
