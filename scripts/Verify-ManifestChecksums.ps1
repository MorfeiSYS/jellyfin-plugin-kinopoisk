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

$root = @(Get-Content -LiteralPath $ManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json -Depth 50)
$entries = @($root[0].versions)
if ($PluginVersion) {
    $entries = @($entries | Where-Object { $_.version -eq $PluginVersion })
}
$entries = $entries | Select-Object -First $MaxEntries

$failed = $false
foreach ($entry in $entries) {
    $url = $entry.sourceUrl
    $expected = $entry.checksum.ToLower()
    $tmp = Join-Path $env:TEMP "kinopoisk-verify-$([guid]::NewGuid().ToString('N')).zip"
    try {
        Invoke-WebRequest -Uri $url -OutFile $tmp -UseBasicParsing
        $actual = (Get-FileHash -LiteralPath $tmp -Algorithm MD5).Hash.ToLower()
        if ($actual -ne $expected) {
            Write-Host "FAIL v$($entry.version) targetAbi $($entry.targetAbi)" -ForegroundColor Red
            Write-Host "  expected: $expected"
            Write-Host "  actual:   $actual"
            Write-Host "  url:      $url"
            $failed = $true
        }
        else {
            Write-Host "OK v$($entry.version) targetAbi $($entry.targetAbi) $actual"
        }
    }
    finally {
        Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
    }
}

if ($failed) { exit 1 }