#!/usr/bin/env bash
# Puts Unity's own editor on a GitHub machine: straight from Unity's server, checked against Unity's own checksum.
# It touches no login and no licence.
set -euo pipefail
cd "$(dirname "$0")"
. ./versions.sh

# fetch <address> <md5 in base64> <command that reads the file from its input...>
# The server sometimes ends a transfer in the middle: run 52049587418. One that stands still for a minute ends too. All of it begins again then,
# three times at most, and overwrites what is there. Never curl's own --retry: after a transfer that stood still it begins again into the same pipe,
# and what was unpacked already comes twice. A normal one takes about a minute.
fetch() {
  local url=$1 want=$2 sum said got ended try; shift 2
  said=$(mktemp)
  for try in 1 2 3; do
    sum=$(mktemp) ended=(0 0 0)
    curl -fsSL --speed-limit 1000 --speed-time 60 -w "%output{$said}%{http_code}" "$url" | tee >(openssl md5 -binary | base64 > "$sum") | "$@" || ended=("${PIPESTATUS[@]}")
    [ "${ended[0]}" != 0 ] || break
    rm -f "$sum"
    echo "install-unity: the transfer failed, curl ended with ${ended[0]}: $url"
    # 22: the server refuses it, for good or because it is busy now. 23: nobody takes it, so unpacking failed first.
    case ${ended[0]} in 22) grep -qE '^(408|429|5..)$' "$said" || exit 1;; 23) exit 1;; esac
    [ "$try" != 3 ] || exit 1
    echo "install-unity: once more from the beginning"; sleep 5
  done
  [ "${ended[1]}${ended[2]}" = 00 ] || { echo "install-unity: could not unpack $url"; exit 1; }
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
