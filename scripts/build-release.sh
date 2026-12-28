#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
exec pwsh -NoProfile -File "$ROOT/scripts/Build-PluginRelease.ps1" -RepositoryRoot "$ROOT" "$@"