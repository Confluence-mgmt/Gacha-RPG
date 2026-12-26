#!/usr/bin/env bash
# Puts Unity's own editor on a GitHub machine: straight from Unity's server, checked against Unity's own checksum.
# It touches no login and no licence.
set -euo pipefail
cd "$(dirname "$0")"
. ./versions.sh

# fetch <address> <md5 in base64> <command that reads the file from its input...>
fetch() {
  local url=$1 want=$2 sum got; shift 2
  sum=$(mktemp)
  curl -fsSL --retry 3 "$url" | tee >(openssl md5 -binary | base64 > "$sum") | "$@"
  for _ in $(seq 20); do [ -s "$sum" ] && break; sleep 0.5; done
  got=$(cat "$sum"); rm -f "$sum"
  [ "$got" = "$want" ] || { echo "install-unity: wrong checksum for $url: $got"; exit 1; }
  echo "install-unity: checksum ok: $url"
}

mkdir -p "$UNITY_ROOT"
# Unity packs it in blocks of 24 MB that say their size, so xz unpacks as many at once as there are processors.
fetch "$UNITY_BASE/$UNITY_EDITOR_FILE" "$UNITY_EDITOR_MD5" tar -I "xz -T0" -x --no-same-owner -C "$UNITY_ROOT"
missing=$(ldd "$UNITY_ROOT/Editor/Unity" | grep 'not found' || true)
[ -z "$missing" ] || { echo "install-unity: system libraries are missing:"; echo "$missing"; }
df -h / | tail -1
