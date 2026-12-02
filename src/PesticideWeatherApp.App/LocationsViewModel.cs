using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using PesticideWeatherApp.Application;
using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.App;

public sealed class LocationsViewModel(
    ISavedFieldStore fieldStore,
    ILocationService locationService,
    INwsWeatherService nwsWeatherService) : ObservableObject
{
    private Command? useDeviceCommand;
    private Command? addFieldCommand;
    private Command? fillFromDeviceCommand;
    private string nameText = string.Empty;
    private string latitudeText = string.Empty;
    private string longitudeText = string.Empty;
    private string errorText = string.Empty;
    private string deviceStatus = string.Empty;
    private bool isDeviceActive;
    private bool isBusy;

    /// <summary>Asks the user to confirm removing a field. Set by the page.</summary>
    public Func<string, Task<bool>>? ConfirmRemoveAsync { get; set; }

    public ObservableCollection<SavedFieldItem> Fields { get; } = [];

    public ICommand UseDeviceCommand => useDeviceCommand ??= new Command(() =>
    {
        fieldStore.SetActive(null);
        Refresh();
    });

    public ICommand AddFieldCommand => addFieldCommand ??= new Command(async () => await AddFieldAsync(), () => !IsBusy);
    public ICommand FillFromDeviceCommand => fillFromDeviceCommand ??= new Command(async () => await FillFromDeviceAsync(), () => !IsBusy);

    public string NameText
    {
        get => nameText;
        set => SetProperty(ref nameText, value);
    }

    public string LatitudeText
    {
        get => latitudeText;
        set => SetProperty(ref latitudeText, value);
    }

    public string LongitudeText
    {
        get => longitudeText;
        set => SetProperty(ref longitudeText, value);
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

    public string DeviceStatus
    {
        get => deviceStatus;
        private set => SetProperty(ref deviceStatus, value);
    }

    public bool IsDeviceActive
    {
        get => isDeviceActive;
        private set
        {
            if (SetProperty(ref isDeviceActive, value))
            {
                OnPropertyChanged(nameof(IsDeviceNotActive));
            }
        }
    }

    public bool IsDeviceNotActive => !IsDeviceActive;

    public bool IsBusy
    {
        get => isBusy;
        private set
        {
            if (SetProperty(ref isBusy, value))
            {
                addFieldCommand?.ChangeCanExecute();
                fillFromDeviceCommand?.ChangeCanExecute();
            }
        }
    }

    public bool HasFields => Fields.Count > 0;
    public bool HasNoFields => Fields.Count == 0;

    /// <summary>Shows the saved fields and which location is in use.</summary>
    public void Refresh()
    {
        var active = fieldStore.ActiveField;
        IsDeviceActive = active is null;
        DeviceStatus = active is null
            ? "In use. The dashboard follows this device's location."
            : "Not in use.";

        Fields.Clear();
        foreach (var field in fieldStore.Fields)
        {
            var isActive = field.Id == active?.Id;
            Fields.Add(new SavedFieldItem(
                field.Name,
                string.IsNullOrWhiteSpace(field.PlaceName)
                    ? field.Coordinate.DisplayLabel
                    : $"Near {field.PlaceName} ({field.Coordinate.DisplayLabel})",
                isActive,
                new Command(() =>
                {
                    fieldStore.SetActive(field.Id);
                    Refresh();
                }),
                new Command(async () => await RemoveAsync(field))));
        }

        OnPropertyChanged(nameof(HasFields));
        OnPropertyChanged(nameof(HasNoFields));
    }

    private async Task RemoveAsync(SavedField field)
    {
        if (ConfirmRemoveAsync is not null && !await ConfirmRemoveAsync(field.Name))
        {
            return;
        }

        fieldStore.Remove(field.Id);
        Refresh();
    }

    private async Task FillFromDeviceAsync()
    {
        try
        {
            IsBusy = true;
            ErrorText = string.Empty;

            var result = await locationService.GetCurrentLocationAsync(CancellationToken.None);
            if (result.Availability != LocationAvailability.Success || result.Coordinate is null)
            {
                ErrorText = result.Message;
                return;
            }

            LatitudeText = result.Coordinate.Latitude.ToString("F4", CultureInfo.CurrentCulture);
            LongitudeText = result.Coordinate.Longitude.ToString("F4", CultureInfo.CurrentCulture);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task AddFieldAsync()
    {
        var entry = FieldEntryParser.Parse(NameText, LatitudeText, LongitudeText, CultureInfo.CurrentCulture, fieldStore.Fields);
        if (!entry.IsValid)
        {
            ErrorText = string.Join(Environment.NewLine, entry.Errors);
            return;
        }

        try
        {
            IsBusy = true;
            ErrorText = string.Empty;

            // Checking with NWS confirms the point is in the area served and gives the nearest place name.
            var resolved = await nwsWeatherService.ResolveLocationAsync(entry.Coordinate!, CancellationToken.None);

            try
            {
                fieldStore.Add(entry.Name!, entry.Coordinate!, resolved.ForecastZoneName);
            }
            catch (Exception exception)
            {
                ErrorText = $"The location is in the area served, but the field could not be saved on this device. {exception.Message}";
                return;
            }

            NameText = string.Empty;
            LatitudeText = string.Empty;
            LongitudeText = string.Empty;
            Refresh();
        }
        catch (LocationOutsideServiceAreaException)
        {
            ErrorText = $"{LocationOutsideServiceAreaException.UserMessage} Check the latitude and longitude; longitudes in the United States are negative.";
        }
        catch (Exception exception)
        {
            ErrorText = $"The location could not be checked with the National Weather Service, so the field was not saved. {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }
}

public sealed record SavedFieldItem(string Name, string Detail, bool IsActive, ICommand UseCommand, ICommand RemoveCommand)
{
    public bool IsNotActive => !IsActive;
    public string Status => IsActive ? "In use" : string.Empty;
    public string BorderHex => IsActive ? "#2F7A3B" : "#D5CEBC";
}
