using System.Globalization;
using PesticideWeatherApp.Application;
using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Tests;

public sealed class SpraySettingsTests
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    [Fact]
    public void Validate_AcceptsTheDefaults()
    {
        Assert.Empty(SprayRuleOptionsValidator.Validate(new SprayRuleOptions()));
    }

    [Fact]
    public void Validate_RejectsBandsThatAreOutOfOrder()
    {
        var errors = SprayRuleOptionsValidator.Validate(new SprayRuleOptions { WindCautionMph = 20 });

        Assert.Contains("Wind limit must be above the caution level.", errors);
    }

    [Fact]
    public void Validate_RejectsOutOfRangeValues()
    {
        var errors = SprayRuleOptionsValidator.Validate(new SprayRuleOptions
        {
            WindMinimumMph = -1,
            HumidityCautionPercent = 120,
            RainfastWindowHours = 30
        });

        Assert.Contains("Wind minimum cannot be negative.", errors);
        Assert.Contains("Humidity caution level must be between 0 and 100.", errors);
        Assert.Contains("Rainfast period must be between 0 and 24 hours.", errors);
    }

    [Fact]
    public void Validate_RejectsValuesThatAreNotNumbers()
    {
        var errors = SprayRuleOptionsValidator.Validate(new SprayRuleOptions { TemperatureMaximumFahrenheit = double.NaN });

        Assert.Equal(["Every threshold must be a number."], errors);
    }

    [Fact]
    public void Store_ReturnsDefaults_WhenNothingIsSaved()
    {
        var store = new SpraySettingsStore(new MemoryStorage());

        Assert.Equal(new SpraySettings(), store.Current);
    }

    [Fact]
    public void Store_SavesAndReloadsSettings()
    {
        var storage = new MemoryStorage();
        var settings = new SpraySettings
        {
            Thresholds = new SprayRuleOptions { WindCautionMph = 8, WindMaximumMph = 10, RainfastWindowHours = 6 },
            Units = UnitSystem.Metric
        };

        var changes = 0;
        var store = new SpraySettingsStore(storage);
        store.Changed += (_, _) => changes++;

        Assert.Empty(store.Save(settings));

        Assert.Equal(1, changes);
        Assert.Equal(settings, store.Current);
        Assert.Equal(settings, new SpraySettingsStore(storage).Current);
    }

    [Fact]
    public void Store_RefusesInvalidSettings_AndKeepsTheCurrentOnes()
    {
        var storage = new MemoryStorage();
        var store = new SpraySettingsStore(storage);
        var changes = 0;
        store.Changed += (_, _) => changes++;

        var errors = store.Save(new SpraySettings { Thresholds = new SprayRuleOptions { WindMaximumMph = 1 } });

        Assert.NotEmpty(errors);
        Assert.Equal(0, changes);
        Assert.Null(storage.Value);
        Assert.Equal(new SpraySettings(), store.Current);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"Thresholds\":null}")]
    [InlineData("{\"Thresholds\":{\"WindMaximumMph\":1}}")]
    [InlineData("{\"Units\":\"Furlongs\"}")]
    [InlineData("{\"Units\":7}")]
    public void Store_FallsBackToDefaults_WhenSavedSettingsAreUnusable(string saved)
    {
        var store = new SpraySettingsStore(new MemoryStorage { Value = saved });

        Assert.Equal(new SpraySettings(), store.Current);
    }

    [Fact]
    public void Store_KeepsDefaultsForThresholdsMissingFromOlderSavedSettings()
    {
        var store = new SpraySettingsStore(new MemoryStorage { Value = "{\"Thresholds\":{\"WindCautionMph\":8},\"Units\":\"Metric\"}" });

        Assert.Equal(8, store.Current.Thresholds.WindCautionMph);
        Assert.Equal(15, store.Current.Thresholds.WindMaximumMph);
        Assert.Equal(UnitSystem.Metric, store.Current.Units);
    }

    [Fact]
    public void Store_Reset_RestoresDefaults()
    {
        var storage = new MemoryStorage();
        var store = new SpraySettingsStore(storage);
        store.Save(new SpraySettings { Units = UnitSystem.Metric });

        store.Reset();

        Assert.Equal(new SpraySettings(), store.Current);
        Assert.Equal(new SpraySettings(), new SpraySettingsStore(storage).Current);
    }

    [Fact]
    public void Editor_ShowsThresholdsInTheChosenUnits()
    {
        var imperial = SpraySettingsEditor.ToEditable(new SprayRuleOptions(), UnitSystem.Imperial, Invariant);
        var metric = SpraySettingsEditor.ToEditable(new SprayRuleOptions(), UnitSystem.Metric, Invariant);

        Assert.Equal(("10", "mph"), TextAndUnit(imperial, "wind-caution"));
        Assert.Equal(("16.1", "km/h"), TextAndUnit(metric, "wind-caution"));
        Assert.Equal(("50", "°F"), TextAndUnit(imperial, "temp-min"));
        Assert.Equal(("10", "°C"), TextAndUnit(metric, "temp-min"));
        Assert.Equal(("3.6", "°F"), TextAndUnit(imperial, "deltat-min"));
        Assert.Equal(("2", "°C"), TextAndUnit(metric, "deltat-min"));
        Assert.Equal(("4", "hours"), TextAndUnit(metric, "rain-window"));
        Assert.Equal(SpraySettingsEditor.Fields.Count, imperial.Count);
    }

    [Fact]
    public void Editor_LeavesThresholdsExactlyAsSaved_WhenNothingIsEdited()
    {
        var original = new SprayRuleOptions();
        var texts = Texts(SpraySettingsEditor.ToEditable(original, UnitSystem.Metric, Invariant));

        var result = SpraySettingsEditor.Apply(original, UnitSystem.Metric, texts, Invariant);

        Assert.True(result.IsValid);
        Assert.Equal(original, result.Settings!.Thresholds);
        Assert.Equal(UnitSystem.Metric, result.Settings.Units);
    }

    [Fact]
    public void Editor_ConvertsEditedMetricValuesBackToFahrenheitAndMph()
    {
        var original = new SprayRuleOptions();
        var texts = Texts(SpraySettingsEditor.ToEditable(original, UnitSystem.Metric, Invariant));
        texts["wind-caution"] = "13";
        texts["temp-max"] = "30";
        texts["deltat-max"] = "9";
        texts["rain-window"] = "6";

        var result = SpraySettingsEditor.Apply(original, UnitSystem.Metric, texts, Invariant);

        Assert.True(result.IsValid);
        var thresholds = result.Settings!.Thresholds;
        Assert.Equal(8.078, thresholds.WindCautionMph, 0.001);
        Assert.Equal(86, thresholds.TemperatureMaximumFahrenheit, 0.001);
        Assert.Equal(16.2, thresholds.DeltaTMaximumFahrenheit, 0.001);
        Assert.Equal(6, thresholds.RainfastWindowHours);
        Assert.Equal(original.WindMaximumMph, thresholds.WindMaximumMph);
    }

    [Fact]
    public void Editor_ReportsFieldsThatAreNotNumbers()
    {
        var original = new SprayRuleOptions();
        var texts = Texts(SpraySettingsEditor.ToEditable(original, UnitSystem.Imperial, Invariant));
        texts["wind-max"] = "fast";
        texts["humidity-min"] = "";

        var result = SpraySettingsEditor.Apply(original, UnitSystem.Imperial, texts, Invariant);

        Assert.False(result.IsValid);
        Assert.Equal(
            ["Wind, no-go above: enter a number.", "Relative humidity, no-go below: enter a number."],
            result.Errors);
    }

    [Fact]
    public void Editor_ReportsBandsThatEndUpOutOfOrder()
    {
        var original = new SprayRuleOptions();
        var texts = Texts(SpraySettingsEditor.ToEditable(original, UnitSystem.Imperial, Invariant));
        texts["wind-caution"] = "18";

        var result = SpraySettingsEditor.Apply(original, UnitSystem.Imperial, texts, Invariant);

        Assert.False(result.IsValid);
        Assert.Contains("Wind limit must be above the caution level.", result.Errors);
    }

    [Fact]
    public void Editor_ReadsNumbersInTheUsersCulture()
    {
        var german = CultureInfo.GetCultureInfo("de-DE");
        var original = new SprayRuleOptions();
        var texts = Texts(SpraySettingsEditor.ToEditable(original, UnitSystem.Imperial, german));
        Assert.Equal("3,6", texts["deltat-min"]);
        texts["deltat-min"] = "4,5";

        var result = SpraySettingsEditor.Apply(original, UnitSystem.Imperial, texts, german);

        Assert.True(result.IsValid);
        Assert.Equal(4.5, result.Settings!.Thresholds.DeltaTMinimumFahrenheit);
    }

    [Fact]
    public void Editor_ApplyParseable_KeepsReadableEditsAndIgnoresTheRest()
    {
        var original = new SprayRuleOptions();
        var texts = Texts(SpraySettingsEditor.ToEditable(original, UnitSystem.Imperial, Invariant));
        texts["wind-caution"] = "25";
        texts["wind-max"] = "oops";

        var thresholds = SpraySettingsEditor.ApplyParseable(original, UnitSystem.Imperial, texts, Invariant);

        Assert.Equal(25, thresholds.WindCautionMph);
        Assert.Equal(original.WindMaximumMph, thresholds.WindMaximumMph);
    }

    [Fact]
    public void Formatter_ConvertsForDisplayOnly()
    {
        var imperial = new UnitFormatter(UnitSystem.Imperial);
        var metric = new UnitFormatter(UnitSystem.Metric);

        Assert.Equal("10 mph", imperial.Speed(10));
        Assert.Equal("16 km/h", metric.Speed(10));
        Assert.Equal("5-16 km/h", metric.SpeedRange(3, 10));
        Assert.Equal("70 F", imperial.Temperature(70));
        Assert.Equal("21 C", metric.Temperature(70));
        Assert.Equal("10-29 C", metric.TemperatureRange(50, 85));
        Assert.Equal("14.4 F", imperial.TemperatureDifference(14.4));
        Assert.Equal("8.0 C", metric.TemperatureDifference(14.4));
        Assert.Equal("Calm", metric.Wind(0, "N"));
        Assert.Equal("13 km/h SW", metric.Wind(8, "SW"));
        Assert.Equal(10, metric.SpeedToMph(metric.ConvertSpeed(10)), 0.0000001);
        Assert.Equal(85, metric.TemperatureToFahrenheit(metric.ConvertTemperature(85)), 0.0000001);
    }

    [Fact]
    public void Formatter_NeverShowsNegativeZero()
    {
        var metric = new UnitFormatter(UnitSystem.Metric);

        // 31.46 F is -0.3 C, which rounds to zero.
        Assert.Equal("0 C", metric.Temperature(31.46));
        Assert.Equal("0.0 F", new UnitFormatter(UnitSystem.Imperial).TemperatureDifference(-0.04));
        Assert.Equal("-1 C", metric.Temperature(30));
    }

    [Fact]
    public void Engine_UsesSavedThresholdsAndUnits_AndPicksUpChangesWithoutRestart()
    {
        var store = new SpraySettingsStore(new MemoryStorage());
        var now = new DateTimeOffset(2026, 6, 15, 18, 0, 0, TimeSpan.Zero);
        var engine = new SprayRuleEngine(store, new FixedTimeProvider(now));
        var current = new CurrentConditions(70, 60, 12, 13, "S", "Mostly Cloudy", "Test", now, null, true);
        var kansas = new GeoCoordinate(38.5, -99.3);

        var before = engine.Evaluate(current, [], [], kansas).Factors.Single(factor => factor.Factor == "wind");
        Assert.Equal(SprayStatus.Caution, before.Status);
        Assert.Equal("Wind is 12 mph, above the ideal 3-10 mph range.", before.Reason);

        store.Save(new SpraySettings
        {
            Thresholds = new SprayRuleOptions { WindCautionMph = 13 },
            Units = UnitSystem.Metric
        });

        var after = engine.Evaluate(current, [], [], kansas).Factors.Single(factor => factor.Factor == "wind");
        Assert.Equal(SprayStatus.Go, after.Status);
        Assert.Equal("Wind is 19 km/h, inside the 5-21 km/h range.", after.Reason);
        Assert.Equal(12, after.Value);
    }

    private static (string Text, string Unit) TextAndUnit(IReadOnlyList<EditableThreshold> fields, string key)
    {
        var field = fields.Single(item => item.Key == key);
        return (field.Text, field.Unit);
    }

    private static Dictionary<string, string> Texts(IReadOnlyList<EditableThreshold> fields) =>
        fields.ToDictionary(field => field.Key, field => field.Text);

    private sealed class MemoryStorage : ISettingsStorage
    {
        public string? Value { get; set; }

        public string? Read() => Value;

        public void Write(string value) => Value = value;
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
