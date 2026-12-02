using PesticideWeatherApp.Application;

namespace PesticideWeatherApp.App;

public partial class MainPage : ContentPage
{
    private readonly MainPageViewModel viewModel;
    private readonly SettingsPage settingsPage;
    private readonly LocationsPage locationsPage;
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
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (isInitialized)
        {
            return;
        }

        isInitialized = true;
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
