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
# GitHub stops a whole part after 15 minutes, a slow one too, and then all that "ran" keeps until the end is lost. So "beats" says each minute
# which test was the last. A whole part takes 3 to 7 minutes.
timed() {
  local trx beat code=0; trx=$(mktemp -d)
  beats "$trx/said" & beat=$!
  (ran '^ +Passed: +[1-9]' says "$trx/said" "$@" --logger 'console;verbosity=normal' --logger "trx;LogFileName=$trx/run.trx" --results-directory "$trx" --blame-hang --blame-hang-timeout "${HANG_AFTER:-5min}" --blame-hang-dump-type none) || code=1
  kill "$beat" 2> /dev/null || true; wait "$beat" 2> /dev/null || true
  [ $code = 1 ] || python3 -I scripts/slowest.py "$trx/run.trx" 40 || true # only to read: it decides nothing
  rm -rf "$trx"
  return $code
}
# says <file> <command...>: keeps all it says in the file, and in the end shows it without the line that each green test has.
says() {
  local file=$1 code=0; shift
  "$@" > "$file" 2>&1 || code=$?
  grep -vE '^ +Passed [^:]' "$file" || true
  return $code
}
beats() {
  local one
  while sleep "${BEAT:-60}" > /dev/null 2>&1; do
    one=$(grep -E '^ +(Passed|Failed) [^:]' "$1" 2> /dev/null | sed 's/^ *//' | cut -c1-300) || continue
    echo "check: $(date -u +%H:%M:%S) $(wc -l <<< "$one") tests so far, the last: $(tail -n 1 <<< "$one")"
  done
}
