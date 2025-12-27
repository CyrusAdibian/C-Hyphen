#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
ARTIFACTS="$ROOT/artifacts"
PROJECT="$ROOT/C Hyphen.csproj"

mkdir -p "$ARTIFACTS"

echo "Packing C-Hyphen CLI as .NET tool..."
dotnet pack "$PROJECT" -c Release -o "$ARTIFACTS"

echo "Done. Packages are in: $ARTIFACTS"
echo "Install globally with:"
echo "  dotnet tool install --global c-hyphen --add-source \"$ARTIFACTS\""
