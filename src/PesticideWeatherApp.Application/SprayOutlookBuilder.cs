using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Application;

public sealed class SprayOutlookBuilder(ISprayRuleEngine engine, ISpraySettingsStore settings) : ISprayOutlookBuilder
{
    public SprayOutlookBuilder(ISprayRuleEngine engine, SprayRuleOptions options)
        : this(engine, new FixedSpraySettings(options))
    {
    }

    public SprayOutlook Build(
        SprayVerdict currentVerdict,
        IReadOnlyList<HourlyForecastPoint> hourlyForecast,
        IReadOnlyList<NwsAlert> nwsAlerts,
        GeoCoordinate coordinate)
    {
        var now = currentVerdict.EvaluatedAt;
        var horizon = now.AddHours(settings.Current.Thresholds.OutlookHours);

        var hours = hourlyForecast
            .Where(point => point.EndTime > now && point.StartTime < horizon)
            .OrderBy(point => point.StartTime)
            .Select(point => new SprayHourOutlook(
                point.StartTime,
                point.EndTime,
                engine.EvaluateForecastHour(point, hourlyForecast, nwsAlerts, coordinate)))
            .ToList();

        // The observation, not the forecast, decides the hour already under way.
        var upcoming = hours.Where(hour => hour.StartTime > now).ToList();
        var window = currentVerdict.Status == SprayStatus.Go
            ? FindOpenWindow(now, hours, upcoming)
            : FindNextWindow(upcoming);

        return new SprayOutlook(hours, window);
    }

    private static SprayWindow? FindOpenWindow(
        DateTimeOffset now,
        IReadOnlyList<SprayHourOutlook> hours,
        IReadOnlyList<SprayHourOutlook> upcoming)
    {
        if (hours.Count == 0)
        {
            return null;
        }

        var closing = upcoming.FirstOrDefault(hour => hour.Status != SprayStatus.Go);
        return closing is null
            ? new SprayWindow(now, hours[^1].EndTime, IsOpenNow: true, ReachesEndOfForecast: true, ClosingConcern: null)
            : new SprayWindow(now, closing.StartTime, IsOpenNow: true, ReachesEndOfForecast: false, WorstConcern(closing));
    }

    private static SprayWindow? FindNextWindow(IReadOnlyList<SprayHourOutlook> upcoming)
    {
        var startIndex = -1;
        for (var index = 0; index < upcoming.Count; index++)
        {
            if (upcoming[index].Status == SprayStatus.Go)
            {
                startIndex = index;
                break;
            }
        }

        if (startIndex < 0)
        {
            return null;
        }

        var endIndex = startIndex;
        while (endIndex + 1 < upcoming.Count && upcoming[endIndex + 1].Status == SprayStatus.Go)
        {
            endIndex++;
        }

        var reachesEnd = endIndex == upcoming.Count - 1;
        return new SprayWindow(
            upcoming[startIndex].StartTime,
            upcoming[endIndex].EndTime,
            IsOpenNow: false,
            reachesEnd,
            reachesEnd ? null : WorstConcern(upcoming[endIndex + 1]));
    }

    private static SprayFactorResult? WorstConcern(SprayHourOutlook hour) =>
        hour.Verdict.Concerns.FirstOrDefault();
}
