namespace PesticideWeatherApp.Application;

/// <summary>Delta T: dry-bulb temperature minus wet-bulb temperature.</summary>
public static class DeltaT
{
    /// <summary>
    /// Wet-bulb temperature from the Stull (2011) empirical formula, which holds for
    /// relative humidity of 5-99% and temperatures of -20 to 50 C at sea-level pressure.
    /// </summary>
    public static double WetBulbCelsius(double temperatureCelsius, double relativeHumidityPercent)
    {
        var t = temperatureCelsius;
        var rh = Math.Clamp(relativeHumidityPercent, 5, 99);

        return t * Math.Atan(0.151977 * Math.Sqrt(rh + 8.313659))
               + Math.Atan(t + rh)
               - Math.Atan(rh - 1.676331)
               + 0.00391838 * Math.Pow(rh, 1.5) * Math.Atan(0.023101 * rh)
               - 4.686035;
    }

    /// <summary>Delta T as a temperature difference in Fahrenheit degrees.</summary>
    public static double CalculateFahrenheit(double temperatureFahrenheit, double relativeHumidityPercent)
    {
        var celsius = (temperatureFahrenheit - 32) * 5 / 9;
        var deltaCelsius = celsius - WetBulbCelsius(celsius, relativeHumidityPercent);
        return Math.Max(0, deltaCelsius) * 9 / 5;
    }
}
