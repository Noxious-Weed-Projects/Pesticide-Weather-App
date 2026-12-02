namespace PesticideWeatherApp.App;

public partial class LocationsPage : ContentPage
{
    private readonly LocationsViewModel viewModel;

    public LocationsPage(LocationsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = this.viewModel = viewModel;
        viewModel.ConfirmRemoveAsync = name =>
            DisplayAlertAsync("Remove field", $"Remove \"{name}\" from your saved fields?", "Remove", "Cancel");
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        viewModel.Refresh();
    }
}
