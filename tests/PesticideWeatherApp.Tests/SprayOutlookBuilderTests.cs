using PesticideWeatherApp.Application;
using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Tests;

public sealed class SprayOutlookBuilderTests
{
    private static readonly GeoCoordinate Kansas = new(38.5, -99.3);

    // 9:30 AM Central Daylight Time, half way through the 9 AM forecast hour.
    private static readonly DateTimeOffset Now = new(2026, 6, 15, 14, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset HourStart = new(2026, 6, 15, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Build_GradesEachHourFromTheCurrentHourOnward()
    {
        var hourly = Hours(-2, wind: [6, 6, 6, 12, 18, 6]);

        var outlook = Build(SprayStatus.Go, hourly);

        Assert.Equal(4, outlook.Hours.Count);
        Assert.Equal(HourStart, outlook.Hours[0].StartTime);
        Assert.Equal(
            [SprayStatus.Go, SprayStatus.Caution, SprayStatus.NoGo, SprayStatus.Go],
            outlook.Hours.Select(hour => hour.Status));
        Assert.All(outlook.Hours, hour => Assert.Equal(hour.StartTime, hour.Verdict.EvaluatedAt));
    }

    [Fact]
    public void Build_LimitsTheOutlookToFortyEightHours()
    {
        var hourly = Hours(0, wind: Enumerable.Repeat(6.0, 60).ToArray());

        var outlook = Build(SprayStatus.Go, hourly);

        Assert.Equal(49, outlook.Hours.Count);
        Assert.True(outlook.Hours[^1].StartTime < Now.AddHours(48));
    }

    [Fact]
    public void Build_ReportsOpenWindowAndWhyItCloses_WhenConditionsAreGoNow()
    {
        var hourly = Hours(0, wind: [6, 6, 6, 12, 6]);

        var window = Build(SprayStatus.Go, hourly).NextWindow;

        Assert.NotNull(window);
        Assert.True(window.IsOpenNow);
        Assert.False(window.ReachesEndOfForecast);
        Assert.Equal(Now, window.Start);
        Assert.Equal(HourStart.AddHours(3), window.End);
        Assert.Equal(TimeSpan.FromHours(2.5), window.Duration);
        Assert.Equal("wind", window.ClosingConcern?.Factor);
    }

    [Fact]
    public void Build_LetsTheObservationDecideTheCurrentHour_WhenTheForecastDisagrees()
    {
        // The forecast calls the hour under way too windy, but the observation says Go.
        var hourly = Hours(0, wind: [18, 6, 12]);

        var window = Build(SprayStatus.Go, hourly).NextWindow;

        Assert.NotNull(window);
        Assert.True(window.IsOpenNow);
        Assert.Equal(HourStart.AddHours(2), window.End);
    }

    [Fact]
    public void Build_ReportsWindowReachingEndOfForecast_WhenNothingClosesIt()
    {
        var hourly = Hours(0, wind: [6, 6, 6]);

        var window = Build(SprayStatus.Go, hourly).NextWindow;

        Assert.NotNull(window);
        Assert.True(window.ReachesEndOfForecast);
        Assert.Equal(HourStart.AddHours(3), window.End);
        Assert.Null(window.ClosingConcern);
    }

    [Fact]
    public void Build_FindsTheNextGoRun_WhenConditionsAreNotGoNow()
    {
        // The current hour forecasts Go but the observation is No-go, so the window starts later.
        var hourly = Hours(0, wind: [6, 18, 6, 6, 12, 6]);

        var window = Build(SprayStatus.NoGo, hourly).NextWindow;

        Assert.NotNull(window);
        Assert.False(window.IsOpenNow);
        Assert.False(window.ReachesEndOfForecast);
        Assert.Equal(HourStart.AddHours(2), window.Start);
        Assert.Equal(HourStart.AddHours(4), window.End);
        Assert.Equal(TimeSpan.FromHours(2), window.Duration);
        Assert.Equal("wind", window.ClosingConcern?.Factor);
    }

    [Fact]
    public void Build_StartsTheNextWindowAtTheNextHour_WhenOnlyTheObservationIsBlocking()
    {
        var hourly = Hours(0, wind: [6, 6, 6]);

        var window = Build(SprayStatus.Caution, hourly).NextWindow;

        Assert.NotNull(window);
        Assert.False(window.IsOpenNow);
        Assert.Equal(HourStart.AddHours(1), window.Start);
        Assert.True(window.ReachesEndOfForecast);
    }

    [Fact]
    public void Build_ReturnsNoWindow_WhenNoUpcomingHourIsGo()
    {
        var hourly = Hours(0, wind: [6, 18, 12, 20]);

        var outlook = Build(SprayStatus.NoGo, hourly);

        Assert.Null(outlook.NextWindow);
        Assert.Equal(4, outlook.Hours.Count);
    }

    [Fact]
    public void Build_ReturnsEmptyOutlook_WhenThereIsNoForecast()
    {
        var outlook = Build(SprayStatus.Go, []);

        Assert.Empty(outlook.Hours);
        Assert.Null(outlook.NextWindow);
    }

    [Fact]
    public void Build_ClosesTheWindowAheadOfRain_ByTheRainfastPeriod()
    {
        // Rain arrives in the 6th hour; with a 4-hour rainfast period the 3rd hour onward is blocked.
        var hourly = Hours(0, wind: [6, 6, 6, 6, 6, 6]);
        hourly[5] = hourly[5] with { PrecipitationProbabilityPercent = 80, ShortForecast = "Thunderstorms" };

        var window = Build(SprayStatus.Go, hourly).NextWindow;

        Assert.NotNull(window);
        Assert.Equal(HourStart.AddHours(2), window.End);
        Assert.Equal("rain", window.ClosingConcern?.Factor);
    }

    [Fact]
    public void Build_BlocksOnlyTheHoursInsideAnAlertPeriod()
    {
        // A warning issued earlier whose hazard runs from the 3rd to the 5th forecast hour.
        var hourly = Hours(0, wind: [6, 6, 6, 6, 6, 6]);
        var alerts = new[]
        {
            new NwsAlert("id", "High Wind Warning", "Headline", AlertSeverity.Critical, "Expected",
                HourStart.AddHours(2), HourStart.AddHours(4), "Description", "Instruction")
        };

        var outlook = Build(SprayStatus.Go, hourly, alerts);

        Assert.Equal(
            [SprayStatus.Go, SprayStatus.Go, SprayStatus.NoGo, SprayStatus.NoGo, SprayStatus.Go, SprayStatus.Go],
            outlook.Hours.Select(hour => hour.Status));
        Assert.Equal(HourStart.AddHours(2), outlook.NextWindow?.End);
        Assert.Equal("nws-alerts", outlook.NextWindow?.ClosingConcern?.Factor);
    }

    [Fact]
    public void EvaluateForecastHour_ReportsGustsAsMissing_AndAppliesAlertsInEffectThatHour()
    {
        var engine = Engine();
        var hour = Hours(3, wind: [6])[0];
        var alerts = new[]
        {
            new NwsAlert("id", "Red Flag Warning", "Headline", AlertSeverity.Critical, "Expected",
                hour.StartTime.AddMinutes(-30), hour.StartTime.AddHours(2), "Description", "Instruction")
        };

        var verdict = engine.EvaluateForecastHour(hour, [hour], alerts, Kansas);

        Assert.Contains("Wind gusts", verdict.MissingFactors);
        Assert.Equal(SprayStatus.NoGo, verdict.Factors.Single(factor => factor.Factor == "nws-alerts").Status);
        Assert.Equal(hour.StartTime, verdict.EvaluatedAt);
    }

    [Fact]
    public void EvaluateForecastHour_FlagsOvernightInversion_ForACalmClearHour()
    {
        var engine = Engine();
        var midnight = new DateTimeOffset(2026, 6, 16, 5, 0, 0, TimeSpan.Zero);
        var hour = new HourlyForecastPoint(midnight, midnight.AddHours(1), 68, 60, 0, 2, "S", "Clear", Graphic());

        var verdict = engine.EvaluateForecastHour(hour, [hour], [], Kansas);

        Assert.Equal(SprayStatus.NoGo, verdict.Factors.Single(factor => factor.Factor == "inversion").Status);
    }

    private static SprayOutlook Build(
        SprayStatus currentStatus,
        IReadOnlyList<HourlyForecastPoint> hourly,
        IReadOnlyList<NwsAlert>? alerts = null)
    {
        var current = new SprayVerdict(currentStatus, [], [], Now);
        return new SprayOutlookBuilder(Engine(), new SprayRuleOptions()).Build(current, hourly, alerts ?? [], Kansas);
    }

    private static SprayRuleEngine Engine() => new(new SprayRuleOptions(), new FixedTimeProvider(Now));

    /// <summary>Consecutive daytime hours starting <paramref name="firstHourOffset"/> hours from the current hour.</summary>
    private static HourlyForecastPoint[] Hours(int firstHourOffset, double[] wind) =>
        wind.Select((speed, index) =>
            {
                var start = HourStart.AddHours(firstHourOffset + index);
                return new HourlyForecastPoint(start, start.AddHours(1), 70, 60, 0, speed, "S", "Mostly Cloudy", Graphic());
            })
            .ToArray();

    private static WeatherGraphicDescriptor Graphic() => new("Hour", "SUN", "#FFFFFF", "#000000", 0.5, "Test");

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
