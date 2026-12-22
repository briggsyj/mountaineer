#!/usr/bin/env bash
# Prints the version from the VERSION file, the single source of truth for every language's
# packages.
set -euo pipefail

file=${1:-VERSION}
version=$(tr -d '[:space:]' < "$file")
if [ -z "$version" ]; then
  echo "::error::$file is empty" >&2
  exit 1
fi
echo "$version"
