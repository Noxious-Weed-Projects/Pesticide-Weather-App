using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Application;

public sealed record LocationAcquisitionResult(
    LocationAvailability Availability,
    GeoCoordinate? Coordinate,
    string Message);
