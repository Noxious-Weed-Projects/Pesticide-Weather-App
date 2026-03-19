namespace PesticideWeatherApp.Domain;

public enum LocationAvailability
{
    Success = 0,
    PermissionDenied = 1,
    Disabled = 2,
    Unavailable = 3,
    Error = 4
}
