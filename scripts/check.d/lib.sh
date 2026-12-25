# shellcheck shell=bash
# Shared by the steps in this folder. ran <pattern> <command...>: must succeed AND show the pattern in its output,
# because tests that never started also look green. Use it once for each folder of tests.
export PATH="${DOTNET_ROOT:-$HOME/.dotnet}:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
ran() {
  local want=$1 log code=0; shift
  log=$(mktemp)
  "$@" > "$log" 2>&1 || code=$?
  cat "$log"
  if [ $code = 0 ] && ! grep -qE "$want" "$log"; then echo "check: it ended well, but no test ran: $*"; code=1; fi
  rm -f "$log"
  [ $code = 0 ] || { echo "check: FAILED ($*)"; exit 1; }
}
