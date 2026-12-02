using System.Text.Json;
using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Application;

/// <summary>The last good weather result for each location, kept for when fresh data cannot be loaded.</summary>
public interface IWeatherReportCache
{
    /// <summary>Keeps a result as the last good one for a location. Never throws; a result that cannot be kept is dropped.</summary>
    void Save(string locationKey, WeatherReport report);

    /// <summary>The last good result for a location, or null when there is none.</summary>
    WeatherReport? Find(string locationKey);
}

/// <summary>Keeps the last good results as JSON. Unreadable saved data is treated as nothing saved.</summary>
public sealed class WeatherReportCache(ISettingsStorage storage) : IWeatherReportCache
{
    /// <summary>The device location plus the fields a user is likely to switch between in a day.</summary>
    public const int MaximumLocations = 8;

    private readonly object gate = new();
    private Dictionary<string, WeatherReport>? reports;

    public void Save(string locationKey, WeatherReport report)
    {
        lock (gate)
        {
            var next = new Dictionary<string, WeatherReport>(Current) { [locationKey] = report };
            foreach (var oldest in next
                         .OrderByDescending(entry => entry.Value.RetrievedAt)
                         .Skip(MaximumLocations)
                         .Select(entry => entry.Key)
                         .ToList())
            {
                next.Remove(oldest);
            }

            // Kept in memory even if the write fails, so it still helps for the rest of this run.
            reports = next;

            try
            {
                storage.Write(JsonSerializer.Serialize(next));
            }
            catch (Exception)
            {
                // Saving is a convenience; a full disk must not turn a good load into an error.
            }
        }
    }

    public WeatherReport? Find(string locationKey)
    {
        lock (gate)
        {
            return Current.GetValueOrDefault(locationKey);
        }
    }

    private Dictionary<string, WeatherReport> Current => reports ??= Load();

    private Dictionary<string, WeatherReport> Load()
    {
        try
        {
            var json = storage.Read();
            if (string.IsNullOrWhiteSpace(json))
            {
                return [];
            }

            var loaded = JsonSerializer.Deserialize<Dictionary<string, WeatherReport>>(json) ?? [];
            return loaded
                .Where(entry => IsUsable(entry.Value))
                .ToDictionary(entry => entry.Key, entry => entry.Value);
        }
        catch (Exception)
        {
            // Unreadable or damaged saved data, or storage that cannot be read: start with nothing saved.
            return [];
        }
    }

    private static bool IsUsable(WeatherReport? report) =>
        report is
        {
            Location.Coordinate: not null,
            CurrentConditions: not null,
            HourlyForecast: not null,
            DailyForecast: not null,
            NwsAlerts: not null
        } &&
        report.HourlyForecast.All(hour => hour is { Graphic: not null, ShortForecast: not null, WindDirection: not null }) &&
        report.DailyForecast.All(period => period is { Graphic: not null }) &&
        report.NwsAlerts.All(alert => alert is { Event: not null });
}
