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
            BaseAddress = new Uri("https://api.weather.gov/")
        });

        services.AddSingleton<ILocationService, MauiLocationService>();
        services.AddSingleton<IGeofenceService, GeofenceService>();
        services.AddSingleton<IWeatherGraphicsBuilder, WeatherGraphicsBuilder>();
        services.AddSingleton<ISettingsStorage, PreferencesSettingsStorage>();
        services.AddSingleton<ISpraySettingsStore, SpraySettingsStore>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ISprayRuleEngine, SprayRuleEngine>();
        services.AddSingleton<ISprayOutlookBuilder, SprayOutlookBuilder>();
        services.AddSingleton<INwsWeatherService, NwsWeatherService>();
        services.AddSingleton<IWeatherDashboardService, WeatherDashboardService>();
        services.AddSingleton<MainPageViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<SettingsPage>();
        services.AddSingleton<MainPage>();

        return services;
    }
}
