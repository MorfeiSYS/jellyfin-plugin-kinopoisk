#!/usr/bin/env pwsh
# Сверяет MD5 в dist/manifest.json с файлами по sourceUrl (по умолчанию — первая версия в manifest).
[CmdletBinding()]
param(
    [string]$ManifestPath = $(Join-Path $PSScriptRoot '..\dist\manifest.json'),
    [string]$PluginVersion,
    [int]$MaxEntries = 4
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

. (Join-Path $PSScriptRoot 'lib/Manifest.ps1')

$ok = Test-ManifestChecksumsAgainstSourceUrls -ManifestPath $ManifestPath -PluginVersion $PluginVersion
if (-not $ok) { exit 1 }