#!/usr/bin/env bash
# Checks that each package declares LGPL-3.0-only, ships net8.0 and net10.0 assets, includes its
# readme, and has a matching symbol package.
set -euo pipefail

status=0
for package in "$@"; do
  echo "Checking $package"
  nuspec=$(unzip -p "$package" '*.nuspec')
  if ! grep -q '<license type="expression">LGPL-3.0-only</license>' <<<"$nuspec"; then
    echo "::error::$package does not declare LGPL-3.0-only"
    status=1
  fi
  files=$(unzip -Z1 "$package")
  for tfm in net8.0 net10.0; do
    if ! grep -q "^lib/$tfm/.*\.dll$" <<<"$files"; then
      echo "::error::$package has no lib/$tfm assets"
      status=1
    fi
  done
  if ! grep -q '<readme>README.md</readme>' <<<"$nuspec" || ! grep -qx 'README.md' <<<"$files"; then
    echo "::error::$package does not include README.md"
    status=1
  fi
  if [ ! -f "${package%.nupkg}.snupkg" ]; then
    echo "::error::$package has no matching .snupkg"
    status=1
  fi
done
exit $status
