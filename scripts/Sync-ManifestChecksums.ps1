#!/usr/bin/env pwsh
# После перезаливки zip в GitHub Release — обновить MD5 в manifest по sourceUrl.
[CmdletBinding(DefaultParameterSetName = 'Version')]
param(
    [Parameter(Mandatory = $true, ParameterSetName = 'Version')]
    [string]$PluginVersion,
    [string]$ManifestPath = $(Join-Path $PSScriptRoot '..\dist\manifest.json'),
    [Parameter(ParameterSetName = 'All')]
    [switch]$AllVersions
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

. (Join-Path $PSScriptRoot 'lib/Manifest.ps1')

if ($AllVersions) {
    Sync-ManifestChecksumsFromSourceUrls -ManifestPath $ManifestPath -AllVersions
}
else {
    Sync-ManifestChecksumsFromSourceUrls -ManifestPath $ManifestPath -PluginVersion $PluginVersion
}
Write-Host 'Manifest checksums synced. Commit and push dist/manifest.json to dev, then refresh Jellyfin plugin catalog.'