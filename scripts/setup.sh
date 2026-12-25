#!/usr/bin/env bash
# Tools a fresh machine lacks. Safe to run twice. Used by GitHub's machines and by cloud sessions.
set -euo pipefail
export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}"
if ! "$DOTNET_ROOT/dotnet" --list-sdks 2>/dev/null | grep -q '^10\.0\.4'; then
  tmp=$(mktemp -d)
  curl -fsSL https://dot.net/v1/dotnet-install.sh -o "$tmp/dotnet-install.sh"
  bash "$tmp/dotnet-install.sh" --version 10.0.405 --install-dir "$DOTNET_ROOT"
fi
if [ -n "${GITHUB_PATH:-}" ]; then echo "$DOTNET_ROOT" >> "$GITHUB_PATH"; fi
