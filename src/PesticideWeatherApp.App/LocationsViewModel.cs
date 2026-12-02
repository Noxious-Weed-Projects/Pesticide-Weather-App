using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using PesticideWeatherApp.Application;
using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.App;

public sealed class LocationsViewModel(
    ISavedFieldStore fieldStore,
    ILocationService locationService,
    INwsWeatherService nwsWeatherService,
    IPlaceSearch placeSearch) : ObservableObject
{
    private const int PlaceResultsShown = 8;

    private int searchVersion;
    private string searchText = string.Empty;
    private string searchStatus = string.Empty;
    private string? nameFilledFromPlace;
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

    /// <summary>Places matching <see cref="SearchText"/>, best match first.</summary>
    public ObservableCollection<PlaceResultItem> PlaceResults { get; } = [];

    /// <summary>A town or city name to look up in the place list bundled with the app.</summary>
    public string SearchText
    {
        get => searchText;
        set
        {
            if (SetProperty(ref searchText, value))
            {
                _ = SearchPlacesAsync(value);
            }
        }
    }

    /// <summary>Says what happened to the search: nothing found, or which place was filled in.</summary>
    public string SearchStatus
    {
        get => searchStatus;
        private set
        {
            if (SetProperty(ref searchStatus, value))
            {
                OnPropertyChanged(nameof(HasSearchStatus));
            }
        }
    }

    public bool HasSearchStatus => SearchStatus.Length > 0;
    public bool HasPlaceResults => PlaceResults.Count > 0;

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

    private async Task SearchPlacesAsync(string text)
    {
        // Typing ahead of a slow first search must not let an older answer replace a newer one.
        var version = ++searchVersion;

        IReadOnlyList<Place> places;
        string status;
        try
        {
            // One more than is shown, to know whether the list was cut short.
            places = await placeSearch.SearchAsync(text, PlaceResultsShown + 1);
            if (places.Count > PlaceResultsShown)
            {
                places = places.Take(PlaceResultsShown).ToList();
                status = text.Contains(',')
                    ? "More places match than are shown. Type more of the name to narrow the list."
                    : "More places match than are shown. Add the state to narrow the list, for example \"Lexington, NE\".";
            }
            else
            {
                status = places.Count == 0 && text.Trim().Length >= PlaceIndex.MinimumQueryLength
                    ? "No place found with that name. Check the spelling, or enter the latitude and longitude below."
                    : string.Empty;
            }
        }
        catch (Exception exception)
        {
            places = [];
            status = $"The place list could not be read. Enter the latitude and longitude below. {exception.Message}";
        }

        if (version != searchVersion)
        {
            return;
        }

        PlaceResults.Clear();
        foreach (var place in places)
        {
            PlaceResults.Add(new PlaceResultItem(
                place.DisplayName,
                place.Coordinate.DisplayLabel,
                new Command(() => UsePlace(place))));
        }

        SearchStatus = status;
        OnPropertyChanged(nameof(HasPlaceResults));
    }

    /// <summary>Fills in the new field from a place. The field is still checked and saved by Add field.</summary>
    private void UsePlace(Place place)
    {
        LatitudeText = place.Coordinate.Latitude.ToString("F4", CultureInfo.CurrentCulture);
        LongitudeText = place.Coordinate.Longitude.ToString("F4", CultureInfo.CurrentCulture);

        // Keep a name the user typed, but replace one that came from an earlier place.
        if (string.IsNullOrWhiteSpace(NameText) || NameText == nameFilledFromPlace)
        {
            NameText = place.Name;
            nameFilledFromPlace = place.Name;
        }

        ErrorText = string.Empty;

        // Clear the search without starting another one for the empty text.
        searchVersion++;
        searchText = string.Empty;
        OnPropertyChanged(nameof(SearchText));
        PlaceResults.Clear();
        OnPropertyChanged(nameof(HasPlaceResults));
        SearchStatus = $"Filled in from {place.DisplayName}. This is the middle of the place, so adjust the latitude and longitude for your field if you need to, then choose Add field.";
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

            // The coordinates no longer come from a place that was looked up.
            SearchStatus = string.Empty;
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
            nameFilledFromPlace = null;
            SearchStatus = string.Empty;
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

public sealed record PlaceResultItem(string Title, string Detail, System.Windows.Input.ICommand UseCommand);
