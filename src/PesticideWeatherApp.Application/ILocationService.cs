namespace PesticideWeatherApp.Application;

public interface ILocationService
{
    Task<LocationAcquisitionResult> GetCurrentLocationAsync(CancellationToken cancellationToken);
}
