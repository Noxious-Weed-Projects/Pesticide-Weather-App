namespace PesticideWeatherApp.Domain;

public sealed record CustomOperationalAlert(
    string Type,
    string Title,
    AlertSeverity Severity,
    string Reason,
    string TimeContext,
    double TriggerValue,
    string Units)
{
    public string Source => "Spray Guidance";
}
