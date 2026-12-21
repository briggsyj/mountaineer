#!/usr/bin/env bash
# Prints the package version from Directory.Build.props, the single source of truth for releases.
set -euo pipefail

version=$(grep -oP '(?<=<Version>)[^<]+' "${1:-Directory.Build.props}" | head -n 1)
if [ -z "$version" ]; then
  echo "::error::No <Version> in Directory.Build.props" >&2
  exit 1
fi
echo "$version"
