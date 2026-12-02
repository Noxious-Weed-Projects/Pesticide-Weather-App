# Windows Sideload Publishing

## Release Goal
Produce a signed Windows MSIX package for `win-x64` that can be installed directly on tester machines outside the Microsoft Store.

## Machine Prerequisites
- Windows with the Windows 10 SDK available for `10.0.19041.0` or newer.
- .NET 11 SDK (release version 11.0.100 or later; `global.json` refuses preview SDKs) plus the `maui-windows` workload.
- PowerShell access to create and export a local code-signing certificate.
- Network access for package restore if the local NuGet cache is cold.

## Release Configuration
- Project: [`src/PesticideWeatherApp.App/PesticideWeatherApp.App.csproj`](../src/PesticideWeatherApp.App/PesticideWeatherApp.App.csproj)
- Package identity: `Flax.PesticideWeatherApp`
- Publisher subject: `CN=Pesticide Weather App`
- Package version: `0.2.3.0`
- Default runtime: `win-x64`
- MSIX output: `artifacts\packages\windows\win-x64\`
- Publish output: `artifacts\publish\windows\win-x64\`

## First-Time Setup
1. Create a signing certificate:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\New-WindowsSigningCertificate.ps1
```

2. Trust the exported `.cer` on each tester machine:
   - open `PesticideWeatherApp.WindowsSideload.cer`
   - choose **Local Machine** and install it into `Trusted People` (needs an administrator); Windows does not accept a package certificate that is trusted only for the current user
   - the publish script signs with the matching certificate in `Current User\My`; the exported `.pfx` is kept for backup/transfer

## Publish Command

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\Publish-WindowsSideload.ps1
```

Optional parameters:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\Publish-WindowsSideload.ps1 -CertificatePassword 'YourStrongPassword'
powershell -ExecutionPolicy Bypass -File .\scripts\Publish-WindowsSideload.ps1 -SkipSigning
```

## Manual Publish Equivalent

```powershell
$env:LOCALAPPDATA="$PWD\\.localappdata"
$env:LOCALAPPDATA="$PWD\\.localappdata"
$env:DOTNET_CLI_HOME="$PWD\\.dotnet"
$env:NUGET_PACKAGES="$PWD\\.nuget\\packages"
dotnet publish .\src\PesticideWeatherApp.App\PesticideWeatherApp.App.csproj `
  -c Release `
  -f net11.0-windows10.0.19041.0 `
  -r win-x64 `
  --self-contained false `
  --configfile .\NuGet.Config `
  /p:GenerateAppxPackageOnBuild=true `
  /p:PackageCertificateThumbprint="<thumbprint from CurrentUser\\My>" `
  /p:AppxPackageDir="$PWD\artifacts\packages\windows\win-x64\" `
  /p:PublishDir="$PWD\artifacts\publish\windows\win-x64\"
```

## Smoke Test Checklist
Run these on the installed MSIX, not the debug build. The package keeps its data in a different place and has limits the debug build does not.

Install
- Uninstall any earlier build first. Windows will not install a lower version over a higher one (0.2.3 after 1.1.0).
- Install the trusted certificate before opening the package.
- At least once per release, install on a machine or virtual machine that has never had the .NET SDK on it, following the release notes exactly. The package needs the .NET 11 Runtime and the Windows App Runtime, and a developer machine already has both.
- Install the generated MSIX and confirm the app name, icon, publisher, and version (0.2.3.0) look correct in Windows.
- Open Settings in the app and confirm the version line at the bottom reads 0.2.3.

Dashboard
- Launch the app at a location in the United States. Confirm the verdict card (Go, Caution or No-go), the spray factors with a reason each, the 48-hour outlook strip, current conditions, alerts, hourly, and daily sections populate.
- Confirm the "Updated ... ago" line changes as the app sits open.

Locations
- Add a field by latitude and longitude. Confirm the dashboard switches to it and names it.
- Under **Add a Field**, type a town in **Find a place**, choose **Use** on a result and confirm the name, latitude and longitude are filled in.
- Close and reopen the app. Confirm the field is still saved and still in use.
- Switch back to the device's location, then remove the field.
- Add a field outside the United States (for example 51.5072, -0.1276). Confirm it is refused with the "outside the area served" message.

Settings
- Change a threshold (for example wind caution to 5 mph), save, and confirm the wind factor's wording and the verdict follow.
- Switch units to Celsius and confirm the dashboard readings change. Restore defaults and save.

Outage
- With a good load on screen, disconnect the network and press Refresh. Confirm the "Not current" banner appears with the time of the saved data.
- Reconnect. Confirm the banner clears within a few minutes without pressing Refresh.

Location permission
- On the first launch after a fresh install, Windows asks "Let Pesticide Weather App access your precise location?". Confirm the dashboard waits on "Finding the location" while the question is open, and loads after **Yes**. If the window was in the background and Windows did not ask, the dashboard says Windows has not asked yet; bring the window to the front, choose Refresh and confirm the question appears.
- With no saved field in use, open Windows Settings, Privacy & security, Location and turn off **Pesticide Weather App** in the list under **Let apps access your location**. Windows treats this app as a regular app, so **Let desktop apps access your location** does not apply to it. Restart the app and confirm the dashboard says "Location Needed", says location access is turned off, and points to Locations.
- On the Locations page choose **Fill in from this device**. Confirm it shows the same message and fills in nothing.
- Turn the switch back on and confirm the dashboard loads again, by itself within a few minutes or on Refresh. Windows may ask the permission question again.
- Repeat with **Let apps access your location** turned off instead.
- Repeat with **Location services** turned off instead. Windows asks to confirm with **Turn off**; until that is chosen the switch shows Off but location still works.
- Turn off **Let desktop apps access your location** and confirm the app still loads the device's location. If it does not, Windows is treating the app as a desktop app on that machine, and the release notes need to say so.
- The app must never show a location while access is off. It does not use the "last known location", which Windows can answer without the user's consent.

Uninstall
- Confirm uninstall and reinstall work cleanly.

## Versioning Checklist
- For 0.2.3, `ApplicationDisplayVersion=0.2.3`, `ApplicationVersion=5`, `Version=0.2.3`, `WindowsPackageVersion=0.2.3.0`, and `Version="0.2.3.0"` on `Identity` in `Platforms/Windows/Package.appxmanifest`.
- Update all five together before each release. The package version must go up with every release, or Windows will refuse to install it over the previous one.
- Keep the package publisher subject aligned with the signing certificate subject.
- Write the release notes in `docs/release-notes/<version>.md`.
- Archive the generated MSIX, the public `.cer`, the certificate thumbprint used for the build, and the release notes together.

## Publishing a GitHub Release
- The files to attach are in `artifacts\packages\windows\win-x64\PesticideWeatherApp.App_<version>.0_Test\`:
  - `PesticideWeatherApp.App_<version>.0_x64.msix`
  - `PesticideWeatherApp.App_<version>.0_x64.cer`, the public certificate beside it
  - `Dependencies\x64\Microsoft.WindowsAppRuntime.2.msix`, for machines that do not already have the Windows App Runtime
- Keep those file names; the release notes refer to them.
- Never attach or commit the `.pfx`; it holds the private signing key.
- The package is not self-contained. The release notes must tell users to install the .NET 11 Runtime (x64) first.
- Tag the release `v<version>`, for example `v0.2.3`, on the commit the package was built from.
- Use the release notes file as the release description.

## Current Release Warnings
- The build uses release packages only: .NET 11.0.0 and .NET MAUI 11.0.10, pinned by `MauiVersion` in the app project. Raise `MauiVersion` to take a newer MAUI service release.
- Expect a `PRI263` warning about `Microsoft.Maui.Controls.resources.dll`; it comes from MAUI and does not affect the package.
- Expect a warning about missing `mspdbcmf.exe`; symbol package generation is not required for this sideload release.

## Known Environment Notes
- In restricted sandboxes, MSBuild may fail while reading `C:\Users\<user>\AppData\Local\Microsoft SDKs`. Run publish commands in a normal user shell if that happens.
- If restore fails on a new machine, run a normal `dotnet restore` with the same `DOTNET_CLI_HOME` and `NUGET_PACKAGES` values first.
