using System.Text.Json;
using System.Text.Json.Serialization;

namespace PesticideWeatherApp.Application;

/// <summary>Loads and saves settings as JSON. Unreadable or invalid saved settings fall back to the defaults.</summary>
public sealed class SpraySettingsStore(ISettingsStorage storage) : ISpraySettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly object gate = new();
    private SpraySettings? current;

    public event EventHandler? Changed;

    public SpraySettings Current
    {
        get
        {
            lock (gate)
            {
                return current ??= Load();
            }
        }
    }

    public IReadOnlyList<string> Save(SpraySettings settings)
    {
        var errors = SprayRuleOptionsValidator.Validate(settings.Thresholds);
        if (errors.Count > 0)
        {
            return errors;
        }

        Store(settings);
        return [];
    }

    public void Reset() => Store(new SpraySettings());

    private void Store(SpraySettings settings)
    {
        lock (gate)
        {
            storage.Write(JsonSerializer.Serialize(settings, JsonOptions));
            current = settings;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private SpraySettings Load()
    {
        try
        {
            var json = storage.Read();
            if (string.IsNullOrWhiteSpace(json))
            {
                return new SpraySettings();
            }

            var loaded = JsonSerializer.Deserialize<SpraySettings>(json, JsonOptions);
            if (loaded?.Thresholds is null ||
                !Enum.IsDefined(loaded.Units) ||
                SprayRuleOptionsValidator.Validate(loaded.Thresholds).Count > 0)
            {
                return new SpraySettings();
            }

            return loaded;
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            return new SpraySettings();
        }
    }
}
