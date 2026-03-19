using PesticideWeatherApp.Domain;
using PesticideWeatherApp.Infrastructure;

namespace PesticideWeatherApp.Tests;

public sealed class GeofenceServiceTests
{
    private readonly GeofenceService service = new();

    [Fact]
    public void Evaluate_AllowsRushCountyZone()
    {
        var location = CreateLocation("KSZ046", "Rush Center, KS");

        var result = service.Evaluate(location);

        Assert.True(result.IsAllowed);
    }

    [Fact]
    public void Evaluate_BlocksOutsideZones()
    {
        var location = CreateLocation("KSZ061", "Wichita, KS");

        var result = service.Evaluate(location);

        Assert.False(result.IsAllowed);
        Assert.Contains("KSZ046", result.Message);
    }

    private static ResolvedLocation CreateLocation(string zoneId, string zoneName)
    {
        return new ResolvedLocation(
            new GeoCoordinate(38.4704, -99.3093),
            "DDC",
            zoneId,
            zoneName,
            "KSC165",
            "Rush County",
            "https://api.weather.gov/gridpoints/DDC/1,1/forecast",
            "https://api.weather.gov/gridpoints/DDC/1,1/forecast/hourly",
            "https://api.weather.gov/points/38.4704,-99.3093/stations");
    }
}
