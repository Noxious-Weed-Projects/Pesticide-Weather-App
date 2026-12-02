using System.Globalization;
using System.Text;
using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Application;

/// <summary>
/// The bundled list of United States places, searchable by name without a network connection.
/// Built from lines of <c>name|state|latitude|longitude</c>; lines starting with # are comments.
/// </summary>
public sealed class PlaceIndex
{
    /// <summary>Shorter text matches too many places to be useful.</summary>
    public const int MinimumQueryLength = 2;

    private static readonly Dictionary<string, string> StateCodesByName = new(StringComparer.Ordinal)
    {
        ["alabama"] = "AL", ["alaska"] = "AK", ["arizona"] = "AZ", ["arkansas"] = "AR", ["california"] = "CA",
        ["colorado"] = "CO", ["connecticut"] = "CT", ["delaware"] = "DE", ["district of columbia"] = "DC",
        ["florida"] = "FL", ["georgia"] = "GA", ["hawaii"] = "HI", ["idaho"] = "ID", ["illinois"] = "IL",
        ["indiana"] = "IN", ["iowa"] = "IA", ["kansas"] = "KS", ["kentucky"] = "KY", ["louisiana"] = "LA",
        ["maine"] = "ME", ["maryland"] = "MD", ["massachusetts"] = "MA", ["michigan"] = "MI", ["minnesota"] = "MN",
        ["mississippi"] = "MS", ["missouri"] = "MO", ["montana"] = "MT", ["nebraska"] = "NE", ["nevada"] = "NV",
        ["new hampshire"] = "NH", ["new jersey"] = "NJ", ["new mexico"] = "NM", ["new york"] = "NY",
        ["north carolina"] = "NC", ["north dakota"] = "ND", ["ohio"] = "OH", ["oklahoma"] = "OK", ["oregon"] = "OR",
        ["pennsylvania"] = "PA", ["puerto rico"] = "PR", ["rhode island"] = "RI", ["south carolina"] = "SC",
        ["south dakota"] = "SD", ["tennessee"] = "TN", ["texas"] = "TX", ["utah"] = "UT", ["vermont"] = "VT",
        ["virginia"] = "VA", ["washington"] = "WA", ["west virginia"] = "WV", ["wisconsin"] = "WI", ["wyoming"] = "WY"
    };

    private static readonly HashSet<string> StateCodes = new(StateCodesByName.Values, StringComparer.Ordinal);

    private readonly Entry[] entries;

    private PlaceIndex(Entry[] entries) => this.entries = entries;

    public int Count => entries.Length;

    /// <summary>Reads the place list. Lines that cannot be read are skipped.</summary>
    public static PlaceIndex Parse(TextReader reader)
    {
        var entries = new List<Entry>();
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            var parts = line.Split('|');
            if (parts.Length != 4 ||
                parts[0].Length == 0 ||
                parts[1].Length != 2 ||
                !double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var latitude) ||
                !double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var longitude) ||
                !FieldEntryParser.IsValidCoordinate(latitude, longitude))
            {
                continue;
            }

            var place = new Place(parts[0], parts[1].ToUpperInvariant(), new GeoCoordinate(latitude, longitude));
            entries.Add(new Entry(place, Normalize(place.Name)));
        }

        return new PlaceIndex([.. entries]);
    }

    /// <summary>
    /// Finds places by name, best match first. The text may end with a state, as a postal code or
    /// a full name, with or without a comma: "Bison, KS", "bison kansas", "bison".
    /// </summary>
    public IReadOnlyList<Place> Search(string? query, int maximum)
    {
        if (string.IsNullOrWhiteSpace(query) || maximum <= 0)
        {
            return [];
        }

        var results = new List<Place>();
        var comma = query.LastIndexOf(',');
        if (comma >= 0)
        {
            var name = Normalize(query[..comma]);
            var state = FindState(string.Join(' ', SplitWords(query[(comma + 1)..])));

            // Text after the comma that is not a state yet ("Bison, K") narrows nothing.
            AddMatches(results, name, state, maximum);
            return results;
        }

        // The words as typed, so that "Rocky Mount" is not read as "Rocky, MT" once Mount is shortened.
        var words = SplitWords(query);
        var normalized = string.Join(' ', Abbreviate(words));

        // A place with exactly this name comes first, even when the name ends in a state:
        // "Port Washington" is the town before it is "Port..." in Washington.
        AddMatches(results, normalized, null, maximum, WholeName);

        // "bison ks" and "bison kansas": then read the ending as a state.
        foreach (var (name, state) in SplitTrailingState(words))
        {
            AddMatches(results, name, state, maximum);
        }

        // Then every other place whose name has the text in it.
        AddMatches(results, normalized, null, maximum);
        return results;
    }

    private const int WholeName = 0;
    private const int AnyMatch = 2;

    private void AddMatches(List<Place> results, string name, string? state, int maximum, int worstRank = AnyMatch)
    {
        if (name.Length < MinimumQueryLength || results.Count >= maximum)
        {
            return;
        }

        var matches = entries
            .Where(entry => state is null || entry.Place.State == state)
            .Select(entry => (Entry: entry, Rank: Rank(entry.NormalizedName, name)))
            .Where(match => match.Rank is not null && match.Rank <= worstRank)
            .OrderBy(match => match.Rank)
            .ThenBy(match => match.Entry.NormalizedName.Length)
            .ThenBy(match => match.Entry.NormalizedName, StringComparer.Ordinal)
            .ThenBy(match => match.Entry.Place.State, StringComparer.Ordinal)
            .Select(match => match.Entry.Place);

        foreach (var place in matches)
        {
            if (results.Count >= maximum)
            {
                return;
            }

            if (!results.Contains(place))
            {
                results.Add(place);
            }
        }
    }

    /// <summary>0 for the whole name, 1 for the start of the name, 2 for the start of a later word; null for no match.</summary>
    private static int? Rank(string normalizedName, string query)
    {
        if (normalizedName.StartsWith(query, StringComparison.Ordinal))
        {
            return normalizedName.Length == query.Length ? 0 : 1;
        }

        return normalizedName.Contains(" " + query, StringComparison.Ordinal) ? 2 : null;
    }

    private static IEnumerable<(string Name, string State)> SplitTrailingState(string[] words)
    {
        // Longest state names first, so "new york" is tried before "york".
        for (var stateWords = Math.Min(3, words.Length - 1); stateWords >= 1; stateWords--)
        {
            var state = FindState(string.Join(' ', words[^stateWords..]));
            if (state is not null)
            {
                yield return (string.Join(' ', Abbreviate(words[..^stateWords])), state);
            }
        }
    }

    private static string? FindState(string normalized)
    {
        if (normalized.Length == 2 && StateCodes.Contains(normalized.ToUpperInvariant()))
        {
            return normalized.ToUpperInvariant();
        }

        return StateCodesByName.GetValueOrDefault(normalized);
    }

    /// <summary>
    /// Lower case, without accents or punctuation, single spaces, and with the common abbreviations
    /// spelled one way, so "St. Louis", "Saint Louis" and "st louis" all compare equal.
    /// </summary>
    internal static string Normalize(string text) => string.Join(' ', Abbreviate(SplitWords(text)));

    /// <summary>The words of the text in lower case, without accents or punctuation.</summary>
    private static string[] SplitWords(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var character in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(character))
            {
                builder.Append(char.ToLowerInvariant(character));
            }
            else if (character is '\'' or '’' or '.')
            {
                // "O'Fallon" and "St." close up rather than split.
            }
            else
            {
                builder.Append(' ');
            }
        }

        return builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }

    private static string[] Abbreviate(string[] words) =>
        [.. words.Select(word => word switch
        {
            "saint" => "st",
            "sainte" => "ste",
            "fort" => "ft",
            "mount" => "mt",
            _ => word
        })];

    private sealed record Entry(Place Place, string NormalizedName);
}
