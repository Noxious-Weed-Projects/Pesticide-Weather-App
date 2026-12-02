using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PesticideWeatherApp.Application;
using PesticideWeatherApp.Infrastructure;

namespace PesticideWeatherApp.App;

public static class ServiceRegistration
{
    public static IServiceCollection AddWeatherAppServices(this IServiceCollection services)
    {
        services.AddSingleton(new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true
        });
        services.AddSingleton(new HttpClient
        {
            BaseAddress = new Uri("https://api.weather.gov/"),

            // Long enough for a slow rural connection, short enough that saved data appears while it still helps.
            Timeout = TimeSpan.FromSeconds(20)
        });

        services.AddSingleton<ILocationService, MauiLocationService>();
        services.AddSingleton<IWeatherGraphicsBuilder, WeatherGraphicsBuilder>();
        services.AddSingleton<ISpraySettingsStore>(_ => new SpraySettingsStore(new PreferencesSettingsStorage("spray-settings")));
        services.AddSingleton<ISavedFieldStore>(_ => new SavedFieldStore(new FileSettingsStorage("saved-fields.json")));
        services.AddSingleton<IWeatherReportCache>(_ => new WeatherReportCache(new FileSettingsStorage("last-weather.json")));
        services.AddSingleton<IPlaceSearch>(_ => new PlaceSearch(() => FileSystem.OpenAppPackageFileAsync("us-places.txt")));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ISprayRuleEngine, SprayRuleEngine>();
        services.AddSingleton<ISprayOutlookBuilder, SprayOutlookBuilder>();
        services.AddSingleton<INwsWeatherService, NwsWeatherService>();
        services.AddSingleton<IWeatherDashboardService, WeatherDashboardService>();
        services.AddSingleton<MainPageViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<SettingsPage>();
        services.AddSingleton<LocationsViewModel>();
        services.AddSingleton<LocationsPage>();
        services.AddSingleton<MainPage>();

        return services;
    }
}
