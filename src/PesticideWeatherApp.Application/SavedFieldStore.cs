using System.Text.Json;
using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Application;

/// <summary>The user's saved fields and which location the dashboard shows.</summary>
public interface ISavedFieldStore
{
    IReadOnlyList<SavedField> Fields { get; }

    /// <summary>The saved field the dashboard shows, or null to follow the device's own location.</summary>
    SavedField? ActiveField { get; }

    /// <summary>Raised when the location the dashboard should show has changed.</summary>
    event EventHandler? ActiveLocationChanged;

    /// <summary>Saves a field and makes it the active location.</summary>
    SavedField Add(string name, GeoCoordinate coordinate, string placeName);

    /// <summary>Removes a field. If it was active, the dashboard goes back to the device's location.</summary>
    void Remove(string id);

    /// <summary>Makes a saved field active, or pass null to follow the device's location.</summary>
    void SetActive(string? id);
}

/// <summary>Keeps saved fields as JSON. Unreadable saved data is treated as no saved fields.</summary>
public sealed class SavedFieldStore(ISettingsStorage storage) : ISavedFieldStore
{
    private readonly object gate = new();
    private State? state;

    public event EventHandler? ActiveLocationChanged;

    public IReadOnlyList<SavedField> Fields
    {
        get
        {
            lock (gate)
            {
                return Current.Fields.ToList();
            }
        }
    }

    public SavedField? ActiveField
    {
        get
        {
            lock (gate)
            {
                return FindActive(Current);
            }
        }
    }

    public SavedField Add(string name, GeoCoordinate coordinate, string placeName)
    {
        var field = new SavedField(Guid.NewGuid().ToString("N"), name.Trim(), coordinate, placeName);
        lock (gate)
        {
            Store(new State([.. Current.Fields, field], field.Id));
        }

        ActiveLocationChanged?.Invoke(this, EventArgs.Empty);
        return field;
    }

    public void Remove(string id)
    {
        bool activeChanged;
        lock (gate)
        {
            var current = Current;
            if (current.Fields.All(field => field.Id != id))
            {
                return;
            }

            activeChanged = current.ActiveFieldId == id;
            Store(new State(
                current.Fields.Where(field => field.Id != id).ToList(),
                activeChanged ? null : current.ActiveFieldId));
        }

        if (activeChanged)
        {
            ActiveLocationChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void SetActive(string? id)
    {
        lock (gate)
        {
            var current = Current;
            if (id is not null && current.Fields.All(field => field.Id != id))
            {
                return;
            }

            if (FindActive(current)?.Id == id)
            {
                return;
            }

            Store(current with { ActiveFieldId = id });
        }

        ActiveLocationChanged?.Invoke(this, EventArgs.Empty);
    }

    private State Current => state ??= Load();

    private static SavedField? FindActive(State current) =>
        current.ActiveFieldId is null ? null : current.Fields.FirstOrDefault(field => field.Id == current.ActiveFieldId);

    private void Store(State next)
    {
        storage.Write(JsonSerializer.Serialize(next));
        state = next;
    }

    private State Load()
    {
        try
        {
            var json = storage.Read();
            if (string.IsNullOrWhiteSpace(json))
            {
                return State.Empty;
            }

            var loaded = JsonSerializer.Deserialize<State>(json);
            if (loaded?.Fields is null)
            {
                return State.Empty;
            }

            var fields = loaded.Fields.Where(IsUsable).ToList();
            return new State(fields, loaded.ActiveFieldId);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            return State.Empty;
        }
    }

    private static bool IsUsable(SavedField? field) =>
        field is { Id.Length: > 0, Name.Length: > 0, Coordinate: not null } &&
        FieldEntryParser.IsValidCoordinate(field.Coordinate.Latitude, field.Coordinate.Longitude);

    private sealed record State(IReadOnlyList<SavedField> Fields, string? ActiveFieldId)
    {
        public static State Empty { get; } = new([], null);
    }
}
