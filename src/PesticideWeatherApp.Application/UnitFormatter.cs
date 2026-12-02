using System.Globalization;

namespace PesticideWeatherApp.Application;

public enum UnitSystem
{
    /// <summary>Fahrenheit and miles per hour.</summary>
    Imperial = 0,

    /// <summary>Celsius and kilometres per hour.</summary>
    Metric = 1
}

/// <summary>
/// Formats values for display. The app works in Fahrenheit and miles per hour internally;
/// this converts only at the point of showing a value.
/// </summary>
public sealed class UnitFormatter(UnitSystem units)
{
    private const double KilometresPerMile = 1.609344;

    public UnitSystem Units => units;
    public string SpeedUnit => units == UnitSystem.Metric ? "km/h" : "mph";
    public string TemperatureUnit => units == UnitSystem.Metric ? "C" : "F";

    public double ConvertSpeed(double mph) => units == UnitSystem.Metric ? mph * KilometresPerMile : mph;
    public double ConvertTemperature(double fahrenheit) => units == UnitSystem.Metric ? (fahrenheit - 32) * 5 / 9 : fahrenheit;
    public double ConvertTemperatureDifference(double fahrenheitDegrees) => units == UnitSystem.Metric ? fahrenheitDegrees * 5 / 9 : fahrenheitDegrees;

    public double SpeedToMph(double value) => units == UnitSystem.Metric ? value / KilometresPerMile : value;
    public double TemperatureToFahrenheit(double value) => units == UnitSystem.Metric ? value * 9 / 5 + 32 : value;
    public double TemperatureDifferenceToFahrenheit(double value) => units == UnitSystem.Metric ? value * 9 / 5 : value;

    public string Speed(double mph) => $"{Whole(ConvertSpeed(mph))} {SpeedUnit}";
    public string SpeedRange(double lowMph, double highMph) => $"{Whole(ConvertSpeed(lowMph))}-{Whole(ConvertSpeed(highMph))} {SpeedUnit}";

    public string Temperature(double fahrenheit) => $"{Whole(ConvertTemperature(fahrenheit))} {TemperatureUnit}";
    public string TemperatureRange(double lowFahrenheit, double highFahrenheit) =>
        $"{Whole(ConvertTemperature(lowFahrenheit))}-{Whole(ConvertTemperature(highFahrenheit))} {TemperatureUnit}";

    public string TemperatureDifference(double fahrenheitDegrees) => $"{Tenths(ConvertTemperatureDifference(fahrenheitDegrees))} {TemperatureUnit}";
    public string TemperatureDifferenceRange(double lowFahrenheitDegrees, double highFahrenheitDegrees) =>
        $"{Tenths(ConvertTemperatureDifference(lowFahrenheitDegrees))}-{Tenths(ConvertTemperatureDifference(highFahrenheitDegrees))} {TemperatureUnit}";

    /// <summary>"Calm" or a speed with its compass direction, for example "8 mph SW".</summary>
    public string Wind(double mph, string direction) => mph <= 0.1 ? "Calm" : $"{Speed(mph)} {direction}";

    // Adding zero turns a rounded negative zero into zero, so -0.3 shows as "0", not "-0".
    private static string Whole(double value) => (Math.Round(value) + 0.0).ToString("0", CultureInfo.InvariantCulture);
    private static string Tenths(double value) => (Math.Round(value, 1) + 0.0).ToString("0.0", CultureInfo.InvariantCulture);
}
