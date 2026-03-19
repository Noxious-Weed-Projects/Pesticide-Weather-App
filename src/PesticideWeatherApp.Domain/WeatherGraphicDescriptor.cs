namespace PesticideWeatherApp.Domain;

public sealed record WeatherGraphicDescriptor(
    string Label,
    string Symbol,
    string BackgroundHex,
    string AccentHex,
    double FillPercent,
    string Detail);
