namespace PesticideWeatherApp.Application;

public interface IWeatherDashboardService
{
    Task<DashboardLoadResult> LoadAsync(CancellationToken cancellationToken);
}
