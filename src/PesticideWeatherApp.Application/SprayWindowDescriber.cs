using System.Globalization;
using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Application;

/// <summary>The spray-window message shown under the verdict.</summary>
public sealed record SprayWindowSummary(string Headline, string Detail);

/// <summary>Turns a spray outlook into plain wording. Times are shown in the forecast's own local time.</summary>
public static class SprayWindowDescriber
{
    public static SprayWindowSummary Describe(SprayOutlook outlook, DateTimeOffset now, int outlookHours)
    {
        if (outlook.Hours.Count == 0)
        {
            return new SprayWindowSummary("Hourly forecast unavailable", "Spray windows cannot be worked out without the hourly forecast.");
        }

        if (outlook.NextWindow is not { } window)
        {
            return new SprayWindowSummary(
                $"No Go window in the next {outlookHours} hours",
                "No forecast hour meets every spray threshold. Check again after the next forecast update.");
        }

        var duration = FormatDuration(window.Duration);
        var end = FormatTime(window.End, now);

        if (window.IsOpenNow)
        {
            return window.ReachesEndOfForecast
                ? new SprayWindowSummary(
                    $"Go window open through {end}",
                    $"Conditions stay Go to the end of the hourly forecast, about {duration} from now.")
                : new SprayWindowSummary(
                    $"Go window open until {end}",
                    $"About {duration} left. {FormatClosing(window)}");
        }

        var start = FormatTime(window.Start, now);
        return window.ReachesEndOfForecast
            ? new SprayWindowSummary(
                $"Next Go window starts {start}",
                $"Conditions stay Go to the end of the hourly forecast at {end}, about {duration}.")
            : new SprayWindowSummary(
                $"Next Go window: {start} to {end}",
                $"Lasts about {duration}. {FormatClosing(window)}");
    }

    public static string FormatDuration(TimeSpan duration)
    {
        var totalMinutes = (int)Math.Round(Math.Max(0, duration.TotalMinutes));
        var hours = totalMinutes / 60;
        var minutes = totalMinutes % 60;

        return (hours, minutes) switch
        {
            (0, _) => $"{minutes} min",
            (_, 0) => $"{hours} h",
            _ => $"{hours} h {minutes} min"
        };
    }

    /// <summary>"2 PM" for a time on the same local day as <paramref name="now"/>, otherwise "Tue 2 PM".</summary>
    public static string FormatTime(DateTimeOffset time, DateTimeOffset now)
    {
        var sameDay = now.ToOffset(time.Offset).Date == time.Date;
        var format = time.Minute == 0 ? "h tt" : "h:mm tt";
        return time.ToString(sameDay ? format : $"ddd {format}", CultureInfo.InvariantCulture);
    }

    private static string FormatClosing(SprayWindow window) =>
        window.ClosingConcern is { } concern ? $"Then: {concern.Reason}" : string.Empty;
}
