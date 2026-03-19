namespace PesticideWeatherApp.Domain;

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
