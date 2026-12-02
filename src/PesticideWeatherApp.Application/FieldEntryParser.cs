using System.Globalization;
using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Application;

public sealed record FieldEntryResult(string? Name, GeoCoordinate? Coordinate, IReadOnlyList<string> Errors)
{
    public bool IsValid => Errors.Count == 0 && Name is not null && Coordinate is not null;
}

/// <summary>Reads what the user typed for a new field: a name and a latitude and longitude in decimal degrees.</summary>
public static class FieldEntryParser
{
    public const int MaximumNameLength = 40;

    public static FieldEntryResult Parse(
        string? name,
        string? latitude,
        string? longitude,
        CultureInfo culture,
        IReadOnlyList<SavedField> existing)
    {
        var errors = new List<string>();

        var trimmedName = (name ?? string.Empty).Trim();
        if (trimmedName.Length == 0)
        {
            errors.Add("Enter a name for the field.");
        }
        else if (trimmedName.Length > MaximumNameLength)
        {
            errors.Add($"Keep the name to {MaximumNameLength} characters or fewer.");
        }
        else if (existing.Any(field => string.Equals(field.Name, trimmedName, StringComparison.CurrentCultureIgnoreCase)))
        {
            errors.Add($"A field named \"{trimmedName}\" is already saved.");
        }

        var parsedLatitude = ParseDegrees(latitude, culture, positive: 'N', negative: 'S');
        if (parsedLatitude is null or < -90 or > 90)
        {
            errors.Add("Enter the latitude in decimal degrees between -90 and 90, for example 38.4704.");
        }

        var parsedLongitude = ParseDegrees(longitude, culture, positive: 'E', negative: 'W');
        if (parsedLongitude is null or < -180 or > 180)
        {
            errors.Add("Enter the longitude in decimal degrees between -180 and 180, for example -99.3093. Longitudes in the United States are negative, or end in W.");
        }

        return errors.Count > 0
            ? new FieldEntryResult(null, null, errors)
            : new FieldEntryResult(trimmedName, new GeoCoordinate(parsedLatitude!.Value, parsedLongitude!.Value), []);
    }

    public static bool IsValidCoordinate(double latitude, double longitude) =>
        double.IsFinite(latitude) && double.IsFinite(longitude) &&
        latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180;

    /// <summary>Reads "38.47", "-99.31", "99.31 W" or "38.47°N". Returns null when the text is not a number.</summary>
    private static double? ParseDegrees(string? text, CultureInfo culture, char positive, char negative)
    {
        var value = (text ?? string.Empty).Trim().Replace("°", string.Empty).Trim();
        if (value.Length == 0)
        {
            return null;
        }

        var sign = 1;
        var last = char.ToUpperInvariant(value[^1]);
        if (last == positive || last == negative)
        {
            sign = last == negative ? -1 : 1;
            value = value[..^1].Trim();
        }

        if (!double.TryParse(value, NumberStyles.Float, culture, out var degrees) || !double.IsFinite(degrees))
        {
            return null;
        }

        // "99.31 W" and "-99.31 W" both mean west.
        return sign == -1 ? -Math.Abs(degrees) : degrees;
    }
}
