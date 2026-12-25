#!/usr/bin/env bash
# A throwaway Postgres 16 for the tests. It listens on no network port at all, only on a socket in its own folder, so
# nothing can clash with it and nobody else can reach it. Prints "READY <folder>", then runs until its input closes.
# That also happens when the test program is killed, so the server and its folder never stay behind.
set -euo pipefail
umask 077

as=()
if [ "$(id -u)" = 0 ]; then as=(runuser -u postgres --); fi # Postgres refuses to run as root

bin=""
for dir in "${PG_BIN:-}" /usr/lib/postgresql/16/bin /usr/pgsql-16/bin /opt/homebrew/opt/postgresql@16/bin \
  /usr/local/opt/postgresql@16/bin "$(dirname "$(command -v postgres || echo /none/postgres)")"; do
  if [ -x "$dir/initdb" ] && "$dir/postgres" --version | grep -q ' 16\.'; then bin=$dir; break; fi
done
[ -n "$bin" ] || { echo "Postgres 16 was not found. Set PG_BIN to the folder with initdb." >&2; exit 1; }

# /tmp and not TMPDIR: the postgres user must be able to go in, and the name of a socket may have 107 characters at most.
home=$(mktemp -d /tmp/game-server-tests-XXXXXX)
clean() {
  trap '' INT TERM HUP
  cd /
  if [ -f "$home/data/postmaster.pid" ]; then
    "${as[@]}" "$bin/pg_ctl" stop -D "$home/data" -m immediate -w -t 20 > /dev/null 2>&1 || true
  fi
  rm -rf -- "$home"
}
trap clean EXIT
trap 'exit 1' INT TERM HUP
if [ "$(id -u)" = 0 ]; then chown postgres "$home"; fi
cd "$home"

"${as[@]}" "$bin/initdb" -D "$home/data" -U game --auth=trust --no-sync -E UTF8 --locale=C > "$home/initdb.log" 2>&1 \
  || { cat "$home/initdb.log" >&2; exit 1; }
"${as[@]}" "$bin/pg_ctl" start -D "$home/data" -w -t 60 -l "$home/data/server.log" \
  -o "-c listen_addresses='' -c unix_socket_directories='$home' -c fsync=off -c max_connections=200" > /dev/null 2>&1 \
  || { cat "$home/data/server.log" >&2; exit 1; }
echo "READY $home"
while read -r _; do :; done # not "cat": a signal would have to wait for it
