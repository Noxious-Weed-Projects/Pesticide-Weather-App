namespace PesticideWeatherApp.Application;

/// <summary>
/// Spray thresholds. Defaults are general guidance; the product label takes precedence.
/// Each factor is Go inside its ideal range, Caution up to its limit, and No-go beyond it.
/// </summary>
public sealed record SprayRuleOptions
{
    public double WindMinimumMph { get; init; } = 3;
    public double WindCautionMph { get; init; } = 10;
    public double WindMaximumMph { get; init; } = 15;

    public double GustCautionMph { get; init; } = 15;
    public double GustMaximumMph { get; init; } = 20;

    public double TemperatureMinimumFahrenheit { get; init; } = 50;
    public double TemperatureCautionFahrenheit { get; init; } = 85;
    public double TemperatureMaximumFahrenheit { get; init; } = 90;

    public double HumidityMinimumPercent { get; init; } = 40;
    public double HumidityCautionPercent { get; init; } = 50;

    /// <summary>Delta T limits are temperature differences in Fahrenheit degrees (2, 8 and 10 C).</summary>
    public double DeltaTMinimumFahrenheit { get; init; } = 3.6;
    public double DeltaTCautionFahrenheit { get; init; } = 14.4;
    public double DeltaTMaximumFahrenheit { get; init; } = 18;

    /// <summary>Inversion is likely when wind is below this, the sky is clear, and it is near or after dark.</summary>
    public double InversionWindMph { get; init; } = 3;
    /// <summary>Inversion is possible under a clear sky near or after dark while wind is below this.</summary>
    public double InversionMarginalWindMph { get; init; } = 5;
    /// <summary>The inversion period runs from this long before sunset to this long after sunrise.</summary>
    public double InversionHoursAroundNight { get; init; } = 2;

    /// <summary>How far ahead the hour-by-hour spray outlook runs.</summary>
    public int OutlookHours { get; init; } = 48;

    public int RainfastWindowHours { get; init; } = 4;
    public int RainCautionProbabilityPercent { get; init; } = 30;
    public int RainMaximumProbabilityPercent { get; init; } = 45;
}
