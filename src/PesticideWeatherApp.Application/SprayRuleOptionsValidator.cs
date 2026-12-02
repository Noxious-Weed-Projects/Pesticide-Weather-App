namespace PesticideWeatherApp.Application;

/// <summary>Checks that a set of thresholds is usable: values in range, and each band in ascending order.</summary>
public static class SprayRuleOptionsValidator
{
    public static IReadOnlyList<string> Validate(SprayRuleOptions options)
    {
        var errors = new List<string>();

        RequireFinite(options, errors);
        if (errors.Count > 0)
        {
            return errors;
        }

        if (options.WindMinimumMph < 0)
        {
            errors.Add("Wind minimum cannot be negative.");
        }

        RequireAscending(errors, "Wind", ("minimum", options.WindMinimumMph), ("caution level", options.WindCautionMph), ("limit", options.WindMaximumMph));
        RequireAscending(errors, "Gust", ("caution level", options.GustCautionMph), ("limit", options.GustMaximumMph));
        RequireAscending(errors, "Temperature", ("minimum", options.TemperatureMinimumFahrenheit), ("caution level", options.TemperatureCautionFahrenheit), ("limit", options.TemperatureMaximumFahrenheit));
        RequireAscending(errors, "Humidity", ("minimum", options.HumidityMinimumPercent), ("caution level", options.HumidityCautionPercent));
        RequireAscending(errors, "Delta T", ("minimum", options.DeltaTMinimumFahrenheit), ("caution level", options.DeltaTCautionFahrenheit), ("limit", options.DeltaTMaximumFahrenheit));
        RequireAscending(errors, "Rain chance", ("caution level", options.RainCautionProbabilityPercent), ("limit", options.RainMaximumProbabilityPercent));

        if (options.GustCautionMph < 0)
        {
            errors.Add("Gust caution level cannot be negative.");
        }

        if (options.DeltaTMinimumFahrenheit < 0)
        {
            errors.Add("Delta T minimum cannot be negative.");
        }

        RequirePercent(errors, "Humidity minimum", options.HumidityMinimumPercent);
        RequirePercent(errors, "Humidity caution level", options.HumidityCautionPercent);
        RequirePercent(errors, "Rain chance caution level", options.RainCautionProbabilityPercent);
        RequirePercent(errors, "Rain chance limit", options.RainMaximumProbabilityPercent);

        if (options.RainfastWindowHours is < 0 or > 24)
        {
            errors.Add("Rainfast period must be between 0 and 24 hours.");
        }

        if (options.OutlookHours is < 1 or > 48)
        {
            errors.Add("Outlook length must be between 1 and 48 hours.");
        }

        if (options.InversionWindMph < 0 || options.InversionMarginalWindMph < options.InversionWindMph)
        {
            errors.Add("Inversion wind levels must be zero or more, with the marginal level at or above the likely level.");
        }

        if (options.InversionHoursAroundNight is < 0 or > 6)
        {
            errors.Add("Inversion hours around night must be between 0 and 6.");
        }

        return errors;
    }

    private static void RequireFinite(SprayRuleOptions options, List<string> errors)
    {
        double[] values =
        [
            options.WindMinimumMph, options.WindCautionMph, options.WindMaximumMph,
            options.GustCautionMph, options.GustMaximumMph,
            options.TemperatureMinimumFahrenheit, options.TemperatureCautionFahrenheit, options.TemperatureMaximumFahrenheit,
            options.HumidityMinimumPercent, options.HumidityCautionPercent,
            options.DeltaTMinimumFahrenheit, options.DeltaTCautionFahrenheit, options.DeltaTMaximumFahrenheit,
            options.InversionWindMph, options.InversionMarginalWindMph, options.InversionHoursAroundNight
        ];

        if (values.Any(value => !double.IsFinite(value)))
        {
            errors.Add("Every threshold must be a number.");
        }
    }

    private static void RequireAscending(List<string> errors, string name, params (string Label, double Value)[] levels)
    {
        for (var index = 1; index < levels.Length; index++)
        {
            if (levels[index].Value <= levels[index - 1].Value)
            {
                errors.Add($"{name} {levels[index].Label} must be above the {levels[index - 1].Label}.");
            }
        }
    }

    private static void RequirePercent(List<string> errors, string name, double value)
    {
        if (value is < 0 or > 100)
        {
            errors.Add($"{name} must be between 0 and 100.");
        }
    }
}
