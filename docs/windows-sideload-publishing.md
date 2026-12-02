# Windows Sideload Publishing

## Release Goal
Produce a signed Windows MSIX package for `win-x64` that can be installed directly on tester machines outside the Microsoft Store.

## Machine Prerequisites
- Windows with the Windows 10 SDK available for `10.0.19041.0` or newer.
- .NET 11 SDK plus the `maui-windows` workload.
- PowerShell access to create and export a local code-signing certificate.
- Network access for package restore if the local NuGet cache is cold.

## Release Configuration
- Project: [`src/PesticideWeatherApp.App/PesticideWeatherApp.App.csproj`](C:\Users\flax_\source\repos\Pesticide-Weather-App\src\PesticideWeatherApp.App\PesticideWeatherApp.App.csproj)
- Package identity: `Flax.PesticideWeatherApp`
- Publisher subject: `CN=Pesticide Weather App`
- Default package version: `1.1.0.0`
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
   - install it into `Current User\Trusted People`
   - if Windows still warns, also install into `Current User\Trusted Root Certification Authorities` for local testing only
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
- Install the trusted certificate before opening the package.
- Install the generated MSIX and confirm the app name, icon, publisher, and version look correct in Windows.
- Launch the app at a location in the United States and verify the current conditions, alerts, hourly, and daily forecast sections populate.
- Confirm the blocked flows:
  - location denied
  - location disabled
  - location unavailable
  - a location outside the United States
- Confirm uninstall and reinstall work cleanly.

## Versioning Checklist
- For v1.1, set `ApplicationDisplayVersion=1.1.0`, `ApplicationVersion=2`, `Version=1.1.0`, and `WindowsPackageVersion=1.1.0.0`.
- Update `ApplicationDisplayVersion`, `ApplicationVersion`, `Version`, and `WindowsPackageVersion` together before each release.
- Keep the package publisher subject aligned with the signing certificate subject.
- Archive the generated MSIX, certificate thumbprint used for the build, and any release notes together.

## Current Release Warnings
- Expect a .NET 11 preview SDK notice while building and publishing.
- Expect `NU1603` warnings from preview MAUI dependency resolution unless package versions are pinned differently.
- Expect a warning about missing `mspdbcmf.exe`; symbol package generation is not required for this sideload release.

## Known Environment Notes
- In restricted sandboxes, MSBuild may fail while reading `C:\Users\<user>\AppData\Local\Microsoft SDKs`. Run publish commands in a normal user shell if that happens.
- If restore fails on a new machine, run a normal `dotnet restore` with the same `DOTNET_CLI_HOME` and `NUGET_PACKAGES` values first.
