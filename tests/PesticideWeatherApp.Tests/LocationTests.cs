using System.Globalization;
using PesticideWeatherApp.Application;
using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Tests;

public sealed class LocationTests
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private static readonly GeoCoordinate RushCenter = new(38.4704, -99.3093);
    private static readonly GeoCoordinate Ames = new(42.0308, -93.6319);

    [Fact]
    public void Parse_ReadsNameAndDecimalDegrees()
    {
        var result = FieldEntryParser.Parse("  North quarter ", "38.4704", "-99.3093", Invariant, []);

        Assert.True(result.IsValid);
        Assert.Equal("North quarter", result.Name);
        Assert.Equal(RushCenter, result.Coordinate);
    }

    [Theory]
    [InlineData("38.4704 N", "99.3093 W", 38.4704, -99.3093)]
    [InlineData("38.4704°n", "99.3093°w", 38.4704, -99.3093)]
    [InlineData("12.5 S", "-99.3093 W", -12.5, -99.3093)]
    [InlineData("38.4704", "120.5 E", 38.4704, 120.5)]
    public void Parse_AcceptsCompassLetters(string latitude, string longitude, double expectedLatitude, double expectedLongitude)
    {
        var result = FieldEntryParser.Parse("Field", latitude, longitude, Invariant, []);

        Assert.True(result.IsValid);
        Assert.Equal(new GeoCoordinate(expectedLatitude, expectedLongitude), result.Coordinate);
    }

    [Fact]
    public void Parse_ReadsNumbersInTheUsersCulture()
    {
        var result = FieldEntryParser.Parse("Feld", "38,4704", "-99,3093", CultureInfo.GetCultureInfo("de-DE"), []);

        Assert.True(result.IsValid);
        Assert.Equal(RushCenter, result.Coordinate);
    }

    [Theory]
    [InlineData("", "38.47", "-99.31", "Enter a name for the field.")]
    [InlineData("Field", "north", "-99.31", "Enter the latitude")]
    [InlineData("Field", "95", "-99.31", "Enter the latitude")]
    [InlineData("Field", "38.47", "", "Enter the longitude")]
    [InlineData("Field", "38.47", "-190", "Enter the longitude")]
    [InlineData("Field", "38.47", "NaN", "Enter the longitude")]
    public void Parse_ReportsWhatIsWrong(string name, string latitude, string longitude, string expectedStart)
    {
        var result = FieldEntryParser.Parse(name, latitude, longitude, Invariant, []);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.StartsWith(expectedStart, StringComparison.Ordinal));
    }

    [Fact]
    public void Parse_RejectsANameAlreadyInUse_AndANameThatIsTooLong()
    {
        var existing = new[] { new SavedField("1", "North Quarter", RushCenter, "La Crosse, KS") };

        var duplicate = FieldEntryParser.Parse("north quarter", "38.47", "-99.31", Invariant, existing);
        var tooLong = FieldEntryParser.Parse(new string('a', 41), "38.47", "-99.31", Invariant, existing);

        Assert.Equal(["A field named \"north quarter\" is already saved."], duplicate.Errors);
        Assert.Equal(["Keep the name to 40 characters or fewer."], tooLong.Errors);
    }

    [Fact]
    public void Store_StartsWithNoFields_AndFollowsTheDevice()
    {
        var store = new SavedFieldStore(new MemoryStorage());

        Assert.Empty(store.Fields);
        Assert.Null(store.ActiveField);
    }

    [Fact]
    public void Store_Add_SavesTheFieldAndMakesItActive()
    {
        var storage = new MemoryStorage();
        var store = new SavedFieldStore(storage);
        var changes = 0;
        store.ActiveLocationChanged += (_, _) => changes++;

        var field = store.Add(" North quarter ", RushCenter, "La Crosse, KS");

        Assert.Equal("North quarter", field.Name);
        Assert.Equal(field, store.ActiveField);
        Assert.Equal(1, changes);

        var reloaded = new SavedFieldStore(storage);
        Assert.Equal([field], reloaded.Fields);
        Assert.Equal(field, reloaded.ActiveField);
    }

    [Fact]
    public void Store_SetActive_SwitchesBetweenFieldsAndTheDevice()
    {
        var store = new SavedFieldStore(new MemoryStorage());
        var first = store.Add("First", RushCenter, "La Crosse, KS");
        var second = store.Add("Second", Ames, "Ames, IA");
        var changes = 0;
        store.ActiveLocationChanged += (_, _) => changes++;

        store.SetActive(first.Id);
        Assert.Equal(first, store.ActiveField);

        store.SetActive(first.Id);
        store.SetActive("no-such-field");
        Assert.Equal(first, store.ActiveField);
        Assert.Equal(1, changes);

        store.SetActive(null);
        Assert.Null(store.ActiveField);
        Assert.Equal(2, changes);
        Assert.Equal([first, second], store.Fields);
    }

    [Fact]
    public void Store_Remove_FallsBackToTheDevice_OnlyWhenTheActiveFieldIsRemoved()
    {
        var storage = new MemoryStorage();
        var store = new SavedFieldStore(storage);
        var first = store.Add("First", RushCenter, "La Crosse, KS");
        var second = store.Add("Second", Ames, "Ames, IA");
        var changes = 0;
        store.ActiveLocationChanged += (_, _) => changes++;

        store.Remove(first.Id);
        Assert.Equal(second, store.ActiveField);
        Assert.Equal(0, changes);

        store.Remove(second.Id);
        Assert.Null(store.ActiveField);
        Assert.Equal(1, changes);
        Assert.Empty(new SavedFieldStore(storage).Fields);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"Fields\":null}")]
    [InlineData("[]")]
    public void Store_TreatsUnreadableSavedData_AsNoFields(string saved)
    {
        var store = new SavedFieldStore(new MemoryStorage { Value = saved });

        Assert.Empty(store.Fields);
        Assert.Null(store.ActiveField);
    }

    [Fact]
    public void Store_DropsSavedFieldsWithUnusableCoordinates()
    {
        var saved = """
            {"Fields":[
              {"Id":"a","Name":"Good","Coordinate":{"Latitude":38.47,"Longitude":-99.31},"PlaceName":"La Crosse, KS"},
              {"Id":"b","Name":"Bad","Coordinate":{"Latitude":138.47,"Longitude":-99.31},"PlaceName":""},
              {"Id":"c","Name":"Missing","Coordinate":null,"PlaceName":""}
            ],"ActiveFieldId":"b"}
            """;
        var store = new SavedFieldStore(new MemoryStorage { Value = saved });

        Assert.Equal(["Good"], store.Fields.Select(field => field.Name));
        Assert.Null(store.ActiveField);
    }

    [Fact]
    public async Task Dashboard_UsesTheActiveField_WithoutAskingTheDevice()
    {
        var fields = new SavedFieldStore(new MemoryStorage());
        var field = fields.Add("North quarter", Ames, "Ames, IA");
        var device = new FakeLocationService(RushCenter);
        var nws = new FakeNwsWeatherService();

        var result = await CreateDashboard(device, fields, nws).LoadAsync(CancellationToken.None);

        Assert.Equal(DashboardStatus.Ready, result.Status);
        Assert.Equal(0, device.Calls);
        Assert.Equal(Ames, nws.ResolvedCoordinate);
        Assert.Equal(field, result.Snapshot!.Field);
        Assert.Equal("Forecast loaded for North quarter, near Test City, KS.", result.Message);
    }

    [Fact]
    public async Task Dashboard_UsesTheDeviceLocation_WhenNoFieldIsActive()
    {
        var device = new FakeLocationService(RushCenter);
        var nws = new FakeNwsWeatherService();

        var result = await CreateDashboard(device, new SavedFieldStore(new MemoryStorage()), nws).LoadAsync(CancellationToken.None);

        Assert.Equal(DashboardStatus.Ready, result.Status);
        Assert.Equal(1, device.Calls);
        Assert.Equal(RushCenter, nws.ResolvedCoordinate);
        Assert.Null(result.Snapshot!.Field);
    }

    [Fact]
    public async Task Dashboard_ReportsOutsideTheAreaServed_ForAPointNwsDoesNotCover()
    {
        var london = new GeoCoordinate(51.5072, -0.1276);
        var nws = new FakeNwsWeatherService { OutsideServiceArea = true };

        var result = await CreateDashboard(new FakeLocationService(london), new SavedFieldStore(new MemoryStorage()), nws)
            .LoadAsync(CancellationToken.None);

        Assert.Equal(DashboardStatus.OutOfArea, result.Status);
        Assert.Null(result.Snapshot);
        Assert.StartsWith("Your device location (51.5072, -0.1276) is outside the area served.", result.Message);
        Assert.Contains("United States", result.Message);
    }

    [Fact]
    public async Task Dashboard_PointsToLocations_WhenTheDeviceLocationIsUnavailable()
    {
        var device = new FakeLocationService(null);

        var result = await CreateDashboard(device, new SavedFieldStore(new MemoryStorage()), new FakeNwsWeatherService())
            .LoadAsync(CancellationToken.None);

        Assert.Equal(DashboardStatus.LocationUnavailable, result.Status);
        Assert.Equal("Location is off. You can also pick or add a saved field under Locations.", result.Message);
    }

    private static WeatherDashboardService CreateDashboard(ILocationService device, ISavedFieldStore fields, INwsWeatherService nws)
    {
        var now = new DateTimeOffset(2026, 6, 15, 18, 0, 0, TimeSpan.Zero);
        var engine = new SprayRuleEngine(new SprayRuleOptions(), new FixedTimeProvider(now));
        return new WeatherDashboardService(
            device,
            fields,
            nws,
            engine,
            new SprayOutlookBuilder(engine, new SprayRuleOptions()),
            new PesticideWeatherApp.Infrastructure.WeatherGraphicsBuilder(),
            new WeatherReportCache(new MemoryStorage()),
            new FixedTimeProvider(now));
    }

    private sealed class FakeLocationService(GeoCoordinate? coordinate) : ILocationService
    {
        public int Calls { get; private set; }

        public Task<LocationAcquisitionResult> GetCurrentLocationAsync(CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(coordinate is null
                ? new LocationAcquisitionResult(LocationAvailability.Disabled, null, "Location is off.")
                : new LocationAcquisitionResult(LocationAvailability.Success, coordinate, "ok"));
        }
    }

    private sealed class FakeNwsWeatherService : INwsWeatherService
    {
        public bool OutsideServiceArea { get; init; }
        public GeoCoordinate? ResolvedCoordinate { get; private set; }

        public Task<ResolvedLocation> ResolveLocationAsync(GeoCoordinate coordinate, CancellationToken cancellationToken)
        {
            if (OutsideServiceArea)
            {
                throw new LocationOutsideServiceAreaException(coordinate);
            }

            ResolvedCoordinate = coordinate;
            return Task.FromResult(new ResolvedLocation(coordinate, "TST", "KSZ000", "Test City, KS", "KSC000", "KSC000", "forecast", "hourly", "stations"));
        }

        public Task<CurrentConditions> GetCurrentConditionsAsync(ResolvedLocation location, CancellationToken cancellationToken) =>
            Task.FromResult(new CurrentConditions(70, 60, 6, 9, "S", "Mostly Cloudy", "Test", DateTimeOffset.UtcNow, null, true));

        public Task<IReadOnlyList<HourlyForecastPoint>> GetHourlyForecastAsync(ResolvedLocation location, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<HourlyForecastPoint>>([]);

        public Task<IReadOnlyList<ForecastPeriod>> GetDailyForecastAsync(ResolvedLocation location, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ForecastPeriod>>([]);

        public Task<IReadOnlyList<NwsAlert>> GetActiveAlertsAsync(ResolvedLocation location, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<NwsAlert>>([]);
    }

    private sealed class MemoryStorage : ISettingsStorage
    {
        public string? Value { get; set; }

        public string? Read() => Value;

        public void Write(string value) => Value = value;
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
