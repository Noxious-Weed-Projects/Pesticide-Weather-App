using Microsoft.Maui.Devices.Sensors;
using PesticideWeatherApp.Application;
using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.App;

public sealed class MauiLocationService(TimeProvider timeProvider) : ILocationService
{
    private const string AccessOffMessage =
        "Location access is turned off for Pesticide Weather App. Turn it on in Windows Settings under Privacy & security, Location.";

    private const string NotAskedYetMessage =
        "Windows has not yet asked whether Pesticide Weather App may use this device's location. Bring this window to the front and choose Refresh, then answer Yes when Windows asks.";

    /// <summary>How long Windows is given to find the device.</summary>
    private static readonly TimeSpan FixTimeout = TimeSpan.FromSeconds(15);

    /// <summary>How long an earlier fix may stand in when a new one does not arrive in time.</summary>
    private static readonly TimeSpan EarlierFixGoodFor = TimeSpan.FromHours(1);

    private GeoCoordinate? earlierFix;
    private DateTimeOffset earlierFixAt;

    public async Task<LocationAcquisitionResult> GetCurrentLocationAsync(CancellationToken cancellationToken)
    {
        try
        {
            // Ask Windows for permission before anything else. MAUI's "last known location" is never
            // used: on Windows it may answer without the user's consent, with an approximate position,
            // so a user who turned location off would still be located, and wrongly.
            var permission = await MainThread.InvokeOnMainThreadAsync(Permissions.RequestAsync<Permissions.LocationWhenInUse>);
            if (permission != PermissionStatus.Granted)
            {
                earlierFix = null;

                // Unknown means nobody has answered yet, for example because Windows could not show its
                // question while the window was in the background. That is not the same as turned off.
                return new LocationAcquisitionResult(
                    LocationAvailability.PermissionDenied,
                    null,
                    permission == PermissionStatus.Unknown ? NotAskedYetMessage : AccessOffMessage);
            }

            Location? location;
            try
            {
                location = await Geolocation.Default.GetLocationAsync(
                    new GeolocationRequest(GeolocationAccuracy.Medium, FixTimeout),
                    cancellationToken);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // MAUI on Windows reports the request running out of time as a cancellation.
                location = null;
            }

            var now = timeProvider.GetUtcNow();
            if (location is not null)
            {
                earlierFix = new GeoCoordinate(location.Latitude, location.Longitude);
                earlierFixAt = now;
                return new LocationAcquisitionResult(LocationAvailability.Success, earlierFix, "Current GPS fix loaded.");
            }

            // Permission is still granted, so a fix this app obtained a short while ago is a fair stand-in.
            if (earlierFix is not null && now - earlierFixAt <= EarlierFixGoodFor)
            {
                return new LocationAcquisitionResult(LocationAvailability.Success, earlierFix, "Earlier GPS fix used.");
            }

            return new LocationAcquisitionResult(
                LocationAvailability.Unavailable,
                null,
                "The device location could not be determined. Check that Windows location is turned on and try again.");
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
            earlierFix = null;
            return new LocationAcquisitionResult(
                LocationAvailability.Disabled,
                null,
                "Location services are turned off. Turn them on in Windows Settings under Privacy & security, Location.");
        }
        catch (PermissionException)
        {
            earlierFix = null;
            return new LocationAcquisitionResult(LocationAvailability.PermissionDenied, null, AccessOffMessage);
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
