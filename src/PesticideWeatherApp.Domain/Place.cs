namespace PesticideWeatherApp.Domain;

/// <summary>A named city, town or other place and the point that represents it.</summary>
/// <param name="State">Two-letter postal code of the state or territory.</param>
public sealed record Place(string Name, string State, GeoCoordinate Coordinate)
{
    public string DisplayName => $"{Name}, {State}";
}
