#!/usr/bin/env bash
# Checks or updates NuGet packages with dotnet-outdated without moving to the next .NET version.
#
# Packages versioned with .NET (listed in DOTNET_TIED) stay on their current major version.
# Every other package may move to its latest stable version.
#
# Usage:
#   scripts/update-packages.sh          # preview only
#   scripts/update-packages.sh --apply  # update the .csproj files
#
# Requires: dotnet tool install -g dotnet-outdated-tool

set -euo pipefail

# Packages whose major version follows .NET (a name prefix is enough).
DOTNET_TIED=(
	Microsoft.EntityFrameworkCore
	System.Management
	Serilog.AspNetCore
)

SOLUTION="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)/GrinVideoEncoder.sln"

# Global tools live here; it is not always on PATH.
export PATH="$PATH:$HOME/.dotnet/tools"

APPLY=()
case "${1:-}" in
	"") ;;
	--apply) APPLY=(-u) ;;
	*) echo "Usage: $0 [--apply]" >&2; exit 1 ;;
esac

INCLUDE=()
EXCLUDE=()
for package in "${DOTNET_TIED[@]}"; do
	INCLUDE+=(-inc "$package")
	EXCLUDE+=(-exc "$package")
done

echo "=== .NET-tied packages (major version locked) ==="
dotnet outdated "$SOLUTION" -vl Major "${INCLUDE[@]}" "${APPLY[@]}"

echo
echo "=== Other packages (any newer version) ==="
dotnet outdated "$SOLUTION" "${EXCLUDE[@]}" "${APPLY[@]}"

if [[ ${#APPLY[@]} -gt 0 ]]; then
	echo
	echo "Done. Review with 'git diff' and run 'dotnet test Tests/Tests.csproj' before committing."
fi
