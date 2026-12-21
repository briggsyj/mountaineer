#!/usr/bin/env bash
# Checks that a version is SemVer 2.0 and, for a stable version, that its release notes exist.
# Usage: check-version.sh [version]. Without an argument, reads Directory.Build.props.
set -euo pipefail

version=${1:-$(bash "$(dirname "$0")/read-version.sh")}

# MAJOR.MINOR.PATCH with an optional pre-release suffix; build metadata (+...) is not used.
semver='^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(-[0-9A-Za-z-]+(\.[0-9A-Za-z-]+)*)?$'
if ! [[ "$version" =~ $semver ]]; then
  echo "::error::Version '$version' is not SemVer (expected 1.2.3 or 1.2.3-rc.1)"
  exit 1
fi

notes="docs/releases/v$version.md"
if [[ "$version" == *-* ]]; then
  echo "Version $version is a pre-release."
  [ -f "$notes" ] || echo "No $notes; the release will use generated notes."
elif [ -f "$notes" ]; then
  echo "Version $version is a stable release with notes in $notes."
else
  echo "::error::Stable version $version needs release notes in $notes"
  exit 1
fi
