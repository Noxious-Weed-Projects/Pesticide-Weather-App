using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Application;

public readonly record struct SunTimes(DateTimeOffset Sunrise, DateTimeOffset Sunset);

/// <summary>Sunrise and sunset from the standard sunrise equation, accurate to a few minutes.</summary>
public static class SolarCalculator
{
    private const double J2000 = 2451545.0;
    private const double UnixEpochJulian = 2440587.5;

    /// <summary>
    /// Sun times (UTC) for the local solar day that contains <paramref name="instant"/>.
    /// Returns null where the sun does not rise or set that day.
    /// </summary>
    public static SunTimes? GetSunTimes(DateTimeOffset instant, GeoCoordinate coordinate)
    {
        // The calendar date at the location, using solar time (15 degrees of longitude per hour).
        var localSolar = instant.UtcDateTime.AddHours(coordinate.Longitude / 15.0);
        var dayNumber = (localSolar.Date - new DateTime(2000, 1, 1)).Days;

        var meanSolarNoon = dayNumber - coordinate.Longitude / 360.0;
        var meanAnomaly = Normalize(357.5291 + 0.98560028 * meanSolarNoon);
        var m = ToRadians(meanAnomaly);
        var center = 1.9148 * Math.Sin(m) + 0.02 * Math.Sin(2 * m) + 0.0003 * Math.Sin(3 * m);
        var eclipticLongitude = ToRadians(Normalize(meanAnomaly + center + 180 + 102.9372));

        var transit = J2000 + meanSolarNoon + 0.0053 * Math.Sin(m) - 0.0069 * Math.Sin(2 * eclipticLongitude);
        var sinDeclination = Math.Sin(eclipticLongitude) * Math.Sin(ToRadians(23.4397));
        var cosDeclination = Math.Cos(Math.Asin(sinDeclination));
        var latitude = ToRadians(coordinate.Latitude);

        // -0.833 degrees accounts for atmospheric refraction and the sun's radius.
        var cosHourAngle = (Math.Sin(ToRadians(-0.833)) - Math.Sin(latitude) * sinDeclination)
                           / (Math.Cos(latitude) * cosDeclination);
        if (cosHourAngle is < -1 or > 1)
        {
            return null;
        }

        var hourAngleDays = Math.Acos(cosHourAngle) / (2 * Math.PI);
        return new SunTimes(FromJulian(transit - hourAngleDays), FromJulian(transit + hourAngleDays));
    }

    private static DateTimeOffset FromJulian(double julianDate) =>
        DateTimeOffset.UnixEpoch.AddSeconds((julianDate - UnixEpochJulian) * 86400);

    private static double Normalize(double degrees) => (degrees % 360 + 360) % 360;

    private static double ToRadians(double degrees) => degrees * Math.PI / 180;
}
