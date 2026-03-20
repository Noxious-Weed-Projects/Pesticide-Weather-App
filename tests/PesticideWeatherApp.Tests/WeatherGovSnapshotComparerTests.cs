using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Tests;

public sealed class WeatherGovSnapshotComparerTests
{
    private readonly WeatherGovSnapshotNormalizer normalizer = new();
    private readonly WeatherGovSnapshotComparer comparer = new();

    [Fact]
    public void Compare_IgnoresFormattingAndAlertOrderingDifferences()
    {
        var apiSnapshot = new ApiWeatherSnapshot(
            "https://api.weather.gov/points/38.4704,-99.3093",
            "https://api.weather.gov/gridpoints/DDC/31,80/forecast",
            "https://api.weather.gov/gridpoints/DDC/31,80/forecast/hourly",
            "https://api.weather.gov/alerts/active?zone=KSZ046",
            new CurrentConditions(63.4, 28, 10.1, null, "NW", "Fair", "api", new DateTimeOffset(2026, 3, 20, 14, 56, 0, TimeSpan.FromHours(-5)), null, true),
            new[]
            {
                new HourlyForecastPoint(new DateTimeOffset(2026, 3, 20, 15, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 3, 20, 16, 0, 0, TimeSpan.Zero), 64, 33, 0, 13, "NNW", "Sunny", DummyGraphic()),
                new HourlyForecastPoint(new DateTimeOffset(2026, 3, 20, 16, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 3, 20, 17, 0, 0, TimeSpan.Zero), 71, 27, 0, 14, "N", "Sunny", DummyGraphic())
            },
            new[]
            {
                new ForecastPeriod("Today", DateTimeOffset.Now, DateTimeOffset.Now.AddHours(12), true, 89, "10 mph N", 0, "Sunny", "Sunny", DummyGraphic()),
                new ForecastPeriod("Tonight", DateTimeOffset.Now.AddHours(12), DateTimeOffset.Now.AddHours(24), false, 47, "6 mph NNE", 0, "Mostly Clear", "Mostly clear", DummyGraphic())
            },
            new[]
            {
                new NwsAlert("1", "Fire Weather Watch", "Fire Weather Watch", AlertSeverity.Warning, "Future", null, null, string.Empty, string.Empty),
                new NwsAlert("2", "Hazardous Weather Outlook", "Hazardous Weather Outlook", AlertSeverity.Information, "Future", null, null, string.Empty, string.Empty)
            });

        var publicSnapshot = new WeatherGovSnapshot(
            "https://forecast.weather.gov/MapClick.php?lat=38.4704&lon=-99.3093",
            "https://forecast.weather.gov/MapClick.php?lat=38.4704&lon=-99.3093&FcstType=graphical",
            new WeatherGovCurrentConditions("KGBD", " fair ", 63, 28, 10, "nw", new DateTimeOffset(2026, 3, 20, 14, 50, 0, TimeSpan.FromHours(-5))),
            new[]
            {
                new WeatherGovDailyForecastEntry("Today", 89, "Sunny"),
                new WeatherGovDailyForecastEntry("Tonight", 47, "Mostly Clear")
            },
            new[]
            {
                new WeatherGovHourlyForecastEntry(new DateTimeOffset(2026, 3, 20, 10, 0, 0, TimeSpan.FromHours(-5)), 64, 33, 13, "NNW", 0),
                new WeatherGovHourlyForecastEntry(new DateTimeOffset(2026, 3, 20, 11, 0, 0, TimeSpan.FromHours(-5)), 71, 27, 14, "N", 0)
            },
            new[] { "Hazardous Weather Outlook", "Fire Weather Watch in effect" },
            Array.Empty<string>());

        var report = comparer.Compare(
            normalizer.NormalizeApiSnapshot(apiSnapshot),
            normalizer.NormalizeWeatherGovSnapshot(publicSnapshot));

        Assert.True(report.Success, report.ToDisplayString());
        Assert.Empty(report.Mismatches);
    }

    [Fact]
    public void Compare_FlagsMissingHourlySection_AsSiteOmission()
    {
        var api = new NormalizedWeatherSnapshot(
            "NWS API",
            Array.Empty<string>(),
            new NormalizedCurrentConditions("fair", 63, 28, 10, "NW", DateTimeOffset.Now),
            new[] { new NormalizedHourlyForecastEntry(new DateTime(2026, 3, 20, 10, 0, 0), 64, 33, 13, "NNW", 0) },
            Array.Empty<NormalizedDailyForecastEntry>(),
            Array.Empty<string>(),
            Array.Empty<string>());

        var publicSnapshot = new NormalizedWeatherSnapshot(
            "weather.gov",
            Array.Empty<string>(),
            new NormalizedCurrentConditions("fair", 63, 28, 10, "NW", DateTimeOffset.Now),
            Array.Empty<NormalizedHourlyForecastEntry>(),
            Array.Empty<NormalizedDailyForecastEntry>(),
            Array.Empty<string>(),
            Array.Empty<string>());

        var report = comparer.Compare(api, publicSnapshot);

        Assert.False(report.Success);
        Assert.Contains(report.Mismatches, mismatch => mismatch.Section == "hourly" && mismatch.Classification == "site omission");
    }

    [Fact]
    public void Compare_AllowsTimestampDriftWithinWindow()
    {
        var api = new NormalizedWeatherSnapshot(
            "NWS API",
            Array.Empty<string>(),
            new NormalizedCurrentConditions("fair", 63, 28, 10, "NW", new DateTimeOffset(2026, 3, 20, 15, 20, 0, TimeSpan.FromHours(-5))),
            Array.Empty<NormalizedHourlyForecastEntry>(),
            Array.Empty<NormalizedDailyForecastEntry>(),
            Array.Empty<string>(),
            Array.Empty<string>());

        var publicSnapshot = new NormalizedWeatherSnapshot(
            "weather.gov",
            Array.Empty<string>(),
            new NormalizedCurrentConditions("fair", 63, 28, 10, "NW", new DateTimeOffset(2026, 3, 20, 14, 10, 0, TimeSpan.FromHours(-5))),
            Array.Empty<NormalizedHourlyForecastEntry>(),
            Array.Empty<NormalizedDailyForecastEntry>(),
            Array.Empty<string>(),
            Array.Empty<string>());

        var report = comparer.Compare(api, publicSnapshot);

        Assert.True(report.Success, report.ToDisplayString());
    }

    private static WeatherGraphicDescriptor DummyGraphic() => new("Sunny", "SUN", "#FFFFFF", "#000000", 0.5, "Sunny");
}
