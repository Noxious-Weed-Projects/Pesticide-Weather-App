using PesticideWeatherApp.Application;

namespace PesticideWeatherApp.App;

public partial class MainPage : ContentPage
{
    private readonly MainPageViewModel viewModel;
    private readonly SettingsPage settingsPage;
    private readonly LocationsPage locationsPage;
    private readonly IDispatcherTimer ageTimer;
    private bool isInitialized;

    public MainPage(
        MainPageViewModel viewModel,
        SettingsPage settingsPage,
        LocationsPage locationsPage,
        ISpraySettingsStore settingsStore,
        ISavedFieldStore savedFieldStore)
    {
        InitializeComponent();
        BindingContext = this.viewModel = viewModel;
        this.settingsPage = settingsPage;
        this.locationsPage = locationsPage;

        // New thresholds, units or location change everything on the page, so load again.
        settingsStore.Changed += (_, _) => Reload();
        savedFieldStore.ActiveLocationChanged += (_, _) => Reload();

        // Keeps "updated ... ago" honest and reloads when the data is due, for as long as the app is open.
        ageTimer = Dispatcher.CreateTimer();
        ageTimer.Interval = TimeSpan.FromSeconds(10);
        ageTimer.Tick += async (_, _) => await viewModel.TickAsync();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (isInitialized)
        {
            return;
        }

        isInitialized = true;
        ageTimer.Start();

        // Coming back to the app (or waking the computer) should not wait for the next timer tick.
        if (Window is { } window)
        {
            window.Activated += async (_, _) => await viewModel.TickAsync();
            window.Resumed += async (_, _) => await viewModel.TickAsync();
        }

        await viewModel.InitializeAsync();
    }

    private void Reload() => MainThread.BeginInvokeOnMainThread(async () => await viewModel.LoadAsync());

    private async void OnSettingsClicked(object? sender, EventArgs e)
    {
        await Navigation.PushAsync(settingsPage);
    }

    private async void OnLocationsClicked(object? sender, EventArgs e)
    {
        await Navigation.PushAsync(locationsPage);
    }
}
