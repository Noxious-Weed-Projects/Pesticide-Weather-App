# Pesticide Weather App

Tells you whether the weather is suitable for spraying, for any location in the United States that the National Weather Service forecasts: a Go, Caution or No-go verdict with the reason for each factor, and an hour-by-hour outlook for the next 48 hours.

It is a decision aid only. The product label and state regulations always take precedence.

- Install: download the package from the [0.2.3 release](https://github.com/flaxj/Pesticide-Weather-App/releases/tag/v0.2.3) and follow its [release notes](docs/release-notes/0.2.3.md). Newer versions, when there are any, are on the [latest release](https://github.com/flaxj/Pesticide-Weather-App/releases/latest) page.
- Product plan: [docs/PLAN.md](docs/PLAN.md)
- Building and publishing the Windows package: [docs/windows-sideload-publishing.md](docs/windows-sideload-publishing.md)

## Building

Requires the release .NET 11 SDK (11.0.100 or later) with the `maui-windows` workload, on Windows.

```powershell
dotnet test tests/PesticideWeatherApp.Tests/PesticideWeatherApp.Tests.csproj
```

```powershell
dotnet build src/PesticideWeatherApp.App/PesticideWeatherApp.App.csproj -p:Platform=x64
```

## License

Released under the [MIT License](LICENSE).
