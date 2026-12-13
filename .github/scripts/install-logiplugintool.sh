#!/usr/bin/env bash
# Install LogiPluginTool as a global .NET tool, but only after checking the
# package against a SHA-512 committed here. A global tool is outside
# packages.lock.json, and `dotnet tool install` checks no hash of its own, so
# without this a replaced package on nuget.org would build the release.
#
# To move to a new version, update both values. Get the hash with:
#   curl -fsSL https://api.nuget.org/v3-flatcontainer/logiplugintool/<v>/logiplugintool.<v>.nupkg | shasum -a 512
# and compare it with the packageHash nuget.org lists for that version.
set -euo pipefail

version=6.4.2.3599
sha512=f4fbacb176d2e0517c465f4f62eab646463520890bd1bf23ab55991b1c336d0b3f58cb0cf350c2b62e5e58cdb3bbf66d09d0649503650cedb1c19cba2683ce3d

dir=$(mktemp -d)
trap 'rm -rf "$dir"' EXIT
nupkg="$dir/logiplugintool.$version.nupkg"

curl -fsSL --retry 3 -o "$nupkg" \
  "https://api.nuget.org/v3-flatcontainer/logiplugintool/$version/logiplugintool.$version.nupkg"

if command -v sha512sum >/dev/null; then
  actual=$(sha512sum "$nupkg" | cut -d' ' -f1)
else
  actual=$(shasum -a 512 "$nupkg" | cut -d' ' -f1)
fi
if [ "$actual" != "$sha512" ]; then
  echo "LogiPluginTool $version: SHA-512 mismatch" >&2
  echo "  expected $sha512" >&2
  echo "  actual   $actual" >&2
  exit 1
fi

# --source replaces every feed, so only the checked file can be installed.
dotnet tool install --global LogiPluginTool --version "$version" --source "$dir"
