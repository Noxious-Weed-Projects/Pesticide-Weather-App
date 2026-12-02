using System.Net;
using System.Text;
using System.Text.Json;
using PesticideWeatherApp.Application;
using PesticideWeatherApp.Domain;
using PesticideWeatherApp.Infrastructure;

namespace PesticideWeatherApp.Tests;

public sealed class ReliabilityTests
{
    // 1 PM Central on a June day in Kansas: daytime, well away from the inversion hours.
    private static readonly DateTimeOffset Start = new(2026, 6, 15, 18, 0, 0, TimeSpan.Zero);
    private static readonly GeoCoordinate Home = new(38.8867, -98.8598);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public void Cache_ReturnsTheSavedReport_AfterTheAppRestarts()
    {
        var storage = new MemoryStorage();
        var report = Report(Start);
        new WeatherReportCache(storage).Save("device", report);

        var reloaded = new WeatherReportCache(storage).Find("device");

        Assert.NotNull(reloaded);
        Assert.Equal(report.RetrievedAt, reloaded.RetrievedAt);
        Assert.Equal(report.Location, reloaded.Location);
        Assert.Equal(report.CurrentConditions, reloaded.CurrentConditions);
        Assert.Equal(report.HourlyForecast, reloaded.HourlyForecast);
        Assert.Equal(report.NwsAlerts, reloaded.NwsAlerts);
    }

    [Fact]
    public void Cache_KeepsOnlyTheMostRecentLocations()
    {
        var storage = new MemoryStorage();
        var cache = new WeatherReportCache(storage);
        for (var index = 0; index <= WeatherReportCache.MaximumLocations; index++)
        {
            cache.Save($"field:{index}", Report(Start.AddMinutes(index)));
        }

        var reloaded = new WeatherReportCache(storage);

        Assert.Null(reloaded.Find("field:0"));
        Assert.NotNull(reloaded.Find("field:1"));
        Assert.NotNull(reloaded.Find($"field:{WeatherReportCache.MaximumLocations}"));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"device\":null}")]
    [InlineData("{\"device\":{\"RetrievedAt\":\"2026-06-15T18:00:00+00:00\"}}")]
    public void Cache_TreatsUnreadableSavedData_AsNothingSaved(string saved)
    {
        var cache = new WeatherReportCache(new MemoryStorage { Value = saved });

        Assert.Null(cache.Find("device"));
    }

    [Fact]
    public void Cache_StillServesTheReportThisRun_WhenItCannotBeWritten()
    {
        var cache = new WeatherReportCache(new MemoryStorage { FailWrites = true });

        cache.Save("device", Report(Start));

        Assert.NotNull(cache.Find("device"));
    }

    [Fact]
    public async Task Dashboard_ShowsFreshData_AndIsNotMarkedAsSaved_WhenNwsAnswers()
    {
        var harness = new Harness();

        var result = await harness.Dashboard.LoadAsync(CancellationToken.None);

        Assert.Equal(DashboardStatus.Ready, result.Status);
        Assert.False(result.Snapshot!.IsSavedData);
        Assert.Equal(SprayStatus.Go, result.Snapshot.SprayVerdict.Status);
        Assert.Equal(Start, result.Snapshot.GeneratedAt);
    }

    [Fact]
    public async Task Dashboard_ShowsTheSavedObservation_WhenNwsFailsWithinTheHour()
    {
        var harness = new Harness();
        await harness.Dashboard.LoadAsync(CancellationToken.None);

        harness.Clock.Now = Start.AddMinutes(20);
        harness.Nws.Failure = new HttpRequestException("No such host is known.");
        var result = await harness.Dashboard.LoadAsync(CancellationToken.None);

        Assert.Equal(DashboardStatus.Ready, result.Status);
        var snapshot = result.Snapshot!;
        Assert.True(snapshot.IsSavedData);
        Assert.Equal(Start, snapshot.GeneratedAt);
        Assert.Equal("Test station", snapshot.CurrentConditions.Source);
        Assert.Equal(SprayStatus.Go, snapshot.SprayVerdict.Status);
        Assert.StartsWith("The National Weather Service could not be reached.", result.Message);
    }

    [Fact]
    public async Task Dashboard_GradesTheSavedForecast_AndNeverSaysGo_WhenSavedDataIsHoursOld()
    {
        var harness = new Harness();
        await harness.Dashboard.LoadAsync(CancellationToken.None);

        harness.Clock.Now = Start.AddHours(3).AddMinutes(10);
        harness.Nws.Failure = new HttpRequestException("Service unavailable", null, HttpStatusCode.ServiceUnavailable);
        var result = await harness.Dashboard.LoadAsync(CancellationToken.None);

        Assert.Equal(DashboardStatus.Ready, result.Status);
        var snapshot = result.Snapshot!;
        Assert.True(snapshot.IsSavedData);
        Assert.Equal(SprayStatus.Caution, snapshot.SprayVerdict.Status);
        Assert.Equal(harness.Clock.Now, snapshot.SprayVerdict.EvaluatedAt);

        var dataAge = Assert.Single(snapshot.SprayVerdict.Concerns);
        Assert.Equal("data-age", dataAge.Factor);
        Assert.Contains("3 h 10 min old", dataAge.Reason);

        // The three-hour-old observation is not presented as current; the forecast for this hour is.
        Assert.Contains("hourly forecast saved at", snapshot.CurrentConditions.Source);
        Assert.Equal(Start.AddHours(3), snapshot.CurrentConditions.Timestamp);
        Assert.Null(snapshot.CurrentConditions.WindGustMph);
        Assert.Contains("error 503", result.Message);

        // Go hours ahead are still reported, but not as a window that is open now.
        Assert.NotNull(snapshot.SprayOutlook.NextWindow);
        Assert.False(snapshot.SprayOutlook.NextWindow.IsOpenNow);
    }

    [Fact]
    public async Task Dashboard_DoesNotGradeAnAgingSavedObservationAsNow_EvenWhenItWasSavedRecently()
    {
        // The station reported 89 minutes before the load, which is still accepted as current.
        var harness = new Harness();
        harness.Nws.ObservationAge = TimeSpan.FromMinutes(89);
        var fresh = await harness.Dashboard.LoadAsync(CancellationToken.None);
        Assert.Equal(SprayStatus.Go, fresh.Snapshot!.SprayVerdict.Status);

        // 59 minutes later the saved copy is recent, but the observation in it is 148 minutes old.
        harness.Clock.Now = Start.AddMinutes(59);
        harness.Nws.Failure = new HttpRequestException("offline");
        var result = await harness.Dashboard.LoadAsync(CancellationToken.None);

        var snapshot = result.Snapshot!;
        Assert.True(snapshot.IsSavedData);
        Assert.True(snapshot.CurrentConditions.IsForecast);
        Assert.Equal(SprayStatus.Caution, snapshot.SprayVerdict.Status);
        Assert.Equal("no-observation", Assert.Single(snapshot.SprayVerdict.Concerns).Factor);
    }

    [Fact]
    public async Task Dashboard_HoldsAFreshLoadAtCaution_WhenOnlyTheForecastIsAvailable()
    {
        var harness = new Harness();
        harness.Nws.ObservationUnavailable = true;

        var result = await harness.Dashboard.LoadAsync(CancellationToken.None);

        var snapshot = result.Snapshot!;
        Assert.False(snapshot.IsSavedData);
        Assert.True(snapshot.CurrentConditions.IsForecast);
        Assert.Equal(SprayStatus.Caution, snapshot.SprayVerdict.Status);
        Assert.Equal("no-observation", Assert.Single(snapshot.SprayVerdict.Concerns).Factor);
        Assert.Contains("Wind gusts", snapshot.SprayVerdict.MissingFactors);
    }

    [Fact]
    public async Task Dashboard_DoesNotGradeASavedForecastStandIn_ForAnHourThatHasPassed()
    {
        var harness = new Harness();
        harness.Nws.ObservationUnavailable = true;
        harness.Nws.WindMphFromHour = hour => hour >= 1 ? 25 : 6;
        harness.Clock.Now = Start.AddMinutes(58);
        await harness.Dashboard.LoadAsync(CancellationToken.None);

        // Three minutes later it is the next hour, when the saved forecast has 25 mph wind.
        harness.Clock.Now = Start.AddMinutes(61);
        harness.Nws.Failure = new HttpRequestException("offline");
        var result = await harness.Dashboard.LoadAsync(CancellationToken.None);

        Assert.Equal(SprayStatus.NoGo, result.Snapshot!.SprayVerdict.Status);
        Assert.Equal(25, result.Snapshot.CurrentConditions.WindSpeedMph);
    }

    [Fact]
    public async Task Dashboard_CountsASavedAlertThatBeganPartWayThroughTheHour_WhenSavedDataIsHoursOld()
    {
        var harness = new Harness();
        harness.Nws.Alerts =
        [
            new NwsAlert("t1", "Tornado Warning", "Tornado Warning", AlertSeverity.Critical, "Immediate", Start.AddHours(2).AddMinutes(15), Start.AddHours(4), "Take cover.", "Take cover.")
        ];
        await harness.Dashboard.LoadAsync(CancellationToken.None);

        harness.Clock.Now = Start.AddHours(2).AddMinutes(40);
        harness.Nws.Failure = new HttpRequestException("offline");
        var result = await harness.Dashboard.LoadAsync(CancellationToken.None);

        Assert.Equal(SprayStatus.NoGo, result.Snapshot!.SprayVerdict.Status);
        Assert.Contains(result.Snapshot.SprayVerdict.Concerns, concern => concern.Factor == "nws-alerts" && concern.Status == SprayStatus.NoGo);
    }

    [Fact]
    public async Task Dashboard_KeepsANoGoFromTheSavedForecast_WhenSavedDataIsHoursOld()
    {
        var harness = new Harness();
        harness.Nws.WindMphFromHour = hour => hour >= 2 ? 25 : 6;
        await harness.Dashboard.LoadAsync(CancellationToken.None);

        harness.Clock.Now = Start.AddHours(2).AddMinutes(30);
        harness.Nws.Failure = new TaskCanceledException("timed out");
        var result = await harness.Dashboard.LoadAsync(CancellationToken.None);

        Assert.Equal(SprayStatus.NoGo, result.Snapshot!.SprayVerdict.Status);
        Assert.Contains(result.Snapshot.SprayVerdict.Concerns, concern => concern.Factor == "wind");
        Assert.Contains(result.Snapshot.SprayVerdict.Concerns, concern => concern.Factor == "data-age");
        Assert.StartsWith("The National Weather Service did not answer in time.", result.Message);
    }

    [Fact]
    public async Task Dashboard_RefusesSavedData_OlderThanTheLimit()
    {
        var harness = new Harness();
        await harness.Dashboard.LoadAsync(CancellationToken.None);

        harness.Clock.Now = Start + WeatherDashboardService.MaximumSavedDataAge + TimeSpan.FromMinutes(5);
        harness.Nws.Failure = new HttpRequestException("offline");
        var result = await harness.Dashboard.LoadAsync(CancellationToken.None);

        Assert.Equal(DashboardStatus.Error, result.Status);
        Assert.Null(result.Snapshot);
        Assert.Contains("too old to use", result.Message);
    }

    [Fact]
    public async Task Dashboard_RefusesSavedData_WhenTheClockHasGoneBackwards()
    {
        var harness = new Harness();
        await harness.Dashboard.LoadAsync(CancellationToken.None);

        harness.Clock.Now = Start.AddHours(-2);
        harness.Nws.Failure = new HttpRequestException("offline");
        var result = await harness.Dashboard.LoadAsync(CancellationToken.None);

        Assert.Equal(DashboardStatus.Error, result.Status);
    }

    [Fact]
    public async Task Dashboard_ReportsAnError_WhenNwsFailsAndNothingIsSaved()
    {
        var harness = new Harness();
        harness.Nws.Failure = new HttpRequestException("offline");

        var result = await harness.Dashboard.LoadAsync(CancellationToken.None);

        Assert.Equal(DashboardStatus.Error, result.Status);
        Assert.Equal(
            "The National Weather Service could not be reached. Check the internet connection. No saved data is available for this location.",
            result.Message);
    }

    [Fact]
    public async Task Dashboard_DoesNotUseSavedDeviceData_AfterTheDeviceHasMovedAway()
    {
        var harness = new Harness();
        await harness.Dashboard.LoadAsync(CancellationToken.None);

        // About 35 miles north.
        harness.Device.Coordinate = new GeoCoordinate(Home.Latitude + 0.5, Home.Longitude);
        harness.Clock.Now = Start.AddMinutes(30);
        harness.Nws.Failure = new HttpRequestException("offline");
        var result = await harness.Dashboard.LoadAsync(CancellationToken.None);

        Assert.Equal(DashboardStatus.Error, result.Status);
    }

    [Fact]
    public async Task Dashboard_UsesSavedDeviceData_WhenTheDeviceHasBarelyMoved()
    {
        var harness = new Harness();
        await harness.Dashboard.LoadAsync(CancellationToken.None);

        // About 3.5 miles north.
        harness.Device.Coordinate = new GeoCoordinate(Home.Latitude + 0.05, Home.Longitude);
        harness.Clock.Now = Start.AddMinutes(30);
        harness.Nws.Failure = new HttpRequestException("offline");
        var result = await harness.Dashboard.LoadAsync(CancellationToken.None);

        Assert.Equal(DashboardStatus.Ready, result.Status);
        Assert.True(result.Snapshot!.IsSavedData);
    }

    [Fact]
    public async Task Dashboard_KeepsSavedDataSeparate_ForEachLocation()
    {
        var harness = new Harness();
        var north = harness.Fields.Add("North quarter", new GeoCoordinate(39.5, -98.5), "Test City, KS");
        await harness.Dashboard.LoadAsync(CancellationToken.None);

        var south = harness.Fields.Add("South quarter", new GeoCoordinate(37.5, -98.5), "Test City, KS");
        harness.Clock.Now = Start.AddMinutes(30);
        harness.Nws.Failure = new HttpRequestException("offline");

        var southResult = await harness.Dashboard.LoadAsync(CancellationToken.None);
        Assert.Equal(DashboardStatus.Error, southResult.Status);

        harness.Fields.SetActive(north.Id);
        var northResult = await harness.Dashboard.LoadAsync(CancellationToken.None);
        Assert.Equal(DashboardStatus.Ready, northResult.Status);
        Assert.Equal(north.Coordinate, northResult.Snapshot!.Location.Coordinate);
        Assert.NotEqual(south.Id, northResult.Snapshot.Field!.Id);
    }

    [Fact]
    public async Task Dashboard_StillReportsOutsideTheAreaServed_EvenWithSavedData()
    {
        var harness = new Harness();
        await harness.Dashboard.LoadAsync(CancellationToken.None);

        harness.Nws.Failure = new LocationOutsideServiceAreaException(Home);
        var result = await harness.Dashboard.LoadAsync(CancellationToken.None);

        Assert.Equal(DashboardStatus.OutOfArea, result.Status);
    }

    [Fact]
    public void Distance_IsAboutSixtyNineMiles_ForOneDegreeOfLatitude()
    {
        var distance = new GeoCoordinate(38, -98).DistanceMilesTo(new GeoCoordinate(39, -98));

        Assert.InRange(distance, 68.5, 69.5);
        Assert.Equal(0, Home.DistanceMilesTo(Home), 6);
    }

    [Fact]
    public async Task Nws_TriesAgain_AfterAServerError()
    {
        var handler = new ScriptedHandler((url, attempt) => attempt < 3 ? Status(HttpStatusCode.ServiceUnavailable) : Json(PointJson));
        var service = CreateNws(handler);

        var location = await service.ResolveLocationAsync(Home, CancellationToken.None);

        Assert.Equal("La Crosse, KS", location.ForecastZoneName);
        Assert.Equal(3, handler.Calls);
    }

    [Fact]
    public async Task Nws_TriesAgain_AfterAFailedConnection()
    {
        var handler = new ScriptedHandler((url, attempt) =>
            attempt == 1 ? throw new HttpRequestException("Connection reset.") : Json(PointJson));
        var service = CreateNws(handler);

        await service.ResolveLocationAsync(Home, CancellationToken.None);

        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public async Task Nws_GivesUp_AfterTheRetriesAreUsed()
    {
        var handler = new ScriptedHandler((_, _) => Status(HttpStatusCode.BadGateway));
        var service = CreateNws(handler);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => service.ResolveLocationAsync(Home, CancellationToken.None));

        Assert.Equal(HttpStatusCode.BadGateway, exception.StatusCode);
        Assert.Equal(NwsWeatherService.MaximumRetries + 1, handler.Calls);
    }

    [Fact]
    public async Task Nws_DoesNotRetry_APointOutsideTheAreaServed()
    {
        var handler = new ScriptedHandler((_, _) => Status(HttpStatusCode.NotFound));
        var service = CreateNws(handler);

        await Assert.ThrowsAsync<LocationOutsideServiceAreaException>(
            () => service.ResolveLocationAsync(Home, CancellationToken.None));

        Assert.Equal(1, handler.Calls);
    }

    [Theory]
    // Four hours old: the station has stopped reporting.
    [InlineData("2026-06-15T14:00:00Z", "4.0", "Test Hour Forecast")]
    // Fresh, but with no wind reading.
    [InlineData("2026-06-15T17:50:00Z", "null", "Test Hour Forecast")]
    // Fresh and complete.
    [InlineData("2026-06-15T17:50:00Z", "4.0", "Sunny")]
    public async Task Nws_UsesTheObservation_OnlyWhenItIsRecentAndHasWind(string timestamp, string windValue, string expectedSummary)
    {
        var handler = new ScriptedHandler((url, _) => url switch
        {
            "https://api.weather.gov/stations" => Json(StationsJson),
            "https://api.weather.gov/stations/KRSL/observations/latest" => Json(ObservationJson(timestamp, windValue)),
            "https://api.weather.gov/gridpoints/ICT/1,1/forecast/hourly" => Json(HourlyJson),
            _ => Status(HttpStatusCode.NotFound)
        });

        var conditions = await CreateNws(handler).GetCurrentConditionsAsync(Location(), CancellationToken.None);

        Assert.Equal(expectedSummary, conditions.Summary);
    }

    [Fact]
    public async Task Nws_FallsBackToTheForecast_WhenTheStationServiceIsFailing()
    {
        var handler = new ScriptedHandler((url, _) => url switch
        {
            "https://api.weather.gov/gridpoints/ICT/1,1/forecast/hourly" => Json(HourlyJson),
            _ => Status(HttpStatusCode.InternalServerError)
        });

        var conditions = await CreateNws(handler).GetCurrentConditionsAsync(Location(), CancellationToken.None);

        // The hour under way (1 PM Central), not the first period in the list.
        Assert.Equal("Test Hour Forecast", conditions.Summary);
        Assert.Equal(72, conditions.TemperatureFahrenheit);
        Assert.Contains("hourly forecast fallback", conditions.Source);
        Assert.True(conditions.IsForecast);
    }

    [Fact]
    public async Task Nws_FallsBackToTheForecast_WhenTheStationServiceDoesNotAnswerInTime()
    {
        var handler = new ScriptedHandler((url, _) => url switch
        {
            "https://api.weather.gov/gridpoints/ICT/1,1/forecast/hourly" => Json(HourlyJson),
            _ => throw new TaskCanceledException("The request timed out.", new TimeoutException())
        });

        var conditions = await CreateNws(handler).GetCurrentConditionsAsync(Location(), CancellationToken.None);

        Assert.True(conditions.IsForecast);
        Assert.Equal("Test Hour Forecast", conditions.Summary);
    }

    [Fact]
    public async Task Nws_StopsAtOnce_WhenTheCallerCancels()
    {
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        var handler = new ScriptedHandler((_, _) => throw new OperationCanceledException(cancelled.Token));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateNws(handler).GetCurrentConditionsAsync(Location(), cancelled.Token));
    }

    private const string PointJson = """
        {
          "properties": {
            "cwa": "ICT",
            "forecast": "https://api.weather.gov/gridpoints/ICT/1,1/forecast",
            "forecastHourly": "https://api.weather.gov/gridpoints/ICT/1,1/forecast/hourly",
            "forecastZone": "https://api.weather.gov/zones/forecast/KSZ046",
            "county": "https://api.weather.gov/zones/county/KSC165",
            "observationStations": "https://api.weather.gov/stations",
            "relativeLocation": { "properties": { "city": "La Crosse", "state": "KS" } }
          }
        }
        """;

    private const string StationsJson = """
        { "features": [ { "properties": { "stationIdentifier": "KRSL" } } ] }
        """;

    private const string HourlyJson = """
        {
          "properties": {
            "periods": [
              {
                "name": "", "startTime": "2026-06-15T17:00:00Z", "endTime": "2026-06-15T18:00:00Z", "isDaytime": true,
                "temperature": 70, "windSpeed": "6 mph", "windDirection": "S", "shortForecast": "Earlier Hour Forecast",
                "probabilityOfPrecipitation": { "value": 0 }, "relativeHumidity": { "value": 60 }
              },
              {
                "name": "", "startTime": "2026-06-15T18:00:00Z", "endTime": "2026-06-15T19:00:00Z", "isDaytime": true,
                "temperature": 72, "windSpeed": "7 mph", "windDirection": "S", "shortForecast": "Test Hour Forecast",
                "probabilityOfPrecipitation": { "value": 0 }, "relativeHumidity": { "value": 58 }
              }
            ]
          }
        }
        """;

    private static string ObservationJson(string timestamp, string windValue) => $$"""
        {
          "properties": {
            "timestamp": "{{timestamp}}",
            "textDescription": "Sunny",
            "temperature": { "value": 20.0, "unitCode": "wmoUnit:degC" },
            "windSpeed": { "value": {{windValue}}, "unitCode": "wmoUnit:m_s-1" },
            "windDirection": { "value": 180.0, "unitCode": "wmoUnit:degree_(angle)" },
            "windGust": { "value": null, "unitCode": "wmoUnit:m_s-1" },
            "relativeHumidity": { "value": 55.0, "unitCode": "wmoUnit:percent" }
          }
        }
        """;

    private static NwsWeatherService CreateNws(HttpMessageHandler handler)
    {
        var client = new HttpClient(handler) { BaseAddress = new Uri("https://api.weather.gov/") };
        return new NwsWeatherService(client, JsonOptions, new WeatherGraphicsBuilder(), new MutableClock { Now = Start }, TimeSpan.Zero);
    }

    private static ResolvedLocation Location(GeoCoordinate? coordinate = null) =>
        new(
            coordinate ?? Home,
            "ICT",
            "KSZ046",
            "La Crosse, KS",
            "KSC165",
            "KSC165",
            "https://api.weather.gov/gridpoints/ICT/1,1/forecast",
            "https://api.weather.gov/gridpoints/ICT/1,1/forecast/hourly",
            "https://api.weather.gov/stations");

    private static WeatherReport Report(DateTimeOffset retrievedAt) =>
        new(
            Location(),
            Conditions(retrievedAt),
            Hourly(retrievedAt, _ => 6),
            [],
            [new NwsAlert("a1", "Wind Advisory", "Wind Advisory until 7 PM", AlertSeverity.Advisory, "Expected", retrievedAt, retrievedAt.AddHours(5), "Windy.", "Secure loose objects.")],
            retrievedAt);

    private static CurrentConditions Conditions(DateTimeOffset at, bool isForecast = false) =>
        new(70, 60, 6, isForecast ? null : 9, "S", "Mostly Cloudy", "Test station", at, null, true, isForecast);

    private static IReadOnlyList<HourlyForecastPoint> Hourly(DateTimeOffset from, Func<int, double> windMphFromHour)
    {
        var graphics = new WeatherGraphicsBuilder();
        var firstHour = new DateTimeOffset(from.Year, from.Month, from.Day, from.Hour, 0, 0, from.Offset);
        return Enumerable.Range(0, 54)
            .Select(index => new HourlyForecastPoint(
                firstHour.AddHours(index),
                firstHour.AddHours(index + 1),
                70,
                60,
                0,
                windMphFromHour(index),
                "S",
                "Mostly Cloudy",
                graphics.BuildForecastGraphic("Hour", "Mostly Cloudy", 70, 0, windMphFromHour(index))))
            .ToList();
    }

    private static HttpResponseMessage Json(string payload) =>
        new(HttpStatusCode.OK) { Content = new StringContent(payload, Encoding.UTF8, "application/geo+json") };

    private static HttpResponseMessage Status(HttpStatusCode status) =>
        new(status) { Content = new StringContent("{}", Encoding.UTF8, "application/problem+json") };

    private sealed class Harness
    {
        public Harness()
        {
            var engine = new SprayRuleEngine(new SprayRuleOptions(), Clock);
            Nws = new FakeNws(Clock);
            Dashboard = new WeatherDashboardService(
                Device,
                Fields,
                Nws,
                engine,
                new SprayOutlookBuilder(engine, new SprayRuleOptions()),
                new WeatherGraphicsBuilder(),
                new WeatherReportCache(new MemoryStorage()),
                Clock);
        }

        public MutableClock Clock { get; } = new() { Now = Start };
        public FakeDevice Device { get; } = new() { Coordinate = Home };
        public SavedFieldStore Fields { get; } = new(new MemoryStorage());
        public FakeNws Nws { get; }
        public WeatherDashboardService Dashboard { get; }
    }

    private sealed class FakeDevice : ILocationService
    {
        public GeoCoordinate Coordinate { get; set; } = Home;

        public Task<LocationAcquisitionResult> GetCurrentLocationAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new LocationAcquisitionResult(LocationAvailability.Success, Coordinate, "ok"));
    }

    private sealed class FakeNws(MutableClock clock) : INwsWeatherService
    {
        public Exception? Failure { get; set; }
        public Func<int, double> WindMphFromHour { get; set; } = _ => 6;
        public TimeSpan ObservationAge { get; set; }
        public bool ObservationUnavailable { get; set; }
        public IReadOnlyList<NwsAlert> Alerts { get; set; } = [];

        public Task<ResolvedLocation> ResolveLocationAsync(GeoCoordinate coordinate, CancellationToken cancellationToken) =>
            Failure is null ? Task.FromResult(Location(coordinate)) : Task.FromException<ResolvedLocation>(Failure);

        public Task<CurrentConditions> GetCurrentConditionsAsync(ResolvedLocation location, CancellationToken cancellationToken) =>
            Task.FromResult(Conditions(clock.Now - ObservationAge, ObservationUnavailable));

        public Task<IReadOnlyList<HourlyForecastPoint>> GetHourlyForecastAsync(ResolvedLocation location, CancellationToken cancellationToken) =>
            Task.FromResult(Hourly(clock.Now, WindMphFromHour));

        public Task<IReadOnlyList<ForecastPeriod>> GetDailyForecastAsync(ResolvedLocation location, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ForecastPeriod>>([]);

        public Task<IReadOnlyList<NwsAlert>> GetActiveAlertsAsync(ResolvedLocation location, CancellationToken cancellationToken) =>
            Task.FromResult(Alerts);
    }

    private sealed class ScriptedHandler(Func<string, int, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            try
            {
                var response = respond(request.RequestUri?.ToString() ?? string.Empty, Calls);
                response.RequestMessage = request;
                return Task.FromResult(response);
            }
            catch (Exception exception)
            {
                return Task.FromException<HttpResponseMessage>(exception);
            }
        }
    }

    private sealed class MemoryStorage : ISettingsStorage
    {
        public string? Value { get; set; }
        public bool FailWrites { get; init; }

        public string? Read() => Value;

        public void Write(string value)
        {
            if (FailWrites)
            {
                throw new IOException("Disk full.");
            }

            Value = value;
        }
    }

    private sealed class MutableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }

        public override DateTimeOffset GetUtcNow() => Now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
