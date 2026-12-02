namespace PesticideWeatherApp.App;

public partial class SettingsPage : ContentPage
{
    private readonly SettingsViewModel viewModel;

    public SettingsPage(SettingsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = this.viewModel = viewModel;
        viewModel.Saved += async (_, _) => await Navigation.PopAsync();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        viewModel.Load();
    }
}
