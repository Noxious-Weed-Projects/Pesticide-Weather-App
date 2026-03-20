using PesticideWeatherApp.Domain;
using Xunit.Abstractions;

namespace PesticideWeatherApp.Tests;

public sealed class LiveWeatherGovVerificationTests(ITestOutputHelper output)
{
    private static readonly GeoCoordinate RushCenter = new(38.4704, -99.3093);
    private static readonly GeoCoordinate NearbyRushCountyPoint = new(38.5563, -99.1252);

    [Fact]
    public async Task VerifyRushCenterLiveData_WhenExplicitlyEnabled()
    {
        if (!LiveVerificationEnabled())
        {
            output.WriteLine("Set RUN_LIVE_WEATHER_GOV_VERIFICATION=1 to execute the live weather.gov consistency check.");
            return;
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var verifier = WeatherGovLiveVerifier.Create();

        var report = await verifier.VerifyAsync(RushCenter, timeout.Token);

        output.WriteLine(report.ToDisplayString());
        Assert.True(report.Success, report.ToDisplayString());
    }

    [Fact]
    public async Task VerifyNearbyRushCountyPointLiveData_WhenExplicitlyEnabled()
    {
        if (!LiveVerificationEnabled())
        {
            output.WriteLine("Set RUN_LIVE_WEATHER_GOV_VERIFICATION=1 to execute the live weather.gov consistency check.");
            return;
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var verifier = WeatherGovLiveVerifier.Create();

        var report = await verifier.VerifyAsync(NearbyRushCountyPoint, timeout.Token);

        output.WriteLine(report.ToDisplayString());
        Assert.True(report.Success, report.ToDisplayString());
    }

    private static bool LiveVerificationEnabled() =>
        string.Equals(Environment.GetEnvironmentVariable("RUN_LIVE_WEATHER_GOV_VERIFICATION"), "1", StringComparison.Ordinal);
}
