namespace PesticideWeatherApp.Application;

/// <summary>Everything the user can change: spray thresholds and display units.</summary>
public sealed record SpraySettings
{
    public SprayRuleOptions Thresholds { get; init; } = new();
    public UnitSystem Units { get; init; } = UnitSystem.Imperial;
}

/// <summary>The current settings. Rules read <see cref="Current"/> on every evaluation, so a save takes effect at once.</summary>
public interface ISpraySettingsStore
{
    SpraySettings Current { get; }

    /// <summary>Raised after settings are saved or reset.</summary>
    event EventHandler? Changed;

    /// <summary>Validates and saves. Returns the problems found; nothing is saved unless the list is empty.</summary>
    IReadOnlyList<string> Save(SpraySettings settings);

    /// <summary>Restores the default thresholds and units.</summary>
    void Reset();
}

/// <summary>Where the settings text is kept between runs.</summary>
public interface ISettingsStorage
{
    string? Read();
    void Write(string value);
}

/// <summary>Settings that never change. Used where no saved settings are involved, such as tests.</summary>
public sealed class FixedSpraySettings(SpraySettings settings) : ISpraySettingsStore
{
    public FixedSpraySettings(SprayRuleOptions thresholds)
        : this(new SpraySettings { Thresholds = thresholds })
    {
    }

    public SpraySettings Current => settings;

    public event EventHandler? Changed
    {
        add { }
        remove { }
    }

    public IReadOnlyList<string> Save(SpraySettings settings) => ["These settings cannot be changed."];

    public void Reset()
    {
    }
}
