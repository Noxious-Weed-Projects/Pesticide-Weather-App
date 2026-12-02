namespace PesticideWeatherApp.Domain;

/// <param name="Effective">When the hazard begins (NWS onset), or the issue time when no onset is given.</param>
/// <param name="Ends">When the hazard ends, or the alert's expiry when no end is given.</param>
public sealed record NwsAlert(
    string Id,
    string Event,
    string Headline,
    AlertSeverity Severity,
    string Urgency,
    DateTimeOffset? Effective,
    DateTimeOffset? Ends,
    string Description,
    string Instruction)
{
    public string Source => "NWS";
}
