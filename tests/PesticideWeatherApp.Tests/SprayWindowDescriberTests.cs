using PesticideWeatherApp.Application;
using PesticideWeatherApp.Domain;

namespace PesticideWeatherApp.Tests;

public sealed class SprayWindowDescriberTests
{
    private static readonly TimeSpan Central = TimeSpan.FromHours(-5);

    // 9:30 AM Monday, Central Daylight Time, expressed in UTC as the engine reports it.
    private static readonly DateTimeOffset Now = new(2026, 6, 15, 14, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Describe_ReportsUnavailable_WhenThereAreNoForecastHours()
    {
        var summary = SprayWindowDescriber.Describe(new SprayOutlook([], null), Now, 48);

        Assert.Equal("Hourly forecast unavailable", summary.Headline);
    }

    [Fact]
    public void Describe_ReportsNoWindow_WhenNoneIsForecast()
    {
        var summary = SprayWindowDescriber.Describe(new SprayOutlook([Hour()], null), Now, 48);

        Assert.Equal("No Go window in the next 48 hours", summary.Headline);
    }

    [Fact]
    public void Describe_ReportsOpenWindow_WithTimeLeftAndWhyItCloses()
    {
        var closing = new SprayFactorResult("wind", "Wind", SprayStatus.Caution, "Wind is 12 mph, above the ideal 3-10 mph range.", 12, "mph");
        var window = new SprayWindow(Now, Local(15, 12), IsOpenNow: true, ReachesEndOfForecast: false, closing);

        var summary = SprayWindowDescriber.Describe(new SprayOutlook([Hour()], window), Now, 48);

        Assert.Equal("Go window open until 12 PM", summary.Headline);
        Assert.Equal("About 2 h 30 min left. Then: Wind is 12 mph, above the ideal 3-10 mph range.", summary.Detail);
    }

    [Fact]
    public void Describe_ReportsOpenWindowReachingTheEndOfTheForecast()
    {
        var window = new SprayWindow(Now, Local(17, 10), IsOpenNow: true, ReachesEndOfForecast: true, null);

        var summary = SprayWindowDescriber.Describe(new SprayOutlook([Hour()], window), Now, 48);

        Assert.Equal("Go window open through Wed 10 AM", summary.Headline);
        Assert.Contains("48 h 30 min", summary.Detail);
    }

    [Fact]
    public void Describe_ReportsNextWindow_WithDayNamesForLaterDays()
    {
        var closing = new SprayFactorResult("rain", "Rain", SprayStatus.NoGo, "Thunderstorms forecast at 1 PM (80% chance), inside the 4-hour rainfast window.", 80, "%");
        var window = new SprayWindow(Local(16, 6), Local(16, 9), IsOpenNow: false, ReachesEndOfForecast: false, closing);

        var summary = SprayWindowDescriber.Describe(new SprayOutlook([Hour()], window), Now, 48);

        Assert.Equal("Next Go window: Tue 6 AM to Tue 9 AM", summary.Headline);
        Assert.StartsWith("Lasts about 3 h. Then: Thunderstorms forecast", summary.Detail);
    }

    [Fact]
    public void Describe_OmitsTheDayName_ForANextWindowLaterToday()
    {
        var window = new SprayWindow(Local(15, 16), Local(15, 19), IsOpenNow: false, ReachesEndOfForecast: false, null);

        var summary = SprayWindowDescriber.Describe(new SprayOutlook([Hour()], window), Now, 48);

        Assert.Equal("Next Go window: 4 PM to 7 PM", summary.Headline);
    }

    [Fact]
    public void FormatTime_UsesTheForecastLocalDay_NotTheUtcDay()
    {
        // 9 PM Central on the 15th is already the 16th in UTC; it is still "today" at the location.
        var lateEvening = new DateTimeOffset(2026, 6, 16, 2, 0, 0, TimeSpan.Zero);

        Assert.Equal("11 PM", SprayWindowDescriber.FormatTime(Local(15, 23), lateEvening));
    }

    [Theory]
    [InlineData(45, "45 min")]
    [InlineData(120, "2 h")]
    [InlineData(150, "2 h 30 min")]
    [InlineData(-5, "0 min")]
    public void FormatDuration_UsesHoursAndMinutes(int minutes, string expected)
    {
        Assert.Equal(expected, SprayWindowDescriber.FormatDuration(TimeSpan.FromMinutes(minutes)));
    }

    private static DateTimeOffset Local(int day, int hour) => new(2026, 6, day, hour, 0, 0, Central);

    private static SprayHourOutlook Hour() =>
        new(Local(15, 9), Local(15, 10), new SprayVerdict(SprayStatus.NoGo, [], [], Local(15, 9)));
}
