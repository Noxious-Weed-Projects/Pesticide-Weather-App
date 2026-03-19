using Microsoft.Maui.Devices.Sensors;
using PesticideWeatherApp.Application;
using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.App;

public sealed class MauiLocationService : ILocationService
{
    public async Task<LocationAcquisitionResult> GetCurrentLocationAsync(CancellationToken cancellationToken)
    {
        try
        {
            var lastKnown = await Geolocation.Default.GetLastKnownLocationAsync();
            var location = lastKnown;

            if (location is null)
            {
                location = await Geolocation.Default.GetLocationAsync(
                    new GeolocationRequest(GeolocationAccuracy.Medium, TimeSpan.FromSeconds(10)),
                    cancellationToken);
            }

            if (location is null)
            {
                return new LocationAcquisitionResult(
                    LocationAvailability.Unavailable,
                    null,
                    "The device location could not be determined. Turn on Windows location access and try again in Rush County, Kansas.");
            }

            return new LocationAcquisitionResult(
                LocationAvailability.Success,
                new GeoCoordinate(location.Latitude, location.Longitude),
                "Current GPS fix loaded.");
        }
        catch (FeatureNotSupportedException)
        {
            return new LocationAcquisitionResult(
                LocationAvailability.Unavailable,
                null,
                "This Windows device does not expose location data to Pesticide Weather App.");
        }
        catch (FeatureNotEnabledException)
        {
            return new LocationAcquisitionResult(
                LocationAvailability.Disabled,
                null,
                "Location services are turned off. Enable Windows location for Pesticide Weather App.");
        }
        catch (PermissionException)
        {
            return new LocationAcquisitionResult(
                LocationAvailability.PermissionDenied,
                null,
                "Location permission was denied. Enable location access for the app.");
        }
        catch (Exception exception)
        {
            return new LocationAcquisitionResult(
                LocationAvailability.Error,
                null,
                $"Location access failed. {exception.Message}");
        }
    }
}
