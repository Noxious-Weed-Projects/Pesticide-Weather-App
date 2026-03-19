using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Application;

public sealed class CustomAlertService(WeatherAlertRuleOptions options) : ICustomAlertService
{
    public IReadOnlyList<CustomOperationalAlert> Evaluate(CurrentConditions currentConditions, IReadOnlyList<HourlyForecastPoint> hourlyForecast)
    {
        var alerts = new List<CustomOperationalAlert>();

        if (currentConditions.TemperatureFahrenheit > options.HighTemperatureFahrenheit)
        {
            alerts.Add(new CustomOperationalAlert(
                "temperature-high",
                "High Temperature",
                AlertSeverity.Warning,
                $"Current temperature is {currentConditions.TemperatureDisplay}, above the {options.HighTemperatureFahrenheit:0} F spray threshold.",
                "Right now",
                currentConditions.TemperatureFahrenheit,
                "F"));
        }

        if (currentConditions.TemperatureFahrenheit < options.LowTemperatureFahrenheit)
        {
            alerts.Add(new CustomOperationalAlert(
                "temperature-low",
                "Low Temperature",
                AlertSeverity.Warning,
                $"Current temperature is {currentConditions.TemperatureDisplay}, below the {options.LowTemperatureFahrenheit:0} F spray threshold.",
                "Right now",
                currentConditions.TemperatureFahrenheit,
                "F"));
        }

        if (currentConditions.WindSpeedMph <= options.CalmWindThresholdMph)
        {
            alerts.Add(new CustomOperationalAlert(
                "wind-calm",
                "Calm Wind",
                AlertSeverity.Advisory,
                $"Wind is {currentConditions.WindDisplay}, which can reduce drift dispersion.",
                "Right now",
                currentConditions.WindSpeedMph,
                "mph"));
        }

        if (currentConditions.WindSpeedMph > options.HighWindThresholdMph)
        {
            alerts.Add(new CustomOperationalAlert(
                "wind-high",
                "High Wind",
                AlertSeverity.Critical,
                $"Wind is {currentConditions.WindDisplay}, above the {options.HighWindThresholdMph:0} mph spray threshold.",
                "Right now",
                currentConditions.WindSpeedMph,
                "mph"));
        }

        var rainRisk = hourlyForecast
            .Where(point => point.StartTime <= DateTimeOffset.Now.AddHours(options.ApproachingRainWindowHours))
            .Where(point => (point.PrecipitationProbabilityPercent ?? 0) >= options.ApproachingRainProbabilityPercent ||
                            point.ShortForecast.Contains("rain", StringComparison.OrdinalIgnoreCase) ||
                            point.ShortForecast.Contains("showers", StringComparison.OrdinalIgnoreCase) ||
                            point.ShortForecast.Contains("storm", StringComparison.OrdinalIgnoreCase))
            .OrderBy(point => point.StartTime)
            .FirstOrDefault();

        if (rainRisk is not null)
        {
            alerts.Add(new CustomOperationalAlert(
                "rain-approaching",
                "Rain Approaching",
                AlertSeverity.Critical,
                $"Rain risk rises to {rainRisk.PrecipitationProbabilityPercent ?? 0}% by {rainRisk.StartTime:h tt} with {rainRisk.ShortForecast.ToLowerInvariant()}.",
                $"Within {options.ApproachingRainWindowHours} hours",
                rainRisk.PrecipitationProbabilityPercent ?? 0,
                "%"));
        }

        return alerts
            .OrderByDescending(alert => alert.Severity)
            .ThenBy(alert => alert.Title)
            .ToList();
    }
}
