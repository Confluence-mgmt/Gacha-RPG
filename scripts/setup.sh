#!/usr/bin/env bash
# Tools a fresh machine lacks. Safe to run twice. Used by GitHub's machines and by cloud sessions.
# Only what every part of the check needs. A database comes with the steps that start one (scripts/check.d).
set -euo pipefail
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}"
if ! "$DOTNET_ROOT/dotnet" --list-sdks 2>/dev/null | grep -q '^10\.0\.4'; then
  # The sums are Microsoft's: https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json. A new version needs new ones.
  version=10.0.405
  case "$(uname -s)-$(uname -m)" in
    Linux-x86_64) kind=linux-x64 sum=04194d97c08e371b9a91fa0617ad23dc6b228d3f7c776201c01af1433d569f95f3f30c88c6617c3bbc70f54eb8b4c4333a8b02bdb3ec80fb684dce54e2a37da5 ;;
    Linux-aarch64) kind=linux-arm64 sum=edd11c67120c01ca567547f5eaf018fbff6dad7f3bf09b2528b81f4e52c99aec931be3a486552578b988937ef3fabf7a097e9d9fdc91473c79503ae3cee8d7bb ;;
    Darwin-arm64) kind=osx-arm64 sum=4930fde3d05c805ea811953d18fdad639dc5b06d865a24a5cbfa19552ec136b5cd30795d73c9cac5df4ec7e3f8c9236df154d2edb3ee3adbee0156f674cf4543 ;;
    Darwin-x86_64) kind=osx-x64 sum=7bfabbb3225bf94932bbc22e2bd736b4198c4411845de25e0f20c890acc018d3748932e243110a378d328e4fef46869e484d74078b180fbf596f5ded22db77e5 ;;
    *) echo "setup: no .NET $version is known here for $(uname -sm)" >&2; exit 1 ;;
  esac
  tmp=$(mktemp -d)
  # Ends a line that crawls, and tries again, as the fetch of the code in check.yml does.
  curl -fsSL --retry 3 --retry-all-errors --speed-limit 100000 --speed-time 30 -o "$tmp/sdk.tar.gz" \
    "https://builds.dotnet.microsoft.com/dotnet/Sdk/$version/dotnet-sdk-$version-$kind.tar.gz"
  if command -v sha512sum > /dev/null; then check=(sha512sum -c -); else check=(shasum -a 512 -c -); fi
  echo "$sum  $tmp/sdk.tar.gz" | "${check[@]}"
  mkdir -p "$DOTNET_ROOT"
  tar -xzf "$tmp/sdk.tar.gz" -C "$DOTNET_ROOT"
  rm -f "$tmp/sdk.tar.gz"
  "$DOTNET_ROOT/dotnet" --list-sdks
fi
if [ -n "${GITHUB_PATH:-}" ]; then echo "$DOTNET_ROOT" >> "$GITHUB_PATH"; fi
