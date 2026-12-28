#!/usr/bin/env pwsh
[CmdletBinding()]
param(
    [string]$Version,
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [string]$TargetAbi = '10.10.0',
    [string]$TargetAbiJellyfin12 = '12.0.0.0',
    [switch]$UpdateManifest,
    [string]$SourceUrl,
    [string]$Changelog,
    [string]$Repository = 'LinFor/jellyfin-plugin-kinopoisk',
    [string]$RepositoryRoot = $(Resolve-Path (Join-Path $PSScriptRoot '..')),
    [switch]$NoPause
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

. (Join-Path $PSScriptRoot 'lib/Manifest.ps1')

try {

$srcRoot = Join-Path $RepositoryRoot 'src'
$distDir = Join-Path $RepositoryRoot 'dist/kinopoisk'
$manifestPath = Join-Path $RepositoryRoot 'dist/manifest.json'
$changelogPath = Join-Path $RepositoryRoot 'CHANGELOG.md'

if (-not $Version) {
    $Version = Get-VersionFromChangelog -ChangelogPath $changelogPath
}

if (-not $Changelog) {
    $Changelog = Get-ChangelogSection -ChangelogPath $changelogPath -Version $Version
}

$buildTargets = @(
    @{
        Tfm       = 'net9.0'
        TargetAbi = $TargetAbi
        ZipSuffix = ''
    },
    @{
        Tfm       = 'net10.0'
        TargetAbi = $TargetAbiJellyfin12
        ZipSuffix = '-jf12'
    }
)

Write-Host "Building version $Version ($Configuration) for Jellyfin 10.10+ and 12.x..."
Push-Location $RepositoryRoot
try {
    dotnet build --configuration $Configuration "-p:Version=$Version" ./src
}
finally {
    Pop-Location
}

New-Item -ItemType Directory -Force -Path $distDir | Out-Null

$zipCmd = Get-Command zip -ErrorAction SilentlyContinue
$results = @()

foreach ($target in $buildTargets) {
    $pluginDll = Join-Path $srcRoot "Jellyfin.Plugin.Kinopoisk/bin/$Configuration/$($target.Tfm)/Jellyfin.Plugin.Kinopoisk.dll"
    $apiDll = Join-Path $srcRoot "KinopoiskUnofficialInfo.ApiClient/bin/$Configuration/$($target.Tfm)/KinopoiskUnofficialInfo.ApiClient.dll"

    if (-not (Test-Path -LiteralPath $pluginDll)) {
        throw "Plugin DLL not found: $pluginDll"
    }
    if (-not (Test-Path -LiteralPath $apiDll)) {
        throw "ApiClient DLL not found: $apiDll"
    }

    $zipName = "jellyfin-plugin-kinopoisk_${Version}$($target.ZipSuffix).zip"
    $zipPath = Join-Path $distDir $zipName

    if (Test-Path -LiteralPath $zipPath) {
        Remove-Item -LiteralPath $zipPath -Force
    }

    if ($zipCmd) {
        & zip --junk-paths $zipPath $pluginDll $apiDll | Out-Null
    }
    else {
        $staging = Join-Path ([System.IO.Path]::GetTempPath()) "kinopoisk-plugin-$([guid]::NewGuid().ToString('N'))"
        New-Item -ItemType Directory -Path $staging | Out-Null
        try {
            Copy-Item -LiteralPath $pluginDll -Destination $staging
            Copy-Item -LiteralPath $apiDll -Destination $staging
            Compress-Archive -Path (Join-Path $staging '*') -DestinationPath $zipPath -CompressionLevel Optimal
        }
        finally {
            Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction SilentlyContinue
        }
    }

    $hash = (Get-FileHash -LiteralPath $zipPath -Algorithm MD5).Hash.ToLower()
    Write-Host "Package ($($target.Tfm)): $zipPath"
    Write-Host "MD5: $hash"

    if ($UpdateManifest) {
        $entrySourceUrl = $SourceUrl
        if (-not $entrySourceUrl) {
            $entrySourceUrl = "https://github.com/$Repository/releases/download/v$Version/$zipName"
        }
        elseif ($target.ZipSuffix -ne '') {
            $entrySourceUrl = "https://github.com/$Repository/releases/download/v$Version/$zipName"
        }

        Update-JellyfinPluginManifest `
            -ManifestPath $manifestPath `
            -Version $Version `
            -Checksum $hash `
            -Changelog $Changelog `
            -TargetAbi $target.TargetAbi `
            -SourceUrl $entrySourceUrl

        Write-Host "Manifest: $($target.TargetAbi) -> $zipName"
    }

    $results += [pscustomobject]@{
        Tfm       = $target.Tfm
        TargetAbi = $target.TargetAbi
        Version   = $Version
        ZipPath   = $zipPath
        Checksum  = $hash
    }
}

$results
}
finally {
    if (-not $NoPause) {
        Read-Host 'Нажмите Enter для выхода'
    }
}