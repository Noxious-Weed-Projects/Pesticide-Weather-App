[CmdletBinding()]
param(
    [string]$Subject = 'CN=Pesticide Weather App',
    [string]$OutputDirectory = '.certificates\windows',
    [string]$FriendlyName = 'Pesticide Weather App Sideload',
    [string]$Password = 'PesticideWeatherApp!'
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$resolvedOutputDirectory = Join-Path $repoRoot $OutputDirectory
New-Item -ItemType Directory -Force -Path $resolvedOutputDirectory | Out-Null

$securePassword = ConvertTo-SecureString -String $Password -AsPlainText -Force
$certificate = New-SelfSignedCertificate `
    -Type CodeSigningCert `
    -Subject $Subject `
    -FriendlyName $FriendlyName `
    -KeyUsage DigitalSignature `
    -KeyAlgorithm RSA `
    -KeyLength 2048 `
    -HashAlgorithm SHA256 `
    -KeyExportPolicy Exportable `
    -CertStoreLocation 'Cert:\CurrentUser\My' `
    -NotAfter (Get-Date).AddYears(2)

$pfxPath = Join-Path $resolvedOutputDirectory 'PesticideWeatherApp.WindowsSideload.pfx'
$cerPath = Join-Path $resolvedOutputDirectory 'PesticideWeatherApp.WindowsSideload.cer'

Export-PfxCertificate -Cert $certificate -FilePath $pfxPath -Password $securePassword | Out-Null
Export-Certificate -Cert $certificate -FilePath $cerPath | Out-Null

[pscustomobject]@{
    Subject = $certificate.Subject
    Thumbprint = $certificate.Thumbprint
    PfxPath = $pfxPath
    CerPath = $cerPath
    Password = $Password
}
