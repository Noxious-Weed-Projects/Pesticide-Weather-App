using System.Text;
using PesticideWeatherApp.Application;
using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Tests;

public sealed class PlaceSearchTests
{
    private const string Sample = """
        # comment line
        # name|state|latitude|longitude
        Bison|KS|38.5199|-99.1979
        Bison|OK|36.1959|-97.8979
        Bison|SD|45.5236|-102.4677
        Bisbee|AZ|31.4184|-109.8979
        North Bison Heights|TX|31.0000|-100.0000
        St. Louis|MO|38.6357|-90.2446
        Fort Scott|KS|37.8283|-94.7038
        O'Fallon|IL|38.5973|-89.9148
        Cañon City|CO|38.4431|-105.2206
        Winston-Salem|NC|36.1029|-80.2610
        New York|NY|40.6635|-73.9387
        York|NE|40.8703|-97.5927
        York|PA|39.9651|-76.7315
        Nevada|MO|37.8444|-94.3492
        Kansas City|KS|39.1235|-94.7443
        Kansas City|MO|39.1238|-94.5541
        Franklin|PA|41.3937|-79.8423
        Franklin|PA|40.3423|-78.8845
        Port Washington|WI|43.3847|-87.8850
        Port Angeles|WA|48.1141|-123.4565
        Port Orchard|WA|47.5163|-122.6610
        Rocky Mount|NC|35.9676|-77.8048
        Rocky Point|MT|47.5800|-114.1800
        """;

    private static readonly PlaceIndex Index = PlaceIndex.Parse(new StringReader(Sample));

    [Fact]
    public void Parse_SkipsCommentsAndLinesItCannotRead()
    {
        var index = PlaceIndex.Parse(new StringReader("""
            # comment
            Good|KS|38.5|-99.2

            NoCoordinates|KS
            BadLatitude|KS|north|-99.2
            OffTheMap|KS|95.0|-99.2
            BadState|Kansas|38.5|-99.2
            Also Good|ne|40.8|-97.6
            """));

        Assert.Equal(2, index.Count);
        Assert.Equal("NE", index.Search("also good", 5).Single().State);
    }

    [Fact]
    public void Search_PutsTheWholeNameFirst_ThenNamesThatStartWithIt_ThenLaterWords()
    {
        var results = Index.Search("bison", 10);

        Assert.Equal(
            ["Bison, KS", "Bison, OK", "Bison, SD", "North Bison Heights, TX"],
            results.Select(place => place.DisplayName));
    }

    [Fact]
    public void Search_FindsPlacesFromTheStartOfTheName_AsTheUserTypes()
    {
        var results = Index.Search("bis", 10);

        Assert.Equal("Bison, KS", results[0].DisplayName);
        Assert.Contains(results, place => place.DisplayName == "Bisbee, AZ");
    }

    [Theory]
    [InlineData("Bison, KS")]
    [InlineData("bison,ks")]
    [InlineData("Bison, Kansas")]
    [InlineData("bison ks")]
    [InlineData("BISON KANSAS")]
    public void Search_NarrowsToAState_GivenAsACodeOrAName(string query)
    {
        var results = Index.Search(query, 10);

        Assert.Equal("Bison, KS", results[0].DisplayName);
        Assert.DoesNotContain(results, place => place.State == "OK");
    }

    [Theory]
    [InlineData("st louis")]
    [InlineData("St. Louis")]
    [InlineData("saint louis")]
    [InlineData("ft scott")]
    [InlineData("Fort Scott")]
    [InlineData("ofallon")]
    [InlineData("O'Fallon")]
    [InlineData("canon city")]
    [InlineData("Cañon City")]
    [InlineData("winston salem")]
    [InlineData("Winston-Salem")]
    public void Search_IgnoresPunctuationAccentsAndCommonAbbreviations(string query)
    {
        Assert.Single(Index.Search(query, 10));
    }

    [Fact]
    public void Search_ReadsATrailingStateNameAsPartOfThePlace_WhenThatIsWhatMatches()
    {
        // "york" is not a state, and "new york" is both a city and a state.
        Assert.Equal("New York, NY", Index.Search("new york", 10)[0].DisplayName);
        Assert.Equal("Kansas City, KS", Index.Search("kansas city", 10)[0].DisplayName);

        // "nevada mo" is the Missouri town, not anything in Nevada.
        Assert.Equal("Nevada, MO", Index.Search("nevada mo", 10).Single().DisplayName);
    }

    [Fact]
    public void Search_PutsAPlaceWithExactlyThatNameFirst_EvenWhenTheNameEndsInAState()
    {
        Assert.Equal(
            ["Port Washington, WI", "Port Angeles, WA", "Port Orchard, WA"],
            Index.Search("port washington", 10).Select(place => place.DisplayName));

        // With room for only one result, it is the town, not a place in Washington.
        Assert.Equal("Port Washington, WI", Index.Search("Port Washington", 1).Single().DisplayName);
    }

    [Fact]
    public void Search_DoesNotReadMountAsMontana()
    {
        Assert.Equal("Rocky Mount, NC", Index.Search("rocky mount", 10).Single().DisplayName);
        Assert.Equal("Rocky Mount, NC", Index.Search("rocky mt", 10)[0].DisplayName);
        Assert.Equal("Rocky Point, MT", Index.Search("rocky, mt", 10).Single().DisplayName);
        Assert.Equal("Rocky Point, MT", Index.Search("rocky montana", 10).Single().DisplayName);
    }

    [Fact]
    public void Search_PrefersTheStateReading_ForTwoWordStateNames()
    {
        var results = Index.Search("york new york", 10);

        Assert.NotEmpty(results);
        Assert.DoesNotContain(results, place => place.State != "NY");
    }

    [Fact]
    public void Search_KeepsDifferentPlacesWithTheSameNameAndState()
    {
        var results = Index.Search("franklin, pa", 10);

        Assert.Equal(2, results.Count);
        Assert.NotEqual(results[0].Coordinate, results[1].Coordinate);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("b")]
    [InlineData(",")]
    [InlineData("zzzzzz")]
    public void Search_ReturnsNothing_ForTextThatIsEmptyTooShortOrUnknown(string? query)
    {
        Assert.Empty(Index.Search(query, 10));
    }

    [Fact]
    public void Search_ReturnsNoMoreThanTheMaximum()
    {
        Assert.Equal(2, Index.Search("bison", 2).Count);
        Assert.Empty(Index.Search("bison", 0));
    }

    [Fact]
    public async Task PlaceSearch_ReadsTheListOnce_AndTriesAgainAfterAFailedRead()
    {
        var opens = 0;
        var search = new PlaceSearch(() =>
        {
            opens++;
            return opens == 1
                ? Task.FromException<Stream>(new IOException("not ready"))
                : Task.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes(Sample)));
        });

        await Assert.ThrowsAsync<IOException>(() => search.SearchAsync("bison", 5));
        Assert.Equal(4, (await search.SearchAsync("bison", 5)).Count);
        Assert.Single(await search.SearchAsync("bisbee", 5));
        Assert.Equal(2, opens);
    }

    [Fact]
    public void BundledList_CoversTheUnitedStates_AndEveryLineIsReadable()
    {
        var path = Path.Combine(RepositoryRoot(), "src", "PesticideWeatherApp.App", "Resources", "Raw", "us-places.txt");
        var lines = File.ReadAllLines(path);
        var dataLines = lines.Count(line => line.Length > 0 && line[0] != '#');

        using var reader = new StreamReader(path, Encoding.UTF8);
        var index = PlaceIndex.Parse(reader);

        Assert.Equal(dataLines, index.Count);
        Assert.InRange(index.Count, 30_000, 40_000);

        Assert.Equal(new GeoCoordinate(38.5199, -99.1979), index.Search("Bison, KS", 1).Single().Coordinate);
        Assert.Equal("Ames, IA", index.Search("ames iowa", 1).Single().DisplayName);
        Assert.Equal("Anchorage, AK", index.Search("anchorage, alaska", 1).Single().DisplayName);
        Assert.Equal("Honolulu, HI", index.Search("honolulu", 1).Single().DisplayName);
        Assert.Equal("PR", index.Search("san juan, puerto rico", 1).Single().State);
        Assert.Equal("Indianapolis, IN", index.Search("indianapolis", 1).Single().DisplayName);
        Assert.Equal("Cañon City, CO", index.Search("canon city", 1).Single().DisplayName);

        // Names that end in a state name, or in Mount.
        Assert.Equal("Port Washington", index.Search("port washington", 8)[0].Name);
        Assert.Equal("West New York, NJ", index.Search("west new york", 8)[0].DisplayName);
        Assert.Equal("New Virginia, IA", index.Search("new virginia", 8)[0].DisplayName);
        Assert.Equal("Spring Mount, PA", index.Search("spring mount", 8)[0].DisplayName);
        Assert.Equal("Rocky Mount", index.Search("rocky mount", 8)[0].Name);

        // Cities merged with their county are listed under the city's name.
        Assert.Equal("Nashville, TN", index.Search("nashville tn", 1).Single().DisplayName);
        Assert.Equal("Lexington, KY", index.Search("lexington, ky", 1).Single().DisplayName);
        Assert.Equal("Athens, GA", index.Search("athens georgia", 1).Single().DisplayName);
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "PesticideWeatherApp.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Could not find the repository root.");
    }
}
