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
# timed <command...>: "ran" for one "dotnet test", and then which test classes took longest. The parts of the check are cut by that.
# When no test begins or ends for so long, one hangs: the run ends, is red and says "The test running when the crash occurred" with its name.
# GitHub would stop the whole part after 15 minutes, and then the log says nothing at all. A whole part takes 3 to 7 minutes.
timed() {
  local trx; trx=$(mktemp -d)
  (ran 'Passed! .*Passed: +[1-9]' "$@" --logger 'console;verbosity=minimal' --logger "trx;LogFileName=$trx/run.trx" --results-directory "$trx" --blame-hang --blame-hang-timeout "${HANG_AFTER:-5min}" --blame-hang-dump-type none) || { rm -rf "$trx"; return 1; }
  python3 -I scripts/slowest.py "$trx/run.trx" 40 || true # only to read: it decides nothing
  rm -rf "$trx"
}
