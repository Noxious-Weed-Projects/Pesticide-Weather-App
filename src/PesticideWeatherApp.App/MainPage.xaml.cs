using PesticideWeatherApp.Application;

namespace PesticideWeatherApp.App;

public partial class MainPage : ContentPage
{
    private readonly MainPageViewModel viewModel;
    private readonly SettingsPage settingsPage;
    private bool isInitialized;

    public MainPage(MainPageViewModel viewModel, SettingsPage settingsPage, ISpraySettingsStore settingsStore)
    {
        InitializeComponent();
        BindingContext = this.viewModel = viewModel;
        this.settingsPage = settingsPage;

        // New thresholds or units change the verdict and every displayed value, so load again.
        settingsStore.Changed += (_, _) => MainThread.BeginInvokeOnMainThread(async () => await viewModel.LoadAsync());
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

    private async void OnSettingsClicked(object? sender, EventArgs e)
    {
        await Navigation.PushAsync(settingsPage);
    }
}
