namespace PesticideWeatherApp.Domain;

/// <summary>A named place the user saved so its spray conditions can be checked without being there.</summary>
/// <param name="PlaceName">The nearest place the National Weather Service reports for the point, for example "La Crosse, KS".</param>
public sealed record SavedField(
    string Id,
    string Name,
    GeoCoordinate Coordinate,
    string PlaceName);
