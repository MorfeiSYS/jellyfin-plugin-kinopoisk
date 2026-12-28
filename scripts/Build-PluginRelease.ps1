#!/usr/bin/env pwsh
[CmdletBinding()]
param(
    [string]$Version,
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [string]$TargetAbi = '10.10.0',
    [string]$TargetAbiJellyfin12 = '12.0.0.0',
    [switch]$SkipManifestUpdate,
    [switch]$SyncChecksumsFromRelease,
    [switch]$VerifyPublishedRelease,
    [switch]$SkipBuild,
    [string]$SourceUrl,
    [string]$Changelog,
    [string]$Repository = 'MorfeiSYS/jellyfin-plugin-kinopoisk',
    [string]$PluginOwner = 'LinFor & skrashevich & Morfei_SYS',
    [string]$ReleaseTag,
    [string]$RepositoryRoot = $(Resolve-Path (Join-Path $PSScriptRoot '..')),
    [switch]$NoPause
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

. (Join-Path $PSScriptRoot 'lib/Manifest.ps1')

function Invoke-ManifestChecksumMaintenance {
    param(
        [string]$ManifestPath,
        [string]$PluginVersion,
        [string]$DistDir,
        [switch]$DoSyncFromRelease,
        [switch]$DoVerifyPublished
    )

    if ($DoSyncFromRelease) {
        Write-Host 'Syncing manifest checksums from published release URLs...'
        Sync-ManifestChecksumsFromSourceUrls -ManifestPath $ManifestPath -PluginVersion $PluginVersion
    }

    if ($DoVerifyPublished) {
        Write-Host 'Verifying manifest checksums against published release URLs...'
        $ok = Test-ManifestChecksumsAgainstSourceUrls -ManifestPath $ManifestPath -PluginVersion $PluginVersion
        if (-not $ok) {
            throw @"
Checksum mismatch: manifest does not match files at sourceUrl.
1) Upload the zip files from '$DistDir' to GitHub Release, then run:
   pwsh -File scripts/Build-PluginRelease.ps1 -SkipBuild -SyncChecksumsFromRelease -Version $PluginVersion -NoPause
2) Or run: pwsh -File scripts/Sync-ManifestChecksums.ps1 -PluginVersion $PluginVersion
Then push dist/manifest.json to branch dev and refresh the plugin catalog in Jellyfin.
"@
        }
    }
    elseif (-not $DoSyncFromRelease) {
        Write-Host 'Tip: after uploading zips to GitHub, sync remote MD5 with:'
        Write-Host "  pwsh -File scripts/Build-PluginRelease.ps1 -SkipBuild -SyncChecksumsFromRelease -Version $PluginVersion -NoPause"
    }
}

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

if ([string]::IsNullOrWhiteSpace($ReleaseTag)) {
    $ReleaseTag = Get-DefaultGitHubReleaseTag -Version $Version
}

if ($SkipBuild) {
    if (-not $SyncChecksumsFromRelease) {
        throw '-SkipBuild requires -SyncChecksumsFromRelease (manifest-only sync from GitHub).'
    }
    Invoke-ManifestChecksumMaintenance `
        -ManifestPath $manifestPath `
        -PluginVersion $Version `
        -DistDir $distDir `
        -DoSyncFromRelease `
        -DoVerifyPublished:$VerifyPublishedRelease
    return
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
$manifestEntries = [System.Collections.Generic.List[object]]::new()
$releaseTimestamp = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')

foreach ($target in $buildTargets) {
    $pluginDll = Join-Path $srcRoot "Jellyfin.Plugin.Kinopoisk/bin/$Configuration/$($target.Tfm)/Jellyfin.Plugin.Kinopoisk.dll"
    $apiDll = Join-Path $srcRoot "KinopoiskUnofficialInfo.ApiClient/bin/$Configuration/$($target.Tfm)/KinopoiskUnofficialInfo.ApiClient.dll"

    if (-not (Test-Path -LiteralPath $pluginDll)) {
        throw "Plugin DLL not found: $pluginDll"
    }
    if (-not (Test-Path -LiteralPath $apiDll)) {
        throw "ApiClient DLL not found: $apiDll"
    }

    $zipName = Get-KinopoiskPluginZipFileName -Version $Version -ZipSuffix $target.ZipSuffix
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

    if (-not $SkipManifestUpdate) {
        $entrySourceUrl = Get-GitHubReleaseDownloadUrl -Repository $Repository -ReleaseTag $ReleaseTag -ZipFileName $zipName
        if ($SourceUrl -and $target.ZipSuffix -eq '' -and $buildTargets.Count -eq 1) {
            $entrySourceUrl = $SourceUrl
        }

        $manifestEntries.Add([ordered]@{
            version   = $Version
            checksum  = $hash
            changelog = $Changelog
            targetAbi = $target.TargetAbi
            sourceUrl = $entrySourceUrl
            timestamp = $releaseTimestamp
        })
    }

    $results += [pscustomobject]@{
        Tfm       = $target.Tfm
        TargetAbi = $target.TargetAbi
        Version   = $Version
        ZipPath   = $zipPath
        Checksum  = $hash
    }
}

if (-not $SkipManifestUpdate -and $manifestEntries.Count -gt 0) {
    Update-JellyfinPluginManifestRelease `
        -ManifestPath $manifestPath `
        -Version $Version `
        -Entries @($manifestEntries) `
        -Owner $PluginOwner

    Update-ManifestChecksumsFromLocalZips `
        -ManifestPath $manifestPath `
        -PluginVersion $Version `
        -DistDir $distDir

    foreach ($entry in ($manifestEntries | Sort-Object { [System.Version]::Parse($_.targetAbi) } -Descending)) {
        $suffix = if ($entry.targetAbi.StartsWith('12.')) { '-jf12' } else { '' }
        $zip = Get-KinopoiskPluginZipFileName -Version $Version -ZipSuffix $suffix
        Write-Host "Manifest: targetAbi $($entry.targetAbi) -> $zip"
    }

    Invoke-ManifestChecksumMaintenance `
        -ManifestPath $manifestPath `
        -PluginVersion $Version `
        -DistDir $distDir `
        -DoSyncFromRelease:$SyncChecksumsFromRelease `
        -DoVerifyPublished:$VerifyPublishedRelease
}

$results
}
finally {
    if (-not $NoPause) {
        Read-Host 'Нажмите Enter для выхода'
    }
}