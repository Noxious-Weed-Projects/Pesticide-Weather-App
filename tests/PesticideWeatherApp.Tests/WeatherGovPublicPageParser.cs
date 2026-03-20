using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace PesticideWeatherApp.Tests;

internal sealed partial class WeatherGovPublicPageParser
{
    public WeatherGovSnapshot Parse(
        string forecastPageHtml,
        string hourlyGraphHtml,
        string forecastPageUrl,
        string hourlyGraphUrl,
        DateTimeOffset fetchedAt)
    {
        var warnings = new List<string>();
        var current = ParseCurrentConditions(forecastPageHtml, fetchedAt, warnings);
        var dailyForecast = ParseDailyForecast(forecastPageHtml, warnings);
        var alerts = ParseAlerts(forecastPageHtml);
        var hourlyForecast = ParseHourlyForecast(hourlyGraphHtml, fetchedAt, warnings);

        return new WeatherGovSnapshot(
            forecastPageUrl,
            hourlyGraphUrl,
            current,
            dailyForecast,
            hourlyForecast,
            alerts,
            warnings);
    }

    private static WeatherGovCurrentConditions? ParseCurrentConditions(
        string html,
        DateTimeOffset fetchedAt,
        ICollection<string> warnings)
    {
        var stationName = ExtractSingleValue(html, """<h2 class="panel-title">(?<value>.*?)</h2>""");
        var summary = ExtractSingleValue(html, """<p class="myforecast-current">(?<value>.*?)</p>""");
        var temperature = ParseNullableInt(ExtractSingleValue(html, """<p class="myforecast-current-lrg">(?<value>.*?)</p>"""));

        if (string.IsNullOrWhiteSpace(summary) && temperature is null)
        {
            warnings.Add("Current conditions section could not be parsed from weather.gov.");
            return null;
        }

        var detailRows = ParseDetailRows(html);
        detailRows.TryGetValue("Humidity", out var humidityText);
        detailRows.TryGetValue("Wind Speed", out var windText);
        detailRows.TryGetValue("Last update", out var lastUpdateText);

        var (windDirection, windSpeed) = ParseWindText(windText);

        return new WeatherGovCurrentConditions(
            stationName,
            NormalizeVisibleText(summary),
            temperature,
            ParseNullableInt(humidityText),
            windSpeed,
            windDirection,
            ParseWeatherGovTimestamp(lastUpdateText, fetchedAt));
    }

    private static IReadOnlyDictionary<string, string> ParseDetailRows(string html)
    {
        var rows = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in DetailRowRegex().Matches(html))
        {
            var label = NormalizeVisibleText(match.Groups["label"].Value);
            var value = NormalizeVisibleText(match.Groups["value"].Value);
            if (label.Length > 0)
            {
                rows[label] = value;
            }
        }

        return rows;
    }

    private static IReadOnlyList<WeatherGovDailyForecastEntry> ParseDailyForecast(string html, ICollection<string> warnings)
    {
        var entries = DailyForecastRegex()
            .Matches(html)
            .Select(match => new WeatherGovDailyForecastEntry(
                NormalizeVisibleText(match.Groups["period"].Value),
                ParseNullableInt(match.Groups["temp"].Value),
                NormalizeVisibleText(match.Groups["summary"].Value)))
            .Where(entry => entry.PeriodName.Length > 0)
            .ToList();

        if (entries.Count == 0)
        {
            warnings.Add("Seven-day forecast section could not be parsed from weather.gov.");
        }

        return entries;
    }

    private static IReadOnlyList<string> ParseAlerts(string html)
    {
        var headlineAlerts = HeadlineAlertRegex()
            .Matches(html)
            .Select(match => NormalizeVisibleText(match.Groups["title"].Value))
            .Where(title => title.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (headlineAlerts.Count > 0)
        {
            return headlineAlerts;
        }

        return HazardAnchorRegex()
            .Matches(html)
            .Select(match => NormalizeVisibleText(match.Groups["title"].Value))
            .Where(title => title.Length > 0)
            .Where(title => !title.Contains("Outlook", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static IReadOnlyList<WeatherGovHourlyForecastEntry> ParseHourlyForecast(
        string html,
        DateTimeOffset fetchedAt,
        ICollection<string> warnings)
    {
        var entries = new List<WeatherGovHourlyForecastEntry>();

        foreach (Match match in GraphAreaRegex().Matches(html))
        {
            var decoded = WebUtility.HtmlDecode(match.Groups["content"].Value);
            var plainText = NormalizeVisibleText(StripTags(decoded));

            var timestamp = ParseHourlyTimestamp(plainText, fetchedAt);
            if (timestamp is null)
            {
                continue;
            }

            var temp = ParseNullableInt(ExtractNamedValue(plainText, "Temperature"));
            var humidity = ParseNullableInt(ExtractNamedValue(plainText, "Relative Humidity (%)"));
            var precipitation = ParseNullableInt(ExtractNamedValue(plainText, "Precipitation Potential (%)"));
            var (windDirection, windSpeed) = ParseWindText(ExtractNamedValue(plainText, "Surface Wind"));

            entries.Add(new WeatherGovHourlyForecastEntry(
                timestamp.Value,
                temp,
                humidity,
                windSpeed,
                windDirection,
                precipitation));
        }

        if (entries.Count == 0)
        {
            warnings.Add("Hourly weather graph could not be parsed from weather.gov.");
        }

        return entries;
    }

    private static string ExtractSingleValue(string html, string pattern)
    {
        var match = Regex.Match(html, pattern, RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);
        return match.Success ? NormalizeVisibleText(match.Groups["value"].Value) : string.Empty;
    }

    private static string ExtractNamedValue(string text, string label)
    {
        var match = Regex.Match(
            text,
            $@"{Regex.Escape(label)}:\s*(?<value>.*?)(?=(?:[A-Za-z][A-Za-z ()/%]+:)|$)",
            RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);

        return match.Success ? NormalizeVisibleText(match.Groups["value"].Value) : string.Empty;
    }

    private static string NormalizeVisibleText(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var withoutTags = StripTags(WebUtility.HtmlDecode(value));
        return MultiWhitespaceRegex().Replace(withoutTags.Replace("&nbsp;", " "), " ").Trim();
    }

    private static string StripTags(string value) => Regex.Replace(value, "<.*?>", " ", RegexOptions.Singleline | RegexOptions.CultureInvariant);

    private static int? ParseNullableInt(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var match = Regex.Match(raw, @"-?\d+", RegexOptions.CultureInvariant);
        return match.Success && int.TryParse(match.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : null;
    }

    private static (string direction, int? speedMph) ParseWindText(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return (string.Empty, null);
        }

        var normalized = NormalizeVisibleText(raw);
        if (normalized.Equals("Calm", StringComparison.OrdinalIgnoreCase))
        {
            return ("CALM", 0);
        }

        var match = Regex.Match(
            normalized,
            @"(?:(?<dir>[A-Za-z]+)\s+)?(?<speed>\d+)\s*(?:mph)?",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        if (!match.Success)
        {
            return (normalized.ToUpperInvariant(), null);
        }

        var direction = match.Groups["dir"].Success ? NormalizeDirection(match.Groups["dir"].Value) : string.Empty;
        int? speed = int.TryParse(match.Groups["speed"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : null;

        return (direction, speed);
    }

    private static DateTimeOffset? ParseWeatherGovTimestamp(string? raw, DateTimeOffset fetchedAt)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var match = Regex.Match(
            raw,
            @"(?<day>\d{1,2})\s+(?<month>[A-Za-z]{3})\s+(?<time>\d{1,2}:\d{2}\s*[ap]m)\s+(?<zone>[A-Z]{3,4})",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        if (!match.Success)
        {
            return null;
        }

        var candidate = $"{fetchedAt.Year} {match.Groups["day"].Value} {match.Groups["month"].Value} {match.Groups["time"].Value}";
        if (!DateTime.TryParseExact(
                candidate,
                "yyyy d MMM h:mm tt",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var localTime))
        {
            return null;
        }

        return new DateTimeOffset(localTime, OffsetForZone(match.Groups["zone"].Value));
    }

    private static DateTimeOffset? ParseHourlyTimestamp(string raw, DateTimeOffset fetchedAt)
    {
        var match = Regex.Match(
            raw,
            @"(?<month>[A-Za-z]+)\s+(?<day>\d{1,2})\s+at\s+(?<time>\d{1,2}\s*[ap]m)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        if (!match.Success)
        {
            return null;
        }

        var candidate = $"{fetchedAt.Year} {match.Groups["month"].Value} {match.Groups["day"].Value} {match.Groups["time"].Value}";
        if (!DateTime.TryParseExact(
                candidate,
                "yyyy MMMM d htt",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var localTime))
        {
            return null;
        }

        var offset = OffsetForZone("CDT");
        return new DateTimeOffset(localTime, offset);
    }

    private static TimeSpan OffsetForZone(string zone) =>
        zone.ToUpperInvariant() switch
        {
            "CDT" => TimeSpan.FromHours(-5),
            "CST" => TimeSpan.FromHours(-6),
            _ => TimeSpan.FromHours(-5)
        };

    private static string NormalizeDirection(string value)
    {
        var condensed = NormalizeVisibleText(value).Replace(" ", string.Empty, StringComparison.Ordinal);
        return condensed.ToUpperInvariant() switch
        {
            "CALM" => "CALM",
            "NORTH" => "N",
            "SOUTH" => "S",
            "EAST" => "E",
            "WEST" => "W",
            "NORTHEAST" => "NE",
            "NORTHWEST" => "NW",
            "SOUTHEAST" => "SE",
            "SOUTHWEST" => "SW",
            "NORTHNORTHEAST" => "NNE",
            "NORTHNORTHWEST" => "NNW",
            "SOUTHSOUTHEAST" => "SSE",
            "SOUTHSOUTHWEST" => "SSW",
            "EASTNORTHEAST" => "ENE",
            "EASTSOUTHEAST" => "ESE",
            "WESTNORTHWEST" => "WNW",
            "WESTSOUTHWEST" => "WSW",
            _ => condensed.ToUpperInvariant()
        };
    }

    [GeneratedRegex("""<tr>\s*<td[^>]*>\s*<b>(?<label>[^<]+)</b>\s*</td>\s*<td>(?<value>.*?)</td>\s*</tr>""", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex DetailRowRegex();

    [GeneratedRegex("""<li class="forecast-tombstone".*?<p class="period-name">(?<period>.*?)</p>.*?<p class="temp [^"]+">(?:High|Low):\s*(?<temp>\d+).*?</p>.*?<p class="short-desc">(?<summary>.*?)</p>""", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex DailyForecastRegex();

    [GeneratedRegex("""<div class="headline-title">(?<title>.*?)</div>""", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex HeadlineAlertRegex();

    [GeneratedRegex("""class="anchor-hazards">(?<title>.*?)</a>""", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex HazardAnchorRegex();

    [GeneratedRegex("""<area[^>]+onMouseOver="writeText\('(?<content>.*?)'\)""", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex GraphAreaRegex();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex MultiWhitespaceRegex();
}
