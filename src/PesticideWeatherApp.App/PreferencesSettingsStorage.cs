using PesticideWeatherApp.Application;

namespace PesticideWeatherApp.App;

/// <summary>Keeps the settings in the device's app preferences.</summary>
public sealed class PreferencesSettingsStorage : ISettingsStorage
{
    private const string Key = "spray-settings";

    public string? Read() => Preferences.Default.Get<string?>(Key, null);

    public void Write(string value) => Preferences.Default.Set(Key, value);
}
