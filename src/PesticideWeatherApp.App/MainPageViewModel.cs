using System.Collections.ObjectModel;
using System.Windows.Input;
using PesticideWeatherApp.Application;
using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.App;

public sealed class MainPageViewModel(
    IWeatherDashboardService dashboardService,
    ISpraySettingsStore settingsStore,
    TimeProvider timeProvider) : ObservableObject
{
    /// <summary>Spray conditions change within the hour, so an open dashboard reloads itself this often.</summary>
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(15);

    /// <summary>After a failed load, or while showing saved data, try again sooner.</summary>
    public static readonly TimeSpan RetryInterval = TimeSpan.FromMinutes(3);

    /// <summary>
    /// A freshly loaded reading left on screen longer than this (the computer slept, or reloads keep
    /// hanging) is hidden rather than shown as "now". Saved data has its own rules and banner.
    /// </summary>
    public static readonly TimeSpan HideFreshReadingAfter = TimeSpan.FromMinutes(30);

    private const int HourlyItemsShown = 12;
    private const string NoLocationLabel = "United States";

    private Command? refreshCommand;
    private bool isBusy;
    private bool reloadRequested;
    private bool hasSnapshot;
    private DateTimeOffset? dataTime;
    private DateTimeOffset? lastAttempt;
    private bool lastLoadWasFresh;
    private string savedDataNotice = string.Empty;
    private string stateTitle = "Pesticide Weather App";
    private string stateMessage = "Load weather to find your location, retrieve NWS data, and check spray conditions.";
    private string locationLabel = NoLocationLabel;
    private string lastUpdated = "Not yet loaded";
    private string currentTemperature = "--";
    private string currentSummary = "Waiting for weather data";
    private string currentSource = string.Empty;
    private string currentGraphicSymbol = "READY";
    private string currentGraphicLabel = "Current Conditions";
    private string currentGraphicBackground = "#E8ECE4";
    private string currentGraphicAccent = "#3D6B45";
    private double currentGraphicFill = 0.1;
    private string verdictStatus = string.Empty;
    private string verdictMessage = string.Empty;
    private string verdictAccent = GoAccent;
    private string verdictBackground = GoBackground;
    private string windowHeadline = string.Empty;
    private string windowDetail = string.Empty;
    private string missingFactors = string.Empty;

    public ObservableCollection<SprayFactorItem> FactorItems { get; } = [];
    public ObservableCollection<SprayHourItem> OutlookItems { get; } = [];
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

    /// <summary>Set while the dashboard shows saved data instead of a fresh load; empty otherwise.</summary>
    public string SavedDataNotice
    {
        get => savedDataNotice;
        private set
        {
            if (SetProperty(ref savedDataNotice, value))
            {
                OnPropertyChanged(nameof(IsShowingSavedData));
            }
        }
    }

    public bool IsShowingSavedData => SavedDataNotice.Length > 0;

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

    public string VerdictStatus
    {
        get => verdictStatus;
        private set => SetProperty(ref verdictStatus, value);
    }

    public string VerdictMessage
    {
        get => verdictMessage;
        private set => SetProperty(ref verdictMessage, value);
    }

    public string VerdictAccent
    {
        get => verdictAccent;
        private set => SetProperty(ref verdictAccent, value);
    }

    public string VerdictBackground
    {
        get => verdictBackground;
        private set => SetProperty(ref verdictBackground, value);
    }

    public string WindowHeadline
    {
        get => windowHeadline;
        private set => SetProperty(ref windowHeadline, value);
    }

    public string WindowDetail
    {
        get => windowDetail;
        private set => SetProperty(ref windowDetail, value);
    }

    public string MissingFactors
    {
        get => missingFactors;
        private set
        {
            if (SetProperty(ref missingFactors, value))
            {
                OnPropertyChanged(nameof(HasMissingFactors));
            }
        }
    }

    public bool HasMissingFactors => MissingFactors.Length > 0;
    public bool HasOutlook => OutlookItems.Count > 0;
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

    /// <summary>
    /// Called on a timer while the app is open: keeps the age of the data on screen current and
    /// reloads when the data is due for a refresh.
    /// </summary>
    public async Task TickAsync()
    {
        UpdateAgeText();
        HideReadingIfTooOld();

        if (IsBusy || lastAttempt is not { } attempted)
        {
            return;
        }

        var due = lastLoadWasFresh ? RefreshInterval : RetryInterval;
        if (timeProvider.GetUtcNow() - attempted >= due)
        {
            await LoadAsync();
        }
    }

    public async Task LoadAsync()
    {
        if (IsBusy)
        {
            // A load is already running with what may now be stale settings; run once more after it.
            reloadRequested = true;
            return;
        }

        do
        {
            reloadRequested = false;
            await LoadOnceAsync();
        }
        while (reloadRequested);
    }

    private async Task LoadOnceAsync()
    {
        try
        {
            IsBusy = true;
            StateTitle = "Loading weather";
            StateMessage = "Finding the location and loading National Weather Service data.";

            DashboardLoadResult result;
            try
            {
                result = await dashboardService.LoadAsync(CancellationToken.None);
            }
            catch (Exception exception)
            {
                result = new DashboardLoadResult(DashboardStatus.Error, null, $"Weather data could not be loaded. {exception.Message}");
            }

            lastAttempt = timeProvider.GetUtcNow();
            lastLoadWasFresh = result is { Status: DashboardStatus.Ready, Snapshot.IsSavedData: false };

            if (result.Status != DashboardStatus.Ready || result.Snapshot is null)
            {
                HasSnapshot = false;
                dataTime = null;
                SavedDataNotice = string.Empty;
                StateTitle = result.Status switch
                {
                    DashboardStatus.OutOfArea => "Outside the Area Served",
                    DashboardStatus.LocationUnavailable => "Location Needed",
                    _ => "Weather Unavailable"
                };
                StateMessage = result.Message;
                LocationLabel = NoLocationLabel;
                LastUpdated = $"Attempted {timeProvider.GetLocalNow():g}";
                FactorItems.Clear();
                OutlookItems.Clear();
                AlertItems.Clear();
                QuickFacts.Clear();
                HourlyItems.Clear();
                DailyItems.Clear();
                RaiseCollectionFlags();
                return;
            }

            ApplySnapshot(result.Snapshot);
            StateTitle = result.Snapshot.IsSavedData ? "Spray Dashboard (saved data)" : "Spray Dashboard";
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
        var place = $"{snapshot.Location.ForecastZoneName} ({snapshot.Location.Coordinate.DisplayLabel})";
        LocationLabel = snapshot.Field is null ? $"Device location: {place}" : $"{snapshot.Field.Name}: {place}";
        dataTime = snapshot.GeneratedAt;
        SavedDataNotice = snapshot.IsSavedData ? "saved" : string.Empty;
        UpdateAgeText();
        var units = new UnitFormatter(settingsStore.Current.Units);
        CurrentTemperature = units.Temperature(snapshot.CurrentConditions.TemperatureFahrenheit);
        CurrentSummary = snapshot.CurrentConditions.Summary;
        CurrentSource = snapshot.CurrentConditions.Source;
        CurrentGraphicSymbol = snapshot.CurrentGraphic.Symbol;
        CurrentGraphicLabel = snapshot.CurrentGraphic.Label;
        CurrentGraphicBackground = snapshot.CurrentGraphic.BackgroundHex;
        CurrentGraphicAccent = snapshot.CurrentGraphic.AccentHex;
        CurrentGraphicFill = snapshot.CurrentGraphic.FillPercent;

        ApplyVerdict(snapshot);
        AlertItems.ReplaceWith(snapshot.NwsAlerts.Select(MapNwsAlert));
        QuickFacts.ReplaceWith(CreateQuickFacts(snapshot.CurrentConditions, units));
        HourlyItems.ReplaceWith(snapshot.HourlyForecast.Take(HourlyItemsShown).Select(point => MapHourlyItem(point, units)));
        DailyItems.ReplaceWith(snapshot.DailyForecast.Select(period => MapDailyItem(period, units)));
        RaiseCollectionFlags();
    }

    /// <summary>
    /// Takes a freshly loaded reading off the screen once it is too old to stand as "now", or when the
    /// clock has gone backwards so its age is unknown. The reload that follows puts current data back.
    /// </summary>
    private void HideReadingIfTooOld()
    {
        if (!HasSnapshot || IsShowingSavedData || dataTime is not { } loadedAt)
        {
            return;
        }

        var now = timeProvider.GetLocalNow();
        var age = now - loadedAt;
        if (age >= TimeSpan.Zero && age <= HideFreshReadingAfter)
        {
            return;
        }

        var when = loadedAt.ToOffset(now.Offset);
        HasSnapshot = false;
        dataTime = null;
        StateTitle = "Reading out of date";
        StateMessage = $"The last reading was loaded at {when:h:mm tt} and is too old to show as current. Loading current data.";
        LastUpdated = $"Last loaded {when:g}";

        // Due for a reload at once, whatever the last attempt was.
        lastLoadWasFresh = false;
        lastAttempt = DateTimeOffset.MinValue;
    }

    /// <summary>Rewrites the texts that state how old the data is. They go out of date as the app sits open.</summary>
    private void UpdateAgeText()
    {
        if (dataTime is not { } loadedAt)
        {
            return;
        }

        var now = timeProvider.GetLocalNow();
        var when = loadedAt.ToOffset(now.Offset);
        var time = when.Date == now.Date ? $"{when:h:mm tt}" : $"{when:ddd h:mm tt}";
        var age = now - loadedAt;
        var ago = age < TimeSpan.FromMinutes(1) ? "just now" : $"{SprayWindowDescriber.FormatDuration(age)} ago";

        LastUpdated = $"Updated {time} ({ago})";
        if (IsShowingSavedData)
        {
            SavedDataNotice = $"Saved data from {time} ({ago}). Fresh data could not be loaded, so this may not match conditions now. The app keeps trying.";
        }
    }

    private void ApplyVerdict(WeatherDashboardSnapshot snapshot)
    {
        var verdict = snapshot.SprayVerdict;
        VerdictStatus = verdict.StatusDisplay.ToUpperInvariant();
        VerdictMessage = verdict.Status switch
        {
            SprayStatus.Go => "Every spray factor is inside its range.",
            SprayStatus.Caution => $"Marginal: {JoinTitles(verdict.Concerns)}.",
            _ => $"Do not spray: {JoinTitles(verdict.Concerns.Where(concern => concern.Status == SprayStatus.NoGo))}."
        };
        VerdictAccent = ToAccentHex(verdict.Status);
        VerdictBackground = ToBackgroundHex(verdict.Status);

        var window = SprayWindowDescriber.Describe(snapshot.SprayOutlook, verdict.EvaluatedAt, settingsStore.Current.Thresholds.OutlookHours);
        WindowHeadline = window.Headline;
        WindowDetail = window.Detail;

        MissingFactors = verdict.MissingFactors.Count == 0
            ? string.Empty
            : $"Not reported, so not checked: {string.Join(", ", verdict.MissingFactors)}.";

        FactorItems.ReplaceWith(verdict.Factors.Select(MapFactor));
        OutlookItems.ReplaceWith(MapOutlook(snapshot.SprayOutlook));
    }

    private static string JoinTitles(IEnumerable<SprayFactorResult> factors) =>
        string.Join(", ", factors.Select(factor => factor.Title.ToLowerInvariant()));

    private static SprayFactorItem MapFactor(SprayFactorResult factor) =>
        new(
            factor.IsEstimate ? $"{factor.Title} (estimate)" : factor.Title,
            ToStatusText(factor.Status),
            factor.Reason,
            ToAccentHex(factor.Status),
            ToBackgroundHex(factor.Status));

    private static IEnumerable<SprayHourItem> MapOutlook(SprayOutlook outlook)
    {
        DateTime? previousDay = null;
        foreach (var hour in outlook.Hours)
        {
            // Label the day on the first hour and whenever the date changes.
            var day = hour.StartTime.Date;
            var dayLabel = day == previousDay ? string.Empty : hour.StartTime.ToString("ddd");
            previousDay = day;

            yield return new SprayHourItem(
                dayLabel,
                hour.StartTime.ToString("h tt").ToLowerInvariant(),
                ToShortStatusText(hour.Status),
                ToAccentHex(hour.Status));
        }
    }

    private void RaiseCollectionFlags()
    {
        OnPropertyChanged(nameof(HasOutlook));
        OnPropertyChanged(nameof(HasAlerts));
        OnPropertyChanged(nameof(HasHourly));
        OnPropertyChanged(nameof(HasDaily));
    }

    private static IEnumerable<QuickFactItem> CreateQuickFacts(CurrentConditions currentConditions, UnitFormatter units)
    {
        var gusts = currentConditions.WindGustMph is { } gust ? units.Speed(gust) : "N/A";
        yield return new QuickFactItem("Temperature", units.Temperature(currentConditions.TemperatureFahrenheit), currentConditions.Summary);
        yield return new QuickFactItem("Wind", units.Wind(currentConditions.WindSpeedMph, currentConditions.WindDirection), $"Gusts {gusts}");
        yield return new QuickFactItem("Humidity", currentConditions.HumidityDisplay, "Relative humidity");
        yield return new QuickFactItem("Rain Risk", currentConditions.PrecipitationProbabilityPercent is null ? "N/A" : $"{currentConditions.PrecipitationProbabilityPercent}%", "Near-term precipitation chance");
        yield return new QuickFactItem(
            currentConditions.IsForecast ? "Forecast hour" : "Observed",
            currentConditions.Timestamp.LocalDateTime.ToString("g"),
            currentConditions.Source);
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

    private static ForecastDisplayItem MapHourlyItem(HourlyForecastPoint point, UnitFormatter units)
    {
        return new ForecastDisplayItem(
            point.HourDisplay,
            $"{units.Temperature(point.TemperatureFahrenheit)} | {units.Wind(point.WindSpeedMph, point.WindDirection)}",
            point.PrecipitationProbabilityPercent is null ? "Rain N/A" : $"Rain {point.PrecipitationProbabilityPercent}%",
            point.ShortForecast,
            point.Graphic.Symbol,
            point.Graphic.BackgroundHex,
            point.Graphic.AccentHex,
            point.Graphic.FillPercent);
    }

    private static ForecastDisplayItem MapDailyItem(ForecastPeriod period, UnitFormatter units)
    {
        // The wind text and detailed forecast are NWS wording and stay in its units.
        return new ForecastDisplayItem(
            period.Name,
            $"{units.Temperature(period.TemperatureFahrenheit)} | {period.WindText}",
            period.PrecipitationProbabilityPercent is null ? "Rain N/A" : $"Rain {period.PrecipitationProbabilityPercent}%",
            period.DetailedForecast,
            period.Graphic.Symbol,
            period.Graphic.BackgroundHex,
            period.Graphic.AccentHex,
            period.Graphic.FillPercent);
    }

    private const string GoAccent = "#2F7A3B";
    private const string GoBackground = "#E6F2E3";
    private const string CautionAccent = "#8F5600";
    private const string CautionBackground = "#FBF0D6";
    private const string NoGoAccent = "#A63B2D";
    private const string NoGoBackground = "#F9E3DE";

    private static string ToAccentHex(SprayStatus status) =>
        status switch
        {
            SprayStatus.Go => GoAccent,
            SprayStatus.Caution => CautionAccent,
            _ => NoGoAccent
        };

    private static string ToBackgroundHex(SprayStatus status) =>
        status switch
        {
            SprayStatus.Go => GoBackground,
            SprayStatus.Caution => CautionBackground,
            _ => NoGoBackground
        };

    private static string ToStatusText(SprayStatus status) =>
        status switch
        {
            SprayStatus.Go => "Go",
            SprayStatus.Caution => "Caution",
            _ => "No-go"
        };

    // The outlook strip pairs each colour with a word so status never depends on colour alone.
    private static string ToShortStatusText(SprayStatus status) =>
        status switch
        {
            SprayStatus.Go => "Go",
            SprayStatus.Caution => "Caut",
            _ => "No"
        };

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

public sealed record SprayFactorItem(string Title, string Status, string Reason, string AccentHex, string BackgroundHex);

public sealed record SprayHourItem(string Day, string Hour, string Status, string AccentHex);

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
