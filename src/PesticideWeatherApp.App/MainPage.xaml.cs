namespace PesticideWeatherApp.App;

public partial class MainPage : ContentPage
{
    private readonly MainPageViewModel viewModel;
    private bool isInitialized;

    public MainPage(MainPageViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = this.viewModel = viewModel;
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
}
