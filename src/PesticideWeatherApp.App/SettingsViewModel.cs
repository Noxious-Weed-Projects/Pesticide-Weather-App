using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using PesticideWeatherApp.Application;

namespace PesticideWeatherApp.App;

public sealed class SettingsViewModel(ISpraySettingsStore settingsStore) : ObservableObject
{
    private Command? saveCommand;
    private Command? restoreDefaultsCommand;
    private SprayRuleOptions baseline = new();
    private UnitSystem units;
    private int selectedUnitIndex;
    private string errorText = string.Empty;
    private bool isLoading;

    /// <summary>Raised after a successful save so the page can close.</summary>
    public event EventHandler? Saved;

    public ObservableCollection<ThresholdGroupItem> Groups { get; } = [];

    // Order matches the UnitSystem enum values.
    public string[] UnitChoices { get; } = ["Fahrenheit and mph", "Celsius and km/h"];

    public ICommand SaveCommand => saveCommand ??= new Command(Save);
    public ICommand RestoreDefaultsCommand => restoreDefaultsCommand ??= new Command(RestoreDefaults);

    public int SelectedUnitIndex
    {
        get => selectedUnitIndex;
        set
        {
            if (!SetProperty(ref selectedUnitIndex, value) || isLoading || value < 0)
            {
                return;
            }

            // Keep what has been typed so far, then show every value in the new units.
            baseline = SpraySettingsEditor.ApplyParseable(baseline, units, CollectTexts(), CultureInfo.CurrentCulture);
            units = (UnitSystem)value;
            ShowFields();
        }
    }

    public string ErrorText
    {
        get => errorText;
        private set
        {
            if (SetProperty(ref errorText, value))
            {
                OnPropertyChanged(nameof(HasErrors));
            }
        }
    }

    public bool HasErrors => ErrorText.Length > 0;

    /// <summary>Fills the form from the saved settings, discarding unsaved edits.</summary>
    public void Load()
    {
        var saved = settingsStore.Current;
        Show(saved.Thresholds, saved.Units);
    }

    private void RestoreDefaults()
    {
        // Fills the form only; nothing changes until Save.
        Show(new SprayRuleOptions(), UnitSystem.Imperial);
    }

    private void Save()
    {
        var result = SpraySettingsEditor.Apply(baseline, units, CollectTexts(), CultureInfo.CurrentCulture);
        var errors = result.Settings is null ? result.Errors : settingsStore.Save(result.Settings);
        if (errors.Count > 0)
        {
            ErrorText = string.Join(Environment.NewLine, errors);
            return;
        }

        ErrorText = string.Empty;
        Saved?.Invoke(this, EventArgs.Empty);
    }

    private void Show(SprayRuleOptions thresholds, UnitSystem unitSystem)
    {
        baseline = thresholds;
        units = unitSystem;

        isLoading = true;
        SelectedUnitIndex = (int)unitSystem;
        isLoading = false;

        ErrorText = string.Empty;
        ShowFields();
    }

    private void ShowFields()
    {
        var fields = SpraySettingsEditor.ToEditable(baseline, units, CultureInfo.CurrentCulture);
        Groups.Clear();
        foreach (var group in fields.GroupBy(field => field.Group))
        {
            Groups.Add(new ThresholdGroupItem(
                group.Key,
                group.Select(field => new ThresholdFieldItem(field.Key, field.Label, field.Unit, field.Text)).ToList()));
        }
    }

    private Dictionary<string, string> CollectTexts() =>
        Groups.SelectMany(group => group.Fields).ToDictionary(field => field.Key, field => field.Text ?? string.Empty);
}

public sealed record ThresholdGroupItem(string Name, IReadOnlyList<ThresholdFieldItem> Fields);

public sealed class ThresholdFieldItem(string key, string label, string unit, string text) : ObservableObject
{
    private string text = text;

    public string Key { get; } = key;
    public string Label { get; } = label;
    public string Unit { get; } = unit;

    public string Text
    {
        get => text;
        set => SetProperty(ref text, value);
    }
}
