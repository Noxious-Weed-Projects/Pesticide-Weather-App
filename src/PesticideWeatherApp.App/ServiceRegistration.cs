using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PesticideWeatherApp.Application;
using PesticideWeatherApp.Infrastructure;

namespace PesticideWeatherApp.App;

public static class ServiceRegistration
{
    public static IServiceCollection AddWeatherAppServices(this IServiceCollection services)
    {
        services.AddSingleton(CreateAlertRuleOptions);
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
        services.AddSingleton<ICustomAlertService, CustomAlertService>();
        services.AddSingleton(new SprayRuleOptions());
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ISprayRuleEngine, SprayRuleEngine>();
        services.AddSingleton<ISprayOutlookBuilder, SprayOutlookBuilder>();
        services.AddSingleton<INwsWeatherService, NwsWeatherService>();
        services.AddSingleton<IWeatherDashboardService, WeatherDashboardService>();
        services.AddSingleton<MainPageViewModel>();
        services.AddSingleton<MainPage>();

        return services;
    }

    private static WeatherAlertRuleOptions CreateAlertRuleOptions(IServiceProvider _)
    {
        const string assetName = "alertsettings.json";
        using var stream = FileSystem.OpenAppPackageFileAsync(assetName).GetAwaiter().GetResult();
        using var reader = new StreamReader(stream);
        var json = reader.ReadToEnd();

        return JsonSerializer.Deserialize<WeatherAlertRuleOptions>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))
               ?? new WeatherAlertRuleOptions();
    }
}
