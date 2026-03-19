namespace PesticideWeatherApp.Domain;

public sealed record GeoCoordinate(double Latitude, double Longitude)
{
    public string DisplayLabel => $"{Latitude:F4}, {Longitude:F4}";
}
