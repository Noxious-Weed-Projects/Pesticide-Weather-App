namespace PesticideWeatherApp.Application;

public sealed record WeatherAlertRuleOptions
{
    public double HighTemperatureFahrenheit { get; init; } = 90;
    public double LowTemperatureFahrenheit { get; init; } = 50;
    public double CalmWindThresholdMph { get; init; } = 3;
    public double HighWindThresholdMph { get; init; } = 15;
    public int ApproachingRainProbabilityPercent { get; init; } = 45;
    public double ApproachingRainQpfInches { get; init; } = 0.01;
    public int ApproachingRainWindowHours { get; init; } = 4;
}
