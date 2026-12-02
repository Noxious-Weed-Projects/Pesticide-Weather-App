namespace PesticideWeatherApp.Domain;

/// <summary>The result of checking one weather factor against its spray thresholds.</summary>
/// <param name="Factor">Stable key, for example "wind" or "delta-t".</param>
/// <param name="Value">The graded value, always in Fahrenheit, miles per hour or percent, even when <paramref name="Reason"/> is worded in metric units.</param>
/// <param name="IsEstimate">True when the factor is inferred rather than measured (inversion risk).</param>
public sealed record SprayFactorResult(
    string Factor,
    string Title,
    SprayStatus Status,
    string Reason,
    double? Value,
    string Units,
    bool IsEstimate = false);
