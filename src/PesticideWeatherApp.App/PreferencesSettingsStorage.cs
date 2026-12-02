using PesticideWeatherApp.Application;

namespace PesticideWeatherApp.App;

/// <summary>Keeps one piece of saved text in the device's app preferences.</summary>
public sealed class PreferencesSettingsStorage(string key) : ISettingsStorage
{
    public string? Read() => Preferences.Default.Get<string?>(key, null);

    public void Write(string value) => Preferences.Default.Set(key, value);
}
