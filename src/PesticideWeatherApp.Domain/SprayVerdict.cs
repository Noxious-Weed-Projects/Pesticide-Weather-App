namespace PesticideWeatherApp.Domain;

/// <summary>The overall spray decision and the factors behind it.</summary>
/// <param name="Status">The worst status among <paramref name="Factors"/>.</param>
/// <param name="Factors">Every factor that could be evaluated, worst first.</param>
/// <param name="MissingFactors">Titles of factors skipped because the data was not reported.</param>
public sealed record SprayVerdict(
    SprayStatus Status,
    IReadOnlyList<SprayFactorResult> Factors,
    IReadOnlyList<string> MissingFactors,
    DateTimeOffset EvaluatedAt)
{
    /// <summary>The factors that caused a Caution or No-go verdict, worst first.</summary>
    public IReadOnlyList<SprayFactorResult> Concerns =>
        Factors.Where(factor => factor.Status != SprayStatus.Go).ToList();

    public string StatusDisplay => Status switch
    {
        SprayStatus.Go => "Go",
        SprayStatus.Caution => "Caution",
        _ => "No-go"
    };
}
