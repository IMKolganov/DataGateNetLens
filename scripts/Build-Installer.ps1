#requires -Version 5.1
# Builds dist\DataGateNetLensSetup-<version>.exe. Needs only the .NET SDK, no administrator rights.
# With -CertificateThumbprint the programs and the installer are signed with that code signing
# certificate from the personal store; without it they stay unsigned and SmartScreen warns.
param(
    [string]$CertificateThumbprint,
    [string]$TimestampServer = 'http://timestamp.digicert.com'
)
$ErrorActionPreference = 'Stop'

$root = Split-Path $PSScriptRoot -Parent
$dist = Join-Path $root 'dist'
$payload = Join-Path $dist 'payload'
$zip = Join-Path $dist 'payload.zip'

$dotnet = Join-Path $env:USERPROFILE '.dotnet\dotnet.exe'
if (-not (Test-Path $dotnet)) { $dotnet = (Get-Command dotnet).Source }

function Publish([string]$project, [string]$output, [string[]]$extra) {
    & $dotnet publish (Join-Path $root "src\$project") -c Release -r win-x64 --self-contained true -o $output -nologo -v q @extra
    if ($LASTEXITCODE -ne 0) { throw "Publishing $project failed with code $LASTEXITCODE" }
}

$certificate = $null
if ($CertificateThumbprint) {
    # Looked up before the long build, so that a typo fails at once.
    $certificate = Get-Item "Cert:\CurrentUser\My\$CertificateThumbprint"
}

function Add-Signature([string[]]$files) {
    if (-not $certificate) { return }
    foreach ($file in $files) {
        $signature = Set-AuthenticodeSignature -FilePath $file -Certificate $certificate -HashAlgorithm SHA256 -TimestampServer $TimestampServer
        if ($signature.Status -ne 'Valid') { throw "Signing $file failed: $($signature.StatusMessage)" }
    }
}

if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }

# Self-contained, so the installed program does not depend on a .NET on the target computer.
Publish 'DataGateNetLens.Service' (Join-Path $payload 'Service')
Publish 'DataGateNetLens.App' (Join-Path $payload 'App')

# Debug symbols (over 100 MB from Skia alone) and TraceEvent's libraries for other processors are not needed.
Get-ChildItem $payload -Recurse -File -Filter *.pdb | Remove-Item
foreach ($part in 'Service', 'App') {
    foreach ($other in 'x86', 'arm64') {
        $folder = Join-Path (Join-Path $payload $part) $other
        if (Test-Path $folder) { Remove-Item $folder -Recurse -Force }
    }
}

# Only our own files; the libraries carry their authors' signatures.
Add-Signature (Get-ChildItem $payload -Recurse -File -Include 'DataGateNetLens*.exe', 'DataGateNetLens*.dll').FullName

Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($payload, $zip)

$setup = Join-Path $dist 'setup'
Publish 'DataGateNetLens.Installer' $setup @("-p:PayloadZip=$zip")

$exe = Join-Path $setup 'DataGateNetLensSetup.exe'
$version = (Get-Item $exe).VersionInfo.FileVersion -replace '\.0$'
$result = Join-Path $dist "DataGateNetLensSetup-$version.exe"
Copy-Item $exe $result
Add-Signature $result
Remove-Item $payload, $setup, $zip -Recurse -Force

Write-Host ("{0} ({1:N0} MB)" -f $result, ((Get-Item $result).Length / 1MB))
