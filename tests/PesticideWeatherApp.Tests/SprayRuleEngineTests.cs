using PesticideWeatherApp.Application;
using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Tests;

public sealed class SprayRuleEngineTests
{
    private static readonly GeoCoordinate Kansas = new(38.5, -99.3);

    // 1 PM Central Daylight Time: well clear of the inversion period.
    private static readonly DateTimeOffset Midday = new(2026, 6, 15, 18, 0, 0, TimeSpan.Zero);

    // Midnight Central Daylight Time.
    private static readonly DateTimeOffset Night = new(2026, 6, 15, 5, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Evaluate_ReturnsGo_WhenEveryFactorIsInRange()
    {
        var verdict = Evaluate(Conditions());

        Assert.Equal(SprayStatus.Go, verdict.Status);
        Assert.Empty(verdict.Concerns);
        Assert.Empty(verdict.MissingFactors);
        Assert.Equal(Midday, verdict.EvaluatedAt);
    }

    [Theory]
    [InlineData(2, SprayStatus.NoGo)]
    [InlineData(3, SprayStatus.Go)]
    [InlineData(10, SprayStatus.Go)]
    [InlineData(12, SprayStatus.Caution)]
    [InlineData(15, SprayStatus.Caution)]
    [InlineData(16, SprayStatus.NoGo)]
    public void Evaluate_GradesWind(double windMph, SprayStatus expected)
    {
        var verdict = Evaluate(Conditions(wind: windMph));

        Assert.Equal(expected, Factor(verdict, "wind").Status);
    }

    [Theory]
    [InlineData(9, SprayStatus.Go)]
    [InlineData(17, SprayStatus.Caution)]
    [InlineData(22, SprayStatus.NoGo)]
    public void Evaluate_GradesGusts(double gustMph, SprayStatus expected)
    {
        var verdict = Evaluate(Conditions(gust: gustMph));

        Assert.Equal(expected, Factor(verdict, "gusts").Status);
    }

    [Theory]
    [InlineData(45, SprayStatus.NoGo)]
    [InlineData(70, SprayStatus.Go)]
    [InlineData(87, SprayStatus.Caution)]
    [InlineData(93, SprayStatus.NoGo)]
    public void Evaluate_GradesTemperature(double temperature, SprayStatus expected)
    {
        var verdict = Evaluate(Conditions(temperature: temperature));

        Assert.Equal(expected, Factor(verdict, "temperature").Status);
    }

    [Theory]
    [InlineData(35, SprayStatus.NoGo)]
    [InlineData(45, SprayStatus.Caution)]
    [InlineData(60, SprayStatus.Go)]
    public void Evaluate_GradesHumidity(double humidity, SprayStatus expected)
    {
        var verdict = Evaluate(Conditions(humidity: humidity));

        Assert.Equal(expected, Factor(verdict, "humidity").Status);
    }

    [Fact]
    public void Evaluate_ReturnsNoGoDeltaT_WhenHotAndDry()
    {
        var verdict = Evaluate(Conditions(temperature: 95, humidity: 20));

        Assert.Equal(SprayStatus.NoGo, Factor(verdict, "delta-t").Status);
    }

    [Fact]
    public void Evaluate_ReturnsCautionDeltaT_WhenAirIsNearlySaturated()
    {
        var verdict = Evaluate(Conditions(temperature: 65, humidity: 95));

        Assert.Equal(SprayStatus.Caution, Factor(verdict, "delta-t").Status);
    }

    [Fact]
    public void Evaluate_ListsMissingFactors_WhenGustsAndHumidityAreNotReported()
    {
        var current = new CurrentConditions(70, null, 6, null, "S", "Mostly Cloudy", "Test", Midday, null, true);

        var verdict = Evaluate(current);

        Assert.Equal(SprayStatus.Go, verdict.Status);
        Assert.Equal(["Wind gusts", "Relative humidity", "Delta T"], verdict.MissingFactors);
        Assert.DoesNotContain(verdict.Factors, factor => factor.Factor is "gusts" or "humidity" or "delta-t");
    }

    [Fact]
    public void Evaluate_ReturnsLikelyInversion_WhenClearAndCalmAtNight()
    {
        var verdict = Evaluate(Conditions(wind: 2, summary: "Clear"), now: Night);

        var inversion = Factor(verdict, "inversion");
        Assert.Equal(SprayStatus.NoGo, inversion.Status);
        Assert.True(inversion.IsEstimate);
    }

    [Theory]
    [InlineData(2, "Mostly Cloudy")]
    [InlineData(4, "Clear")]
    public void Evaluate_ReturnsPossibleInversion_WhenOnlyPartOfThePatternIsPresentAtNight(double windMph, string summary)
    {
        var verdict = Evaluate(Conditions(wind: windMph, summary: summary), now: Night);

        Assert.Equal(SprayStatus.Caution, Factor(verdict, "inversion").Status);
    }

    [Fact]
    public void Evaluate_ReturnsUnlikelyInversion_WhenClearAndCalmAtMidday()
    {
        var verdict = Evaluate(Conditions(wind: 2, summary: "Sunny"));

        Assert.Equal(SprayStatus.Go, Factor(verdict, "inversion").Status);
    }

    [Fact]
    public void Evaluate_ReturnsUnlikelyInversion_WhenWindyAtNight()
    {
        var verdict = Evaluate(Conditions(wind: 8, summary: "Clear"), now: Night);

        Assert.Equal(SprayStatus.Go, Factor(verdict, "inversion").Status);
    }

    [Theory]
    [InlineData(2, 60, "Mostly Cloudy", SprayStatus.NoGo)]
    [InlineData(2, 35, "Mostly Cloudy", SprayStatus.Caution)]
    [InlineData(2, 20, "Slight Chance Rain Showers", SprayStatus.Caution)]
    [InlineData(2, 20, "Rain Showers", SprayStatus.NoGo)]
    [InlineData(2, 10, "Sunny", SprayStatus.Go)]
    [InlineData(6, 80, "Thunderstorms", SprayStatus.Go)]
    public void Evaluate_GradesRainInsideTheRainfastWindow(int hoursAhead, int probability, string forecast, SprayStatus expected)
    {
        var hourly = new[] { Hour(Midday.AddHours(hoursAhead), probability, forecast) };

        var verdict = Evaluate(Conditions(), hourly);

        Assert.Equal(expected, Factor(verdict, "rain").Status);
    }

    [Fact]
    public void Evaluate_ReturnsNoGoRain_WhenRainIsReportedNow()
    {
        var verdict = Evaluate(Conditions(summary: "Light Rain"));

        Assert.Equal(SprayStatus.NoGo, Factor(verdict, "rain").Status);
    }

    [Fact]
    public void Evaluate_ReturnsNoGo_WhenCriticalNwsAlertIsInEffect()
    {
        var alerts = new[] { Alert(AlertSeverity.Critical, Midday.AddHours(-1), Midday.AddHours(3)) };

        var verdict = Evaluate(Conditions(), alerts: alerts);

        Assert.Equal(SprayStatus.NoGo, verdict.Status);
        Assert.Equal("nws-alerts", verdict.Concerns[0].Factor);
    }

    [Fact]
    public void Evaluate_IgnoresNwsAlerts_ThatHaveEndedOrNotStarted()
    {
        var alerts = new[]
        {
            Alert(AlertSeverity.Critical, Midday.AddHours(-5), Midday.AddHours(-1)),
            Alert(AlertSeverity.Critical, Midday.AddHours(2), Midday.AddHours(6))
        };

        var verdict = Evaluate(Conditions(), alerts: alerts);

        Assert.Equal(SprayStatus.Go, Factor(verdict, "nws-alerts").Status);
    }

    [Fact]
    public void Evaluate_OrdersConcernsWorstFirst_AndTakesTheWorstStatus()
    {
        var verdict = Evaluate(Conditions(temperature: 87, wind: 18, gust: 19));

        Assert.Equal(SprayStatus.NoGo, verdict.Status);
        Assert.Equal("wind", verdict.Concerns[0].Factor);
        Assert.All(verdict.Concerns.Skip(1), concern => Assert.Equal(SprayStatus.Caution, concern.Status));
        Assert.Contains(verdict.Concerns, concern => concern.Factor == "temperature");
        Assert.Contains(verdict.Concerns, concern => concern.Factor == "gusts");
    }

    [Fact]
    public void Evaluate_UsesCustomThresholds()
    {
        var engine = new SprayRuleEngine(new SprayRuleOptions { WindCautionMph = 8, WindMaximumMph = 10 }, new FixedTimeProvider(Midday));

        var verdict = engine.Evaluate(Conditions(wind: 12), [], [], Kansas);

        Assert.Equal(SprayStatus.NoGo, Factor(verdict, "wind").Status);
    }

    [Fact]
    public void WetBulb_MatchesReferenceValue()
    {
        // Stull (2011): 20 C at 50% relative humidity gives a wet bulb of about 13.7 C.
        Assert.Equal(13.7, DeltaT.WetBulbCelsius(20, 50), 0.2);
    }

    [Fact]
    public void SunTimes_AreNearSixAndSix_AtTheEquatorOnTheEquinox()
    {
        var sun = SolarCalculator.GetSunTimes(new DateTimeOffset(2026, 3, 20, 12, 0, 0, TimeSpan.Zero), new GeoCoordinate(0, 0));

        Assert.NotNull(sun);
        var tolerance = TimeSpan.FromMinutes(10);
        Assert.Equal(new DateTimeOffset(2026, 3, 20, 6, 4, 0, TimeSpan.Zero), sun.Value.Sunrise, tolerance);
        Assert.Equal(new DateTimeOffset(2026, 3, 20, 18, 11, 0, TimeSpan.Zero), sun.Value.Sunset, tolerance);
    }

    [Fact]
    public void SunTimes_GiveAboutFifteenHoursOfDaylight_AtFortyNorthOnTheSummerSolstice()
    {
        var sun = SolarCalculator.GetSunTimes(new DateTimeOffset(2026, 6, 21, 18, 0, 0, TimeSpan.Zero), new GeoCoordinate(40, -100));

        Assert.NotNull(sun);
        var dayLength = sun.Value.Sunset - sun.Value.Sunrise;
        Assert.InRange(dayLength.TotalMinutes, 891, 911);
    }

    [Fact]
    public void SunTimes_AreNull_DuringPolarDay()
    {
        var sun = SolarCalculator.GetSunTimes(new DateTimeOffset(2026, 6, 21, 12, 0, 0, TimeSpan.Zero), new GeoCoordinate(71.3, -156.8));

        Assert.Null(sun);
    }

    private static SprayVerdict Evaluate(
        CurrentConditions current,
        IReadOnlyList<HourlyForecastPoint>? hourly = null,
        IReadOnlyList<NwsAlert>? alerts = null,
        DateTimeOffset? now = null)
    {
        var engine = new SprayRuleEngine(new SprayRuleOptions(), new FixedTimeProvider(now ?? Midday));
        return engine.Evaluate(current, hourly ?? [], alerts ?? [], Kansas);
    }

    private static CurrentConditions Conditions(
        double temperature = 70,
        double humidity = 60,
        double wind = 6,
        double gust = 9,
        string summary = "Mostly Cloudy") =>
        new(temperature, humidity, wind, gust, "S", summary, "Test", Midday, null, true);

    private static HourlyForecastPoint Hour(DateTimeOffset start, int probability, string forecast) =>
        new(start, start.AddHours(1), 70, 60, probability, 6, "S", forecast,
            new WeatherGraphicDescriptor("Hour", "SUN", "#FFFFFF", "#000000", 0.5, forecast));

    private static NwsAlert Alert(AlertSeverity severity, DateTimeOffset effective, DateTimeOffset ends) =>
        new("id", "Severe Thunderstorm Warning", "Headline", severity, "Immediate", effective, ends, "Description", "Instruction");

    private static SprayFactorResult Factor(SprayVerdict verdict, string key) =>
        verdict.Factors.Single(factor => factor.Factor == key);

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
