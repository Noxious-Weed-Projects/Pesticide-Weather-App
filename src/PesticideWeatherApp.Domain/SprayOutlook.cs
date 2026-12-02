namespace PesticideWeatherApp.Domain;

/// <summary>The spray verdict for one forecast hour.</summary>
public sealed record SprayHourOutlook(
    DateTimeOffset StartTime,
    DateTimeOffset EndTime,
    SprayVerdict Verdict)
{
    public SprayStatus Status => Verdict.Status;
    public string HourDisplay => $"{StartTime:h tt}";
}

/// <summary>A continuous stretch of Go conditions.</summary>
/// <param name="IsOpenNow">True when conditions are Go now, so <paramref name="Start"/> is the current time.</param>
/// <param name="ReachesEndOfForecast">True when conditions are still Go at the last forecast hour, so the real end is unknown.</param>
/// <param name="ClosingConcern">The worst factor in the hour that ends the window; null when the window reaches the end of the forecast.</param>
public sealed record SprayWindow(
    DateTimeOffset Start,
    DateTimeOffset End,
    bool IsOpenNow,
    bool ReachesEndOfForecast,
    SprayFactorResult? ClosingConcern)
{
    public TimeSpan Duration => End - Start;
}

/// <summary>Hour-by-hour spray verdicts and the next Go window.</summary>
/// <param name="Hours">Forecast hours from the current hour onward, in time order.</param>
/// <param name="NextWindow">The current Go window if open now, otherwise the next one; null when none is forecast.</param>
public sealed record SprayOutlook(
    IReadOnlyList<SprayHourOutlook> Hours,
    SprayWindow? NextWindow);
