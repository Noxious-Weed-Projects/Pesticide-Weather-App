[CmdletBinding()]
param(
    [string]$RuntimeIdentifier = 'win-x64',
    [string]$Configuration = 'Release',
    [string]$CertificateSubject = 'CN=Pesticide Weather App',
    [string]$CertificatePath = '.certificates\windows\PesticideWeatherApp.WindowsSideload.pfx',
    [string]$CertificatePassword = 'PesticideWeatherApp!',
    [switch]$SkipSigning
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$projectPath = Join-Path $repoRoot 'src\PesticideWeatherApp.App\PesticideWeatherApp.App.csproj'
$localAppData = Join-Path $repoRoot '.localappdata'
$dotnetCliHome = Join-Path $repoRoot '.dotnet'
$nugetPackages = Join-Path $repoRoot '.nuget\packages'
$artifactRoot = Join-Path $repoRoot "artifacts\publish\windows\$RuntimeIdentifier"
$packageRoot = Join-Path $repoRoot "artifacts\packages\windows\$RuntimeIdentifier"
$resolvedCertificatePath = Join-Path $repoRoot $CertificatePath

New-Item -ItemType Directory -Force -Path $localAppData, $dotnetCliHome, $nugetPackages, $artifactRoot, $packageRoot | Out-Null

$env:LOCALAPPDATA = $localAppData
$env:DOTNET_CLI_HOME = $dotnetCliHome
$env:NUGET_PACKAGES = $nugetPackages

$publishArguments = @(
    'publish',
    $projectPath,
    '-c', $Configuration,
    '-f', 'net11.0-windows10.0.19041.0',
    '-r', $RuntimeIdentifier,
    '--self-contained', 'false',
    '--configfile', (Join-Path $repoRoot 'NuGet.Config'),
    '/p:GenerateAppxPackageOnBuild=true',
    "/p:AppxPackageDir=$packageRoot\",
    "/p:PublishDir=$artifactRoot\"
)

if ($SkipSigning) {
    $publishArguments += '/p:AppxPackageSigningEnabled=false'
}
else {
    $storeCertificate = Get-ChildItem 'Cert:\CurrentUser\My' |
        Where-Object { $_.Subject -eq $CertificateSubject } |
        Sort-Object NotAfter -Descending |
        Select-Object -First 1

    if ($storeCertificate) {
        $publishArguments += "/p:PackageCertificateThumbprint=$($storeCertificate.Thumbprint)"
    }
    elseif (Test-Path $resolvedCertificatePath) {
        $publishArguments += "/p:PackageCertificateKeyFile=$resolvedCertificatePath"
        $publishArguments += "/p:PackageCertificatePassword=$CertificatePassword"
    }
    else {
        throw "Signing certificate not found in CurrentUser\\My or at '$resolvedCertificatePath'. Run scripts\\New-WindowsSigningCertificate.ps1 first or pass -CertificatePath."
    }
    $publishArguments += '/p:AppxPackageSigningEnabled=true'
}

& dotnet @publishArguments

Write-Host ''
Write-Host "Publish output: $artifactRoot"
Write-Host "MSIX output: $packageRoot"
