using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Tests;

internal sealed record WeatherGovSnapshot(
    string ForecastPageUrl,
    string HourlyGraphUrl,
    WeatherGovCurrentConditions? CurrentConditions,
    IReadOnlyList<WeatherGovDailyForecastEntry> DailyForecast,
    IReadOnlyList<WeatherGovHourlyForecastEntry> HourlyForecast,
    IReadOnlyList<string> ActiveAlertHeadlines,
    IReadOnlyList<string> ParserWarnings);

internal sealed record WeatherGovCurrentConditions(
    string StationName,
    string Summary,
    int? TemperatureFahrenheit,
    int? RelativeHumidityPercent,
    int? WindSpeedMph,
    string WindDirection,
    DateTimeOffset? LastUpdated);

internal sealed record WeatherGovDailyForecastEntry(
    string PeriodName,
    int? TemperatureFahrenheit,
    string Summary);

internal sealed record WeatherGovHourlyForecastEntry(
    DateTimeOffset LocalTime,
    int? TemperatureFahrenheit,
    int? RelativeHumidityPercent,
    int? WindSpeedMph,
    string WindDirection,
    int? PrecipitationProbabilityPercent);

internal sealed record ApiWeatherSnapshot(
    string PointsUrl,
    string ForecastUrl,
    string HourlyForecastUrl,
    string AlertsUrl,
    CurrentConditions CurrentConditions,
    IReadOnlyList<HourlyForecastPoint> HourlyForecast,
    IReadOnlyList<ForecastPeriod> DailyForecast,
    IReadOnlyList<NwsAlert> ActiveAlerts);

internal sealed record NormalizedWeatherSnapshot(
    string SourceName,
    IReadOnlyList<string> SourceUrls,
    NormalizedCurrentConditions? CurrentConditions,
    IReadOnlyList<NormalizedHourlyForecastEntry> HourlyForecast,
    IReadOnlyList<NormalizedDailyForecastEntry> DailyForecast,
    IReadOnlyList<string> ActiveAlerts,
    IReadOnlyList<string> Notes);

internal sealed record NormalizedCurrentConditions(
    string Summary,
    int? TemperatureFahrenheit,
    int? RelativeHumidityPercent,
    int? WindSpeedMph,
    string WindDirection,
    DateTimeOffset? LastUpdated);

internal sealed record NormalizedHourlyForecastEntry(
    DateTime LocalHour,
    int? TemperatureFahrenheit,
    int? RelativeHumidityPercent,
    int? WindSpeedMph,
    string WindDirection,
    int? PrecipitationProbabilityPercent);

internal sealed record NormalizedDailyForecastEntry(
    string PeriodName,
    int? TemperatureFahrenheit,
    string Summary);

internal sealed record ComparisonMismatch(
    string Section,
    string Field,
    string ApiValue,
    string PublicValue,
    string Classification,
    string Details);

internal sealed record ComparisonReport(
    bool Success,
    IReadOnlyList<string> SourceUrls,
    IReadOnlyList<string> Notes,
    IReadOnlyList<ComparisonMismatch> Mismatches)
{
    public string ToDisplayString()
    {
        var lines = new List<string>
        {
            Success ? "PASS: NWS API data is consistent with weather.gov." : "FAIL: NWS API data diverged from weather.gov.",
            string.Empty,
            "Source URLs:"
        };

        lines.AddRange(SourceUrls.Select(url => $"- {url}"));

        if (Notes.Count > 0)
        {
            lines.Add(string.Empty);
            lines.Add("Notes:");
            lines.AddRange(Notes.Select(note => $"- {note}"));
        }

        if (Mismatches.Count > 0)
        {
            lines.Add(string.Empty);
            lines.Add("Mismatches:");
            lines.AddRange(Mismatches.Select(mismatch =>
                $"- [{mismatch.Classification}] {mismatch.Section}/{mismatch.Field}: API='{mismatch.ApiValue}' Public='{mismatch.PublicValue}' ({mismatch.Details})"));
        }

        return string.Join(Environment.NewLine, lines);
    }
}
