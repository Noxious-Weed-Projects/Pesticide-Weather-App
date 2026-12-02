namespace PesticideWeatherApp.Domain;

public sealed record GeoCoordinate(double Latitude, double Longitude)
{
    private const double EarthRadiusMiles = 3958.8;

    [System.Text.Json.Serialization.JsonIgnore]
    public string DisplayLabel => $"{Latitude:F4}, {Longitude:F4}";

    /// <summary>Great-circle distance to another point, in miles.</summary>
    public double DistanceMilesTo(GeoCoordinate other)
    {
        var latitude1 = ToRadians(Latitude);
        var latitude2 = ToRadians(other.Latitude);
        var deltaLatitude = latitude2 - latitude1;
        var deltaLongitude = ToRadians(other.Longitude - Longitude);

        var a = Math.Pow(Math.Sin(deltaLatitude / 2), 2) +
                Math.Cos(latitude1) * Math.Cos(latitude2) * Math.Pow(Math.Sin(deltaLongitude / 2), 2);
        return 2 * EarthRadiusMiles * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }

    private static double ToRadians(double degrees) => degrees * Math.PI / 180;
}
