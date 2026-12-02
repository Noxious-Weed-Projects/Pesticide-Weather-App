namespace PesticideWeatherApp.Domain;

public sealed record GeoCoordinate(double Latitude, double Longitude)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public string DisplayLabel => $"{Latitude:F4}, {Longitude:F4}";
}
