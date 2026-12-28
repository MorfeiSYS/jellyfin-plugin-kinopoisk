function Get-VersionFromChangelog {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ChangelogPath
    )

    if (-not (Test-Path -LiteralPath $ChangelogPath)) {
        throw "CHANGELOG not found: $ChangelogPath"
    }

    foreach ($line in Get-Content -LiteralPath $ChangelogPath) {
        if ($line -match '^## \[([^\]]+)\]') {
            $version = $Matches[1].Trim()
            if ($version -ieq 'Unreleased') {
                continue
            }
            return $version
        }
    }

    throw 'No release version found in CHANGELOG.md'
}

function Get-ChangelogSection {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ChangelogPath,
        [Parameter(Mandatory = $true)]
        [string]$Version
    )

    if (-not (Test-Path -LiteralPath $ChangelogPath)) {
        return 'New release'
    }

    $lines = Get-Content -LiteralPath $ChangelogPath
    $header = "## [$Version]"
    $start = -1
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -eq $header) {
            $start = $i + 1
            break
        }
    }

    if ($start -lt 0) {
        return 'New release'
    }

    $sectionLines = [System.Collections.Generic.List[string]]::new()
    for ($i = $start; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -match '^## \[') {
            break
        }
        $sectionLines.Add($lines[$i])
    }

    $text = ($sectionLines -join "`n").Trim()
    if ([string]::IsNullOrWhiteSpace($text)) {
        return 'New release'
    }

    return $text
}

function Get-DefaultGitHubReleaseTag {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Version
    )

    if ($Version -match '^(\d+\.\d+\.\d+)\.0$') {
        return $Matches[1]
    }

    return "v$Version"
}

function Get-GitHubReleaseDownloadUrl {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Repository,
        [Parameter(Mandatory = $true)]
        [string]$ReleaseTag,
        [Parameter(Mandatory = $true)]
        [string]$ZipFileName
    )

    return "https://github.com/$Repository/releases/download/$ReleaseTag/$ZipFileName"
}

function Get-KinopoiskPluginZipFileName {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Version,
        [string]$ZipSuffix = ''
    )
    return "jellyfin-plugin-kinopoisk_${Version}${ZipSuffix}.zip"
}

function Update-JellyfinPluginManifest {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ManifestPath,
        [Parameter(Mandatory = $true)]
        [string]$Version,
        [Parameter(Mandatory = $true)]
        [string]$Checksum,
        [Parameter(Mandatory = $true)]
        [string]$Changelog,
        [Parameter(Mandatory = $true)]
        [string]$TargetAbi,
        [Parameter(Mandatory = $true)]
        [string]$SourceUrl,
        [string]$Timestamp = $(Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
    )

    $entry = [ordered]@{
        checksum  = $Checksum
        changelog = $Changelog
        targetAbi = $TargetAbi
        sourceUrl = $SourceUrl
        timestamp = $Timestamp
        version   = $Version
    }

    Update-JellyfinPluginManifestRelease `
        -ManifestPath $ManifestPath `
        -Version $Version `
        -Entries @($entry)
}

$script:DefaultPluginOwner = 'LinFor & skrashevich & Morfei_SYS'

function Update-JellyfinPluginManifestRelease {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ManifestPath,
        [Parameter(Mandatory = $true)]
        [string]$Version,
        [Parameter(Mandatory = $true)]
        [array]$Entries,
        [string]$Owner = $script:DefaultPluginOwner
    )

    if (-not (Test-Path -LiteralPath $ManifestPath)) {
        throw "Manifest not found: $ManifestPath"
    }

    if ($Entries.Count -lt 1) {
        throw 'At least one manifest entry required'
    }

    # Jellyfin 12+: same plugin version -> first compatible manifest row wins; list 12.x before 10.10.x.
    $sortedEntries = $Entries | Sort-Object {
        [System.Version]::Parse($_.targetAbi)
    } -Descending

    $root = @(Get-Content -LiteralPath $ManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json -Depth 50)
    if ($root.Count -lt 1) {
        throw 'Manifest root must be a non-empty array'
    }

    $plugin = $root[0]
    if (-not [string]::IsNullOrWhiteSpace($Owner)) {
        $plugin.owner = $Owner
    }
    $remaining = @($plugin.versions | Where-Object { $_.version -ne $Version })
    $plugin.versions = @($sortedEntries) + $remaining

    $body = $plugin | ConvertTo-Json -Depth 50
    "[$body]" | Set-Content -LiteralPath $ManifestPath -Encoding UTF8NoBOM -NoNewline
    Add-Content -LiteralPath $ManifestPath -Value '' -Encoding UTF8NoBOM
}

function Update-ManifestChecksumsFromLocalZips {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ManifestPath,
        [Parameter(Mandatory = $true)]
        [string]$PluginVersion,
        [Parameter(Mandatory = $true)]
        [string]$DistDir
    )

    if (-not (Test-Path -LiteralPath $ManifestPath)) {
        throw "Manifest not found: $ManifestPath"
    }
    if (-not (Test-Path -LiteralPath $DistDir)) {
        throw "Dist dir not found: $DistDir"
    }

    $root = @(Get-Content -LiteralPath $ManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json -Depth 50)
    if ($root.Count -lt 1) {
        throw 'Manifest root must be a non-empty array'
    }

    $plugin = $root[0]
    $timestamp = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
    $updated = 0

    foreach ($entry in @($plugin.versions)) {
        if ($entry.version -ne $PluginVersion) {
            continue
        }

        $url = [string]$entry.sourceUrl
        if ([string]::IsNullOrWhiteSpace($url)) {
            continue
        }

        $zipName = [System.IO.Path]::GetFileName(($url -split '\?')[0])
        $zipPath = Join-Path $DistDir $zipName
        if (-not (Test-Path -LiteralPath $zipPath)) {
            throw "Local zip not found for manifest entry: $zipPath"
        }

        $hash = (Get-FileHash -LiteralPath $zipPath -Algorithm MD5).Hash.ToLower()
        $entry.checksum = $hash
        $entry.timestamp = $timestamp
        Write-Host "local v$($entry.version) targetAbi $($entry.targetAbi) -> $hash ($zipName)"
        $updated++
    }

    if ($updated -lt 1) {
        throw "No manifest entries for version $PluginVersion"
    }

    $body = $plugin | ConvertTo-Json -Depth 50
    "[$body]" | Set-Content -LiteralPath $ManifestPath -Encoding UTF8NoBOM -NoNewline
    Add-Content -LiteralPath $ManifestPath -Value '' -Encoding UTF8NoBOM
}

function Test-ManifestChecksumsAgainstSourceUrls {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ManifestPath,
        [string]$PluginVersion
    )

    $root = @(Get-Content -LiteralPath $ManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json -Depth 50)
    $entries = @($root[0].versions)
    if ($PluginVersion) {
        $entries = @($entries | Where-Object { $_.version -eq $PluginVersion })
    }

    $failed = $false
    foreach ($entry in $entries) {
        $url = [string]$entry.sourceUrl
        $expected = [string]$entry.checksum
        if ([string]::IsNullOrWhiteSpace($url) -or [string]::IsNullOrWhiteSpace($expected)) {
            continue
        }

        $tmp = Join-Path $env:TEMP "kinopoisk-verify-$([guid]::NewGuid().ToString('N')).zip"
        try {
            Invoke-WebRequest -Uri $url -OutFile $tmp -UseBasicParsing
            $actual = (Get-FileHash -LiteralPath $tmp -Algorithm MD5).Hash.ToLower()
            if ($actual -ne $expected.ToLower()) {
                Write-Host "FAIL v$($entry.version) targetAbi $($entry.targetAbi): expected $expected actual $actual" -ForegroundColor Red
                Write-Host "  $url"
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

    return -not $failed
}

function Sync-ManifestChecksumsFromSourceUrls {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ManifestPath,
        [string]$PluginVersion,
        [switch]$AllVersions
    )

    if (-not (Test-Path -LiteralPath $ManifestPath)) {
        throw "Manifest not found: $ManifestPath"
    }

    $root = @(Get-Content -LiteralPath $ManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json -Depth 50)
    if ($root.Count -lt 1) {
        throw 'Manifest root must be a non-empty array'
    }

    $plugin = $root[0]
    $timestamp = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
    $updated = 0

    foreach ($entry in @($plugin.versions)) {
        if ($PluginVersion -and $entry.version -ne $PluginVersion) {
            continue
        }
        if (-not $AllVersions -and -not $PluginVersion) {
            throw 'Specify -PluginVersion or -AllVersions'
        }

        $url = [string]$entry.sourceUrl
        if ([string]::IsNullOrWhiteSpace($url)) {
            continue
        }

        $tmp = Join-Path $env:TEMP "kinopoisk-sync-$([guid]::NewGuid().ToString('N')).zip"
        try {
            Invoke-WebRequest -Uri $url -OutFile $tmp -UseBasicParsing
            $hash = (Get-FileHash -LiteralPath $tmp -Algorithm MD5).Hash.ToLower()
            $entry.checksum = $hash
            $entry.timestamp = $timestamp
            Write-Host "v$($entry.version) targetAbi $($entry.targetAbi) -> $hash"
            $updated++
        }
        finally {
            Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
        }
    }

    if ($updated -lt 1) {
        throw 'No manifest entries updated'
    }

    $body = $plugin | ConvertTo-Json -Depth 50
    "[$body]" | Set-Content -LiteralPath $ManifestPath -Encoding UTF8NoBOM -NoNewline
    Add-Content -LiteralPath $ManifestPath -Value '' -Encoding UTF8NoBOM
}