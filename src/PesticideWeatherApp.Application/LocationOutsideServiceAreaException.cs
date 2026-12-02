using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Application;

/// <summary>
/// The point is outside the area served. This version serves the United States, which in practice
/// means anywhere the National Weather Service provides a point forecast.
/// </summary>
public sealed class LocationOutsideServiceAreaException(GeoCoordinate coordinate)
    : Exception($"The National Weather Service has no forecast for {coordinate.DisplayLabel}.")
{
    public const string UserMessage =
        "This location is outside the area served. This version covers the United States only, where the National Weather Service provides forecasts.";

    public GeoCoordinate Coordinate { get; } = coordinate;
}
