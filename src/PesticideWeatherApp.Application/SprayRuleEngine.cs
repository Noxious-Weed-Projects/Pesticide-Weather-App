using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Application;

public sealed class SprayRuleEngine(SprayRuleOptions options, TimeProvider timeProvider) : ISprayRuleEngine
{
    private static readonly string[] PrecipitationWords = ["rain", "shower", "storm", "drizzle", "snow", "sleet"];
    private static readonly string[] ClearSkyWords = ["clear", "fair", "sunny", "few clouds"];

    public SprayVerdict Evaluate(
        CurrentConditions currentConditions,
        IReadOnlyList<HourlyForecastPoint> hourlyForecast,
        IReadOnlyList<NwsAlert> nwsAlerts,
        GeoCoordinate coordinate)
    {
        var reading = new Reading(
            currentConditions.TemperatureFahrenheit,
            currentConditions.RelativeHumidityPercent,
            currentConditions.WindSpeedMph,
            currentConditions.WindGustMph,
            currentConditions.Summary,
            IsObservation: true);

        return Evaluate(reading, timeProvider.GetUtcNow(), hourlyForecast, nwsAlerts, coordinate);
    }

    public SprayVerdict EvaluateForecastHour(
        HourlyForecastPoint hour,
        IReadOnlyList<HourlyForecastPoint> hourlyForecast,
        IReadOnlyList<NwsAlert> nwsAlerts,
        GeoCoordinate coordinate)
    {
        // The NWS hourly forecast carries no gusts, so that factor is reported as missing.
        var reading = new Reading(
            hour.TemperatureFahrenheit,
            hour.RelativeHumidityPercent,
            hour.WindSpeedMph,
            null,
            hour.ShortForecast,
            IsObservation: false);

        return Evaluate(reading, hour.StartTime, hourlyForecast, nwsAlerts, coordinate);
    }

    /// <summary>Grades one set of conditions as of <paramref name="now"/>, the time they apply to.</summary>
    private SprayVerdict Evaluate(
        Reading currentConditions,
        DateTimeOffset now,
        IReadOnlyList<HourlyForecastPoint> hourlyForecast,
        IReadOnlyList<NwsAlert> nwsAlerts,
        GeoCoordinate coordinate)
    {
        var factors = new List<SprayFactorResult>();
        var missing = new List<string>();

        factors.Add(EvaluateWind(currentConditions));
        AddOrMissing(EvaluateGusts(currentConditions), "Wind gusts");
        factors.Add(EvaluateTemperature(currentConditions));
        AddOrMissing(EvaluateHumidity(currentConditions), "Relative humidity");
        AddOrMissing(EvaluateDeltaT(currentConditions), "Delta T");
        AddOrMissing(EvaluateInversion(currentConditions, coordinate, now), "Inversion risk");
        factors.Add(EvaluateRain(currentConditions, hourlyForecast, now));
        factors.Add(EvaluateOfficialAlerts(nwsAlerts, now));

        var ordered = factors
            .OrderByDescending(factor => factor.Status)
            .ThenBy(factor => factor.Title, StringComparer.Ordinal)
            .ToList();
        var status = ordered.Count == 0 ? SprayStatus.Go : ordered[0].Status;

        return new SprayVerdict(status, ordered, missing, now);

        void AddOrMissing(SprayFactorResult? result, string title)
        {
            if (result is null)
            {
                missing.Add(title);
            }
            else
            {
                factors.Add(result);
            }
        }
    }

    private SprayFactorResult EvaluateWind(Reading current)
    {
        var wind = current.WindSpeedMph;
        var (status, reason) = wind switch
        {
            _ when wind < options.WindMinimumMph =>
                (SprayStatus.NoGo, $"Wind is {wind:0} mph, below the {options.WindMinimumMph:0} mph minimum. Near-calm air lets spray hang and drift."),
            _ when wind > options.WindMaximumMph =>
                (SprayStatus.NoGo, $"Wind is {wind:0} mph, above the {options.WindMaximumMph:0} mph limit."),
            _ when wind > options.WindCautionMph =>
                (SprayStatus.Caution, $"Wind is {wind:0} mph, above the ideal {options.WindMinimumMph:0}-{options.WindCautionMph:0} mph range."),
            _ => (SprayStatus.Go, $"Wind is {wind:0} mph, inside the {options.WindMinimumMph:0}-{options.WindCautionMph:0} mph range.")
        };

        return new SprayFactorResult("wind", "Wind", status, reason, wind, "mph");
    }

    private SprayFactorResult? EvaluateGusts(Reading current)
    {
        if (current.WindGustMph is not { } gust)
        {
            return null;
        }

        var (status, reason) = gust switch
        {
            _ when gust > options.GustMaximumMph =>
                (SprayStatus.NoGo, $"Gusts reach {gust:0} mph, above the {options.GustMaximumMph:0} mph limit."),
            _ when gust >= options.GustCautionMph =>
                (SprayStatus.Caution, $"Gusts reach {gust:0} mph, at or above {options.GustCautionMph:0} mph."),
            _ => (SprayStatus.Go, $"Gusts reach {gust:0} mph, below {options.GustCautionMph:0} mph.")
        };

        return new SprayFactorResult("gusts", "Wind gusts", status, reason, gust, "mph");
    }

    private SprayFactorResult EvaluateTemperature(Reading current)
    {
        var temperature = current.TemperatureFahrenheit;
        var (status, reason) = temperature switch
        {
            _ when temperature < options.TemperatureMinimumFahrenheit =>
                (SprayStatus.NoGo, $"Temperature is {temperature:0} F, below the {options.TemperatureMinimumFahrenheit:0} F minimum."),
            _ when temperature > options.TemperatureMaximumFahrenheit =>
                (SprayStatus.NoGo, $"Temperature is {temperature:0} F, above the {options.TemperatureMaximumFahrenheit:0} F limit."),
            _ when temperature > options.TemperatureCautionFahrenheit =>
                (SprayStatus.Caution, $"Temperature is {temperature:0} F, above {options.TemperatureCautionFahrenheit:0} F. Volatility and evaporation increase."),
            _ => (SprayStatus.Go, $"Temperature is {temperature:0} F, inside the {options.TemperatureMinimumFahrenheit:0}-{options.TemperatureCautionFahrenheit:0} F range.")
        };

        return new SprayFactorResult("temperature", "Temperature", status, reason, temperature, "F");
    }

    private SprayFactorResult? EvaluateHumidity(Reading current)
    {
        if (current.RelativeHumidityPercent is not { } humidity)
        {
            return null;
        }

        var (status, reason) = humidity switch
        {
            _ when humidity < options.HumidityMinimumPercent =>
                (SprayStatus.NoGo, $"Humidity is {humidity:0}%, below the {options.HumidityMinimumPercent:0}% minimum. Droplets evaporate quickly."),
            _ when humidity <= options.HumidityCautionPercent =>
                (SprayStatus.Caution, $"Humidity is {humidity:0}%, at or below {options.HumidityCautionPercent:0}%."),
            _ => (SprayStatus.Go, $"Humidity is {humidity:0}%, above {options.HumidityCautionPercent:0}%.")
        };

        return new SprayFactorResult("humidity", "Relative humidity", status, reason, humidity, "%");
    }

    private SprayFactorResult? EvaluateDeltaT(Reading current)
    {
        if (current.RelativeHumidityPercent is not { } humidity)
        {
            return null;
        }

        var deltaT = DeltaT.CalculateFahrenheit(current.TemperatureFahrenheit, humidity);
        var (status, reason) = deltaT switch
        {
            _ when deltaT > options.DeltaTMaximumFahrenheit =>
                (SprayStatus.NoGo, $"Delta T is {deltaT:0.0} F, above the {options.DeltaTMaximumFahrenheit:0.0} F limit. Droplets evaporate too fast."),
            _ when deltaT > options.DeltaTCautionFahrenheit =>
                (SprayStatus.Caution, $"Delta T is {deltaT:0.0} F, above the ideal {options.DeltaTMinimumFahrenheit:0.0}-{options.DeltaTCautionFahrenheit:0.0} F range."),
            _ when deltaT < options.DeltaTMinimumFahrenheit =>
                (SprayStatus.Caution, $"Delta T is {deltaT:0.0} F, below {options.DeltaTMinimumFahrenheit:0.0} F. Droplets stay airborne longer in humid air."),
            _ => (SprayStatus.Go, $"Delta T is {deltaT:0.0} F, inside the {options.DeltaTMinimumFahrenheit:0.0}-{options.DeltaTCautionFahrenheit:0.0} F range.")
        };

        return new SprayFactorResult("delta-t", "Delta T", status, reason, deltaT, "F");
    }

    private SprayFactorResult? EvaluateInversion(Reading current, GeoCoordinate coordinate, DateTimeOffset now)
    {
        if (SolarCalculator.GetSunTimes(now, coordinate) is not { } sun)
        {
            return null;
        }

        var margin = TimeSpan.FromHours(options.InversionHoursAroundNight);
        var inInversionPeriod = now <= sun.Sunrise + margin || now >= sun.Sunset - margin;
        var clearSky = IsClearSky(current.SkyText);
        var wind = current.WindSpeedMph;

        var (status, reason) = (inInversionPeriod, clearSky) switch
        {
            (true, true) when wind < options.InversionWindMph =>
                (SprayStatus.NoGo, $"Inversion likely: clear sky, wind {wind:0} mph, and it is between late evening and early morning."),
            (true, false) when wind < options.InversionWindMph =>
                (SprayStatus.Caution, $"Inversion possible: wind is {wind:0} mph between late evening and early morning."),
            (true, true) when wind < options.InversionMarginalWindMph =>
                (SprayStatus.Caution, $"Inversion possible: clear sky and light wind ({wind:0} mph) between late evening and early morning."),
            _ => (SprayStatus.Go, "Inversion unlikely.")
        };

        return new SprayFactorResult("inversion", "Inversion risk", status, reason, null, string.Empty, IsEstimate: true);
    }

    private SprayFactorResult EvaluateRain(Reading current, IReadOnlyList<HourlyForecastPoint> hourlyForecast, DateTimeOffset now)
    {
        const string title = "Rain";

        if (current.IsObservation && MentionsPrecipitation(current.SkyText) && !IsChanceWording(current.SkyText))
        {
            return new SprayFactorResult("rain", title, SprayStatus.NoGo, $"Precipitation is being reported now ({current.SkyText.ToLowerInvariant()}).", null, "%");
        }

        var windowEnd = now.AddHours(options.RainfastWindowHours);
        var hours = hourlyForecast
            .Where(point => point.StartTime < windowEnd && point.EndTime > now)
            .OrderBy(point => point.StartTime)
            .ToList();

        var blocking = hours.FirstOrDefault(point =>
            (point.PrecipitationProbabilityPercent ?? 0) >= options.RainMaximumProbabilityPercent ||
            (MentionsPrecipitation(point.ShortForecast) && !IsChanceWording(point.ShortForecast)));
        if (blocking is not null)
        {
            return new SprayFactorResult(
                "rain",
                title,
                SprayStatus.NoGo,
                $"{blocking.ShortForecast} forecast at {blocking.HourDisplay} ({blocking.PrecipitationProbabilityPercent ?? 0}% chance), inside the {options.RainfastWindowHours}-hour rainfast window.",
                blocking.PrecipitationProbabilityPercent,
                "%");
        }

        var marginal = hours.FirstOrDefault(point =>
            (point.PrecipitationProbabilityPercent ?? 0) >= options.RainCautionProbabilityPercent ||
            MentionsPrecipitation(point.ShortForecast));
        if (marginal is not null)
        {
            return new SprayFactorResult(
                "rain",
                title,
                SprayStatus.Caution,
                $"{marginal.ShortForecast} at {marginal.HourDisplay} ({marginal.PrecipitationProbabilityPercent ?? 0}% chance), inside the {options.RainfastWindowHours}-hour rainfast window.",
                marginal.PrecipitationProbabilityPercent,
                "%");
        }

        var highest = hours.Count == 0 ? null : hours.Max(point => point.PrecipitationProbabilityPercent);
        return new SprayFactorResult("rain", title, SprayStatus.Go, $"No rain expected in the next {options.RainfastWindowHours} hours.", highest, "%");
    }

    private static SprayFactorResult EvaluateOfficialAlerts(IReadOnlyList<NwsAlert> nwsAlerts, DateTimeOffset now)
    {
        const string title = "NWS alerts";

        var worst = nwsAlerts
            .Where(alert => (alert.Effective is null || alert.Effective <= now) && (alert.Ends is null || alert.Ends > now))
            .OrderByDescending(alert => alert.Severity)
            .FirstOrDefault();

        var (status, reason) = worst switch
        {
            { Severity: AlertSeverity.Critical } => (SprayStatus.NoGo, $"{worst.Event} is in effect."),
            { Severity: AlertSeverity.Warning } => (SprayStatus.Caution, $"{worst.Event} is in effect."),
            _ => (SprayStatus.Go, "No severe NWS alerts in effect.")
        };

        return new SprayFactorResult("nws-alerts", title, status, reason, null, string.Empty);
    }

    private static bool IsClearSky(string summary) =>
        !summary.Contains("partly", StringComparison.OrdinalIgnoreCase) &&
        ClearSkyWords.Any(word => summary.Contains(word, StringComparison.OrdinalIgnoreCase));

    private static bool MentionsPrecipitation(string text) =>
        PrecipitationWords.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));

    private static bool IsChanceWording(string text) =>
        text.Contains("chance", StringComparison.OrdinalIgnoreCase);

    private sealed record Reading(
        double TemperatureFahrenheit,
        double? RelativeHumidityPercent,
        double WindSpeedMph,
        double? WindGustMph,
        string SkyText,
        bool IsObservation);
}
