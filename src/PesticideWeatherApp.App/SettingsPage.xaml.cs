namespace PesticideWeatherApp.App;

public partial class SettingsPage : ContentPage
{
    private readonly SettingsViewModel viewModel;

    public SettingsPage(SettingsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = this.viewModel = viewModel;
        viewModel.Saved += async (_, _) => await Navigation.PopAsync();
        VersionLabel.Text = $"Pesticide Weather App version {AppVersion.Display}. Weather data from the National Weather Service.";
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        viewModel.Load();
    }
}
