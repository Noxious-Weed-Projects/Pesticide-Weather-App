using System.Globalization;

namespace PesticideWeatherApp.Application;

public enum ThresholdKind
{
    Speed,
    Temperature,
    TemperatureDifference,
    Percent,
    Hours
}

/// <summary>One threshold the user can edit.</summary>
public sealed record ThresholdField(
    string Key,
    string Group,
    string Label,
    ThresholdKind Kind,
    Func<SprayRuleOptions, double> Get,
    Func<SprayRuleOptions, double, SprayRuleOptions> Set);

/// <summary>A threshold as shown on the settings page: its value as text in the chosen units.</summary>
public sealed record EditableThreshold(string Key, string Group, string Label, string Unit, string Text);

public sealed record SettingsEditResult(SpraySettings? Settings, IReadOnlyList<string> Errors)
{
    public bool IsValid => Settings is not null;
}

/// <summary>Converts between saved settings (Fahrenheit, mph) and the text the user edits in their chosen units.</summary>
public static class SpraySettingsEditor
{
    public static IReadOnlyList<ThresholdField> Fields { get; } =
    [
        new("wind-min", "Wind", "Minimum", ThresholdKind.Speed, o => o.WindMinimumMph, (o, v) => o with { WindMinimumMph = v }),
        new("wind-caution", "Wind", "Caution above", ThresholdKind.Speed, o => o.WindCautionMph, (o, v) => o with { WindCautionMph = v }),
        new("wind-max", "Wind", "No-go above", ThresholdKind.Speed, o => o.WindMaximumMph, (o, v) => o with { WindMaximumMph = v }),
        new("gust-caution", "Wind gusts", "Caution at", ThresholdKind.Speed, o => o.GustCautionMph, (o, v) => o with { GustCautionMph = v }),
        new("gust-max", "Wind gusts", "No-go above", ThresholdKind.Speed, o => o.GustMaximumMph, (o, v) => o with { GustMaximumMph = v }),
        new("temp-min", "Temperature", "Minimum", ThresholdKind.Temperature, o => o.TemperatureMinimumFahrenheit, (o, v) => o with { TemperatureMinimumFahrenheit = v }),
        new("temp-caution", "Temperature", "Caution above", ThresholdKind.Temperature, o => o.TemperatureCautionFahrenheit, (o, v) => o with { TemperatureCautionFahrenheit = v }),
        new("temp-max", "Temperature", "No-go above", ThresholdKind.Temperature, o => o.TemperatureMaximumFahrenheit, (o, v) => o with { TemperatureMaximumFahrenheit = v }),
        new("humidity-min", "Relative humidity", "No-go below", ThresholdKind.Percent, o => o.HumidityMinimumPercent, (o, v) => o with { HumidityMinimumPercent = v }),
        new("humidity-caution", "Relative humidity", "Caution at or below", ThresholdKind.Percent, o => o.HumidityCautionPercent, (o, v) => o with { HumidityCautionPercent = v }),
        new("deltat-min", "Delta T", "Caution below", ThresholdKind.TemperatureDifference, o => o.DeltaTMinimumFahrenheit, (o, v) => o with { DeltaTMinimumFahrenheit = v }),
        new("deltat-caution", "Delta T", "Caution above", ThresholdKind.TemperatureDifference, o => o.DeltaTCautionFahrenheit, (o, v) => o with { DeltaTCautionFahrenheit = v }),
        new("deltat-max", "Delta T", "No-go above", ThresholdKind.TemperatureDifference, o => o.DeltaTMaximumFahrenheit, (o, v) => o with { DeltaTMaximumFahrenheit = v }),
        new("rain-window", "Rain", "Rainfast period", ThresholdKind.Hours, o => o.RainfastWindowHours, (o, v) => o with { RainfastWindowHours = (int)Math.Round(v) }),
        new("rain-caution", "Rain", "Caution at chance of", ThresholdKind.Percent, o => o.RainCautionProbabilityPercent, (o, v) => o with { RainCautionProbabilityPercent = (int)Math.Round(v) }),
        new("rain-max", "Rain", "No-go at chance of", ThresholdKind.Percent, o => o.RainMaximumProbabilityPercent, (o, v) => o with { RainMaximumProbabilityPercent = (int)Math.Round(v) })
    ];

    /// <summary>The thresholds as editable text in <paramref name="units"/>.</summary>
    public static IReadOnlyList<EditableThreshold> ToEditable(SprayRuleOptions thresholds, UnitSystem units, CultureInfo culture)
    {
        var formatter = new UnitFormatter(units);
        return Fields
            .Select(field => new EditableThreshold(
                field.Key,
                field.Group,
                field.Label,
                UnitLabel(field.Kind, formatter),
                Format(Convert(field.Kind, formatter, field.Get(thresholds)), culture)))
            .ToList();
    }

    /// <summary>
    /// Builds settings from edited text. A field whose text still matches <paramref name="original"/>
    /// keeps its exact saved value, so showing a rounded or converted number never changes a threshold.
    /// </summary>
    public static SettingsEditResult Apply(
        SprayRuleOptions original,
        UnitSystem units,
        IReadOnlyDictionary<string, string> texts,
        CultureInfo culture)
    {
        var errors = new List<string>();
        var thresholds = ApplyParseable(original, units, texts, culture, errors);

        if (errors.Count == 0)
        {
            errors.AddRange(SprayRuleOptionsValidator.Validate(thresholds));
        }

        return errors.Count == 0
            ? new SettingsEditResult(new SpraySettings { Thresholds = thresholds, Units = units }, [])
            : new SettingsEditResult(null, errors);
    }

    /// <summary>
    /// Applies every field that holds a readable number and leaves the rest at their
    /// <paramref name="original"/> values. Nothing is validated; unreadable fields are
    /// added to <paramref name="errors"/> when a list is supplied.
    /// </summary>
    public static SprayRuleOptions ApplyParseable(
        SprayRuleOptions original,
        UnitSystem units,
        IReadOnlyDictionary<string, string> texts,
        CultureInfo culture,
        List<string>? errors = null)
    {
        var formatter = new UnitFormatter(units);
        var thresholds = original;

        foreach (var field in Fields)
        {
            if (!texts.TryGetValue(field.Key, out var text))
            {
                continue;
            }

            var unchangedText = Format(Convert(field.Kind, formatter, field.Get(original)), culture);
            if (string.Equals(text.Trim(), unchangedText, StringComparison.Ordinal))
            {
                continue;
            }

            if (!double.TryParse(text, NumberStyles.Float, culture, out var value) || !double.IsFinite(value))
            {
                errors?.Add($"{field.Group}, {field.Label.ToLowerInvariant()}: enter a number.");
                continue;
            }

            thresholds = field.Set(thresholds, ConvertBack(field.Kind, formatter, value));
        }

        return thresholds;
    }

    private static string UnitLabel(ThresholdKind kind, UnitFormatter formatter) =>
        kind switch
        {
            ThresholdKind.Speed => formatter.SpeedUnit,
            ThresholdKind.Temperature => $"°{formatter.TemperatureUnit}",
            ThresholdKind.TemperatureDifference => $"°{formatter.TemperatureUnit}",
            ThresholdKind.Percent => "%",
            _ => "hours"
        };

    private static double Convert(ThresholdKind kind, UnitFormatter formatter, double value) =>
        kind switch
        {
            ThresholdKind.Speed => formatter.ConvertSpeed(value),
            ThresholdKind.Temperature => formatter.ConvertTemperature(value),
            ThresholdKind.TemperatureDifference => formatter.ConvertTemperatureDifference(value),
            _ => value
        };

    private static double ConvertBack(ThresholdKind kind, UnitFormatter formatter, double value) =>
        kind switch
        {
            ThresholdKind.Speed => formatter.SpeedToMph(value),
            ThresholdKind.Temperature => formatter.TemperatureToFahrenheit(value),
            ThresholdKind.TemperatureDifference => formatter.TemperatureDifferenceToFahrenheit(value),
            _ => value
        };

    private static string Format(double value, CultureInfo culture) => Math.Round(value, 1).ToString("0.#", culture);
}
