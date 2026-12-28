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

    if (-not (Test-Path -LiteralPath $ManifestPath)) {
        throw "Manifest not found: $ManifestPath"
    }

    $root = @(Get-Content -LiteralPath $ManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json -Depth 50)
    if ($root.Count -lt 1) {
        throw 'Manifest root must be a non-empty array'
    }

    $plugin = $root[0]
    $entry = [ordered]@{
        version   = $Version
        checksum  = $Checksum
        changelog = $Changelog
        targetAbi = $TargetAbi
        sourceUrl = $SourceUrl
        timestamp = $Timestamp
    }

    $plugin.versions = @($entry) + @($plugin.versions)

    $body = $plugin | ConvertTo-Json -Depth 50
    "[$body]" | Set-Content -LiteralPath $ManifestPath -Encoding UTF8NoBOM -NoNewline
    Add-Content -LiteralPath $ManifestPath -Value '' -Encoding UTF8NoBOM
}