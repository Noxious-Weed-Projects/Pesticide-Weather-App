using System.Net;
using System.Text;
using System.Text.Json;
using PesticideWeatherApp.Domain;
using PesticideWeatherApp.Infrastructure;

namespace PesticideWeatherApp.Tests;

public sealed class NwsWeatherServiceTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task GetCurrentConditionsAsync_UsesLiveObservationSource_WhenStationObservationIsAvailable()
    {
        var service = CreateService(new Dictionary<string, string>
        {
            ["https://api.weather.gov/stations"] = """
                {
                  "features": [
                    {
                      "properties": {
                        "stationIdentifier": "KRSL"
                      }
                    }
                  ]
                }
                """,
            ["https://api.weather.gov/stations/KRSL/observations/latest"] = """
                {
                  "properties": {
                    "timestamp": "2026-03-19T15:00:00Z",
                    "textDescription": "Sunny",
                    "temperature": { "value": 20.0, "unitCode": "wmoUnit:degC" },
                    "windSpeed": { "value": 4.4704, "unitCode": "wmoUnit:m_s-1" },
                    "windDirection": { "value": 90.0, "unitCode": "wmoUnit:degree_(angle)" },
                    "windGust": { "value": 8.9408, "unitCode": "wmoUnit:m_s-1" },
                    "relativeHumidity": { "value": 55.0, "unitCode": "wmoUnit:percent" }
                  }
                }
                """
        });

        var result = await service.GetCurrentConditionsAsync(CreateLocation(), CancellationToken.None);

        Assert.Equal("NWS live station observation (KRSL) from La Crosse, KS", result.Source);
        Assert.Equal(10, Math.Round(result.WindSpeedMph));
        Assert.Equal(20, Math.Round(result.WindGustMph ?? 0));
    }

    [Fact]
    public async Task GetCurrentConditionsAsync_ConvertsKilometersPerHourObservationWind_ToMilesPerHour()
    {
        var service = CreateService(new Dictionary<string, string>
        {
            ["https://api.weather.gov/stations"] = """
                {
                  "features": [
                    {
                      "properties": {
                        "stationIdentifier": "KGBD"
                      }
                    }
                  ]
                }
                """,
            ["https://api.weather.gov/stations/KGBD/observations/latest"] = """
                {
                  "properties": {
                    "timestamp": "2026-03-20T15:30:00Z",
                    "textDescription": "Clear",
                    "temperature": { "value": 20.0, "unitCode": "wmoUnit:degC" },
                    "windSpeed": { "value": 20.376, "unitCode": "wmoUnit:km_h-1" },
                    "windDirection": { "value": 330.0, "unitCode": "wmoUnit:degree_(angle)" },
                    "windGust": { "value": null, "unitCode": "wmoUnit:km_h-1" },
                    "relativeHumidity": { "value": 24.3, "unitCode": "wmoUnit:percent" }
                  }
                }
                """
        });

        var result = await service.GetCurrentConditionsAsync(CreateLocation(), CancellationToken.None);

        Assert.Equal(13, Math.Round(result.WindSpeedMph));
        Assert.Equal("NW", result.WindDirection);
    }

    [Fact]
    public async Task GetCurrentConditionsAsync_UsesHourlyForecastFallbackSource_WhenStationObservationIsUnavailable()
    {
        var service = CreateService(new Dictionary<string, string>
        {
            ["https://api.weather.gov/stations"] = """
                {
                  "features": [
                    {
                      "properties": {
                        "stationIdentifier": "KRSL"
                      }
                    }
                  ]
                }
                """,
            ["https://api.weather.gov/stations/KRSL/observations/latest"] = """
                {
                  "properties": {
                    "timestamp": "2026-03-19T15:00:00Z",
                    "textDescription": "Unavailable",
                    "temperature": { "value": null }
                  }
                }
                """,
            ["https://api.weather.gov/gridpoints/ICT/1,1/forecast/hourly"] = """
                {
                  "properties": {
                    "periods": [
                      {
                        "name": "This Hour",
                        "startTime": "2026-03-19T15:00:00Z",
                        "endTime": "2026-03-19T16:00:00Z",
                        "isDaytime": true,
                        "temperature": 68,
                        "windSpeed": "10 mph",
                        "windDirection": "SE",
                        "shortForecast": "Partly Sunny",
                        "detailedForecast": "Partly Sunny",
                        "probabilityOfPrecipitation": { "value": 20 },
                        "relativeHumidity": { "value": 45 }
                      }
                    ]
                  }
                }
                """
        });

        var result = await service.GetCurrentConditionsAsync(CreateLocation(), CancellationToken.None);

        Assert.Equal("NWS hourly forecast fallback from La Crosse, KS because no station observation was available", result.Source);
    }

    [Fact]
    public async Task GetActiveAlertsAsync_UsesHazardOnsetAndFallsBackToExpiry_ForTheAlertPeriod()
    {
        var service = CreateService(new Dictionary<string, string>
        {
            ["https://api.weather.gov/alerts/active?zone=KSZ046"] = """
                {
                  "features": [
                    {
                      "id": "issued-ahead",
                      "properties": {
                        "event": "Red Flag Warning",
                        "severity": "Severe",
                        "effective": "2026-03-19T15:00:00Z",
                        "onset": "2026-03-20T17:00:00Z",
                        "ends": "2026-03-21T01:00:00Z",
                        "expires": "2026-03-20T03:00:00Z"
                      }
                    },
                    {
                      "id": "no-end",
                      "properties": {
                        "event": "Special Weather Statement",
                        "severity": "Moderate",
                        "effective": "2026-03-19T15:00:00Z",
                        "ends": null,
                        "expires": "2026-03-19T16:00:00Z"
                      }
                    }
                  ]
                }
                """
        });

        var alerts = await service.GetActiveAlertsAsync(CreateLocation(), CancellationToken.None);

        var issuedAhead = alerts.Single(alert => alert.Id == "issued-ahead");
        Assert.Equal(new DateTimeOffset(2026, 3, 20, 17, 0, 0, TimeSpan.Zero), issuedAhead.Effective);
        Assert.Equal(new DateTimeOffset(2026, 3, 21, 1, 0, 0, TimeSpan.Zero), issuedAhead.Ends);

        var noEnd = alerts.Single(alert => alert.Id == "no-end");
        Assert.Equal(new DateTimeOffset(2026, 3, 19, 15, 0, 0, TimeSpan.Zero), noEnd.Effective);
        Assert.Equal(new DateTimeOffset(2026, 3, 19, 16, 0, 0, TimeSpan.Zero), noEnd.Ends);
    }

    [Fact]
    public async Task ResolveLocationAsync_ReportsOutsideTheAreaServed_WhenNwsHasNoSuchPoint()
    {
        // The stub answers 404 for any URL it was not given, as NWS does for points outside the United States.
        var service = CreateService(new Dictionary<string, string>());
        var london = new GeoCoordinate(51.5072, -0.1276);

        var exception = await Assert.ThrowsAsync<PesticideWeatherApp.Application.LocationOutsideServiceAreaException>(
            () => service.ResolveLocationAsync(london, CancellationToken.None));

        Assert.Equal(london, exception.Coordinate);
    }

    [Fact]
    public async Task ResolveLocationAsync_ReportsOutsideTheAreaServed_WhenNwsIssuesNoForecastForThePoint()
    {
        var service = CreateService(new Dictionary<string, string>
        {
            ["https://api.weather.gov/points/27.0000,-90.0000"] = """
                { "properties": { "cwa": "LIX", "forecast": null, "forecastHourly": null } }
                """
        });

        await Assert.ThrowsAsync<PesticideWeatherApp.Application.LocationOutsideServiceAreaException>(
            () => service.ResolveLocationAsync(new GeoCoordinate(27, -90), CancellationToken.None));
    }

    [Fact]
    public async Task ResolveLocationAsync_ReturnsThePlaceAndForecastLinks_ForAPointInTheUnitedStates()
    {
        var service = CreateService(new Dictionary<string, string>
        {
            ["https://api.weather.gov/points/42.0308,-93.6319"] = """
                {
                  "properties": {
                    "cwa": "DMX",
                    "forecast": "https://api.weather.gov/gridpoints/DMX/1,1/forecast",
                    "forecastHourly": "https://api.weather.gov/gridpoints/DMX/1,1/forecast/hourly",
                    "forecastZone": "https://api.weather.gov/zones/forecast/IAZ048",
                    "county": "https://api.weather.gov/zones/county/IAC169",
                    "observationStations": "https://api.weather.gov/gridpoints/DMX/1,1/stations",
                    "relativeLocation": { "properties": { "city": "Ames", "state": "IA" } }
                  }
                }
                """
        });

        var location = await service.ResolveLocationAsync(new GeoCoordinate(42.0308, -93.6319), CancellationToken.None);

        Assert.Equal("Ames, IA", location.ForecastZoneName);
        Assert.Equal("IAZ048", location.ForecastZoneId);
        Assert.Equal("https://api.weather.gov/gridpoints/DMX/1,1/forecast/hourly", location.HourlyForecastUrl);
    }

    private static NwsWeatherService CreateService(IReadOnlyDictionary<string, string> responses)
    {
        var client = new HttpClient(new StubHttpMessageHandler(responses))
        {
            BaseAddress = new Uri("https://api.weather.gov/")
        };

        // Just after the observations in these tests were taken, so they count as current.
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 3, 19, 15, 10, 0, TimeSpan.Zero));
        return new NwsWeatherService(client, JsonOptions, new WeatherGraphicsBuilder(), clock, TimeSpan.Zero);
    }

    private static ResolvedLocation CreateLocation()
    {
        return new ResolvedLocation(
            new GeoCoordinate(38.8867, -98.8598),
            "ICT",
            "KSZ046",
            "La Crosse, KS",
            "KSC165",
            "KSC165",
            "https://api.weather.gov/gridpoints/ICT/1,1/forecast",
            "https://api.weather.gov/gridpoints/ICT/1,1/forecast/hourly",
            "https://api.weather.gov/stations");
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class StubHttpMessageHandler(IReadOnlyDictionary<string, string> responses) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri?.ToString() ?? string.Empty;
            if (!responses.TryGetValue(url, out var payload))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)
                {
                    RequestMessage = request,
                    Content = new StringContent($"No stubbed response for {url}", Encoding.UTF8, "text/plain")
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                RequestMessage = request,
                Content = new StringContent(payload, Encoding.UTF8, "application/geo+json")
            });
        }
    }
}
