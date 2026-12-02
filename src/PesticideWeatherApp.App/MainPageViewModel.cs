using System.Collections.ObjectModel;
using System.Windows.Input;
using PesticideWeatherApp.Application;
using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.App;

public sealed class MainPageViewModel(IWeatherDashboardService dashboardService) : ObservableObject
{
    private const int HourlyItemsShown = 12;

    private Command? refreshCommand;
    private bool isBusy;
    private bool hasSnapshot;
    private string stateTitle = "Pesticide Weather App";
    private string stateMessage = "Load weather to validate location, retrieve NWS data, and check spray conditions for Rush County, Kansas.";
    private string locationLabel = "Rush County, Kansas only";
    private string lastUpdated = "Not yet loaded";
    private string currentTemperature = "--";
    private string currentSummary = "Waiting for weather data";
    private string currentSource = string.Empty;
    private string currentGraphicSymbol = "READY";
    private string currentGraphicLabel = "Current Conditions";
    private string currentGraphicBackground = "#E8ECE4";
    private string currentGraphicAccent = "#3D6B45";
    private double currentGraphicFill = 0.1;

    public ObservableCollection<DashboardAlertItem> AlertItems { get; } = [];
    public ObservableCollection<QuickFactItem> QuickFacts { get; } = [];
    public ObservableCollection<ForecastDisplayItem> HourlyItems { get; } = [];
    public ObservableCollection<ForecastDisplayItem> DailyItems { get; } = [];

    public ICommand RefreshCommand => refreshCommand ??= new Command(async () => await LoadAsync(), () => !IsBusy);

    public bool IsBusy
    {
        get => isBusy;
        private set
        {
            if (SetProperty(ref isBusy, value))
            {
                OnPropertyChanged(nameof(IsNotBusy));
            }
        }
    }

    public bool IsNotBusy => !IsBusy;

    public bool HasSnapshot
    {
        get => hasSnapshot;
        private set => SetProperty(ref hasSnapshot, value);
    }

    public string StateTitle
    {
        get => stateTitle;
        private set => SetProperty(ref stateTitle, value);
    }

    public string StateMessage
    {
        get => stateMessage;
        private set => SetProperty(ref stateMessage, value);
    }

    public string LocationLabel
    {
        get => locationLabel;
        private set => SetProperty(ref locationLabel, value);
    }

    public string LastUpdated
    {
        get => lastUpdated;
        private set => SetProperty(ref lastUpdated, value);
    }

    public string CurrentTemperature
    {
        get => currentTemperature;
        private set => SetProperty(ref currentTemperature, value);
    }

    public string CurrentSummary
    {
        get => currentSummary;
        private set => SetProperty(ref currentSummary, value);
    }

    public string CurrentSource
    {
        get => currentSource;
        private set => SetProperty(ref currentSource, value);
    }

    public string CurrentGraphicSymbol
    {
        get => currentGraphicSymbol;
        private set => SetProperty(ref currentGraphicSymbol, value);
    }

    public string CurrentGraphicLabel
    {
        get => currentGraphicLabel;
        private set => SetProperty(ref currentGraphicLabel, value);
    }

    public string CurrentGraphicBackground
    {
        get => currentGraphicBackground;
        private set => SetProperty(ref currentGraphicBackground, value);
    }

    public string CurrentGraphicAccent
    {
        get => currentGraphicAccent;
        private set => SetProperty(ref currentGraphicAccent, value);
    }

    public double CurrentGraphicFill
    {
        get => currentGraphicFill;
        private set => SetProperty(ref currentGraphicFill, value);
    }

    public bool HasAlerts => AlertItems.Count > 0;
    public bool HasHourly => HourlyItems.Count > 0;
    public bool HasDaily => DailyItems.Count > 0;

    public async Task InitializeAsync()
    {
        if (!HasSnapshot && !IsBusy)
        {
            await LoadAsync();
        }
    }

    public async Task LoadAsync()
    {
        if (IsBusy)
        {
            return;
        }

        try
        {
            IsBusy = true;
            StateTitle = "Checking Rush County location";
            StateMessage = "Resolving device location against NWS zone KSZ046 and loading live weather.";

            var result = await dashboardService.LoadAsync(CancellationToken.None);
            if (result.Status != DashboardStatus.Ready || result.Snapshot is null)
            {
                HasSnapshot = false;
                StateTitle = result.Status switch
                {
                    DashboardStatus.OutOfArea => "Outside Rush County",
                    DashboardStatus.LocationUnavailable => "Location Needed",
                    _ => "Weather Unavailable"
                };
                StateMessage = result.Message;
                LocationLabel = "Rush County, Kansas only";
                LastUpdated = $"Attempted {DateTime.Now:g}";
                AlertItems.Clear();
                QuickFacts.Clear();
                HourlyItems.Clear();
                DailyItems.Clear();
                RaiseCollectionFlags();
                return;
            }

            ApplySnapshot(result.Snapshot);
            StateTitle = "Rush County Spray Dashboard";
            StateMessage = result.Message;
            HasSnapshot = true;
        }
        finally
        {
            IsBusy = false;
            refreshCommand?.ChangeCanExecute();
        }
    }

    private void ApplySnapshot(WeatherDashboardSnapshot snapshot)
    {
        LocationLabel = $"{snapshot.Location.ForecastZoneName} ({snapshot.Location.ForecastZoneId})";
        LastUpdated = $"Updated {snapshot.GeneratedAt.LocalDateTime:g}";
        CurrentTemperature = snapshot.CurrentConditions.TemperatureDisplay;
        CurrentSummary = snapshot.CurrentConditions.Summary;
        CurrentSource = snapshot.CurrentConditions.Source;
        CurrentGraphicSymbol = snapshot.CurrentGraphic.Symbol;
        CurrentGraphicLabel = snapshot.CurrentGraphic.Label;
        CurrentGraphicBackground = snapshot.CurrentGraphic.BackgroundHex;
        CurrentGraphicAccent = snapshot.CurrentGraphic.AccentHex;
        CurrentGraphicFill = snapshot.CurrentGraphic.FillPercent;

        AlertItems.ReplaceWith(snapshot.CustomAlerts.Select(MapCustomAlert));
        AlertItems.AddRange(snapshot.NwsAlerts.Select(MapNwsAlert));
        QuickFacts.ReplaceWith(CreateQuickFacts(snapshot.CurrentConditions));
        HourlyItems.ReplaceWith(snapshot.HourlyForecast.Take(HourlyItemsShown).Select(MapHourlyItem));
        DailyItems.ReplaceWith(snapshot.DailyForecast.Select(MapDailyItem));
        RaiseCollectionFlags();
    }

    private void RaiseCollectionFlags()
    {
        OnPropertyChanged(nameof(HasAlerts));
        OnPropertyChanged(nameof(HasHourly));
        OnPropertyChanged(nameof(HasDaily));
    }

    private static IEnumerable<QuickFactItem> CreateQuickFacts(CurrentConditions currentConditions)
    {
        yield return new QuickFactItem("Temperature", currentConditions.TemperatureDisplay, currentConditions.Summary);
        yield return new QuickFactItem("Wind", currentConditions.WindDisplay, $"Gusts {currentConditions.GustDisplay}");
        yield return new QuickFactItem("Humidity", currentConditions.HumidityDisplay, "Relative humidity");
        yield return new QuickFactItem("Rain Risk", currentConditions.PrecipitationProbabilityPercent is null ? "N/A" : $"{currentConditions.PrecipitationProbabilityPercent}%", "Near-term precipitation chance");
        yield return new QuickFactItem("Observed", currentConditions.Timestamp.LocalDateTime.ToString("g"), currentConditions.Source);
    }

    private static DashboardAlertItem MapCustomAlert(CustomOperationalAlert alert)
    {
        return new DashboardAlertItem(
            alert.Title,
            alert.Source,
            alert.Reason,
            alert.TimeContext,
            ToAccentHex(alert.Severity));
    }

    private static DashboardAlertItem MapNwsAlert(NwsAlert alert)
    {
        return new DashboardAlertItem(
            alert.Event,
            alert.Source,
            alert.Headline,
            alert.Ends is null ? "Monitor NWS updates" : $"Until {alert.Ends.Value.LocalDateTime:g}",
            ToAccentHex(alert.Severity));
    }

    private static ForecastDisplayItem MapHourlyItem(HourlyForecastPoint point)
    {
        return new ForecastDisplayItem(
            point.HourDisplay,
            $"{point.TemperatureDisplay} | {point.WindDisplay}",
            point.PrecipitationProbabilityPercent is null ? "Rain N/A" : $"Rain {point.PrecipitationProbabilityPercent}%",
            point.ShortForecast,
            point.Graphic.Symbol,
            point.Graphic.BackgroundHex,
            point.Graphic.AccentHex,
            point.Graphic.FillPercent);
    }

    private static ForecastDisplayItem MapDailyItem(ForecastPeriod period)
    {
        return new ForecastDisplayItem(
            period.Name,
            $"{period.TemperatureDisplay} | {period.WindText}",
            period.PrecipitationProbabilityPercent is null ? "Rain N/A" : $"Rain {period.PrecipitationProbabilityPercent}%",
            period.DetailedForecast,
            period.Graphic.Symbol,
            period.Graphic.BackgroundHex,
            period.Graphic.AccentHex,
            period.Graphic.FillPercent);
    }

    private static string ToAccentHex(AlertSeverity severity) =>
        severity switch
        {
            AlertSeverity.Critical => "#A63B2D",
            AlertSeverity.Warning => "#C96D1C",
            AlertSeverity.Advisory => "#2E6A96",
            _ => "#4D7052"
        };
}

public sealed record DashboardAlertItem(string Title, string Source, string Reason, string TimeContext, string AccentHex);

public sealed record QuickFactItem(string Label, string Value, string Detail);

public sealed record ForecastDisplayItem(string Title, string Meta, string Rain, string Detail, string GraphicSymbol, string GraphicBackgroundHex, string GraphicAccentHex, double GraphicFill);

internal static class ObservableCollectionExtensions
{
    public static void ReplaceWith<T>(this ObservableCollection<T> collection, IEnumerable<T> items)
    {
        collection.Clear();
        foreach (var item in items)
        {
            collection.Add(item);
        }
    }

    public static void AddRange<T>(this ObservableCollection<T> collection, IEnumerable<T> items)
    {
        foreach (var item in items)
        {
            collection.Add(item);
        }
    }
}
