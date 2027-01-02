# shellcheck shell=bash
# Shared by the steps in this folder. ran <pattern> <command...>: must succeed AND show the pattern in its output,
# because tests that never started also look green. Use it once for each folder of tests. What it shows: scripts/short.sh.
. scripts/short.sh
export PATH="${DOTNET_ROOT:-$HOME/.dotnet}:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
ran() {
  local want=$1 log code=0; shift
  local name=${RUN_NAME:-$*} # "timed" gives one without its temp folder, or each run would leave a new file
  log=$(log_file "$name")
  "$@" > "$log" 2>&1 || code=$?
  if [ $code = 0 ] && ! grep -qE "$want" "$log"; then echo "check: it ended well, but no test ran: $*"; code=1; fi
  if [ $code = 0 ] && [ -n "${GITHUB_ACTIONS:-}" ] && ! none_skipped "$log"; then code=1; fi
  if [ -n "${GITHUB_ACTIONS:-}" ]; then cat "$log" # its machine and the file are gone afterwards, so there the whole log is what it prints
  elif [ $code = 0 ]; then short_green "$want" "$log" "$(cut -c1-100 <<< "$name")"
  else short_red "$log"; fi
  [ $code = 0 ] || { echo "check: FAILED ($*)"; exit 1; }
}
# none_skipped <log>: is there no test that was skipped, but for those on the list with their reasons? On GitHub a skipped one is red (T-268): 20 of them
# looked green for days, because nobody reads the log of a green part. NUnit's Inconclusive, Assume and Warn are written as "Skipped" too.
# A line of the list counts only whole and as the beginning of the test's own words: one letter would fit everything.
none_skipped() {
  local names unknown count allowed
  names=$(grep -E '^ +Skipped [^:]|\.\.\. skipped ' "$1" || true)
  allowed=$(sed -nE "s/^(SKIPPED ON PURPOSE: .{10,}) # .{20,}$/skipped '\1\nskipped \"\1/p" scripts/check.d/skipped.txt)
  unknown=$names
  [ -z "$allowed" ] || unknown=$(grep -vF -- "$allowed" <<< "$names" || true)
  if [ -n "$unknown" ]; then
    echo "check: skipped, and not on the list with a reason (scripts/check.d/skipped.txt):"; sed 's/^ */  /' <<< "$unknown"
    echo "  What to do: does it need pictures of Git LFS? Name its class in scripts/check.d/50-client.sh, in the list that runs in the part pictures, and its pictures in scripts/check.d/pictures.sh if they are not there. Else give it what it needs."; return 1
  fi
  if grep -qE 'expected failures=[1-9]|\.\.\. expected failure$' "$1"; then echo "check: a test that is expected to fail proves nothing. Repair what it tests, or take the mark off"; return 1; fi
  # Some ways to run tests say only how many.
  count=$(grep -oE 'Skipped: +[0-9]+|skipped=[0-9]+' "$1" | grep -oE '[0-9]+' | awk '{ n += $1 } END { print n + 0 }' || true)
  if [ "$count" -gt "$(grep -c . <<< "$names" || true)" ]; then echo "check: $count tests were skipped, and the log does not name them all. Nobody can say why"; return 1; fi
}
# timed <command...>: "ran" for one "dotnet test", and then which test classes took longest. The parts of the check are cut by that.
# When no test begins or ends for so long, one hangs: the run ends, is red and says "The test running when the crash occurred" with its name.
# GitHub stops a whole part after 15 minutes, a slow one too, and then all that "ran" keeps until the end is lost. So "beats" says each minute
# which test was the last. A whole part takes 3 to 7 minutes.
timed() {
  local trx beat code=0; trx=$(mktemp -d)
  beats "$trx/said" & beat=$!
  (RUN_NAME="$*"; ran '^ +Passed: +[1-9]' says "$trx/said" "$@" --logger 'console;verbosity=normal' --logger "trx;LogFileName=$trx/run.trx" --results-directory "$trx" --blame-hang --blame-hang-timeout "${HANG_AFTER:-5min}" --blame-hang-dump-type none) || code=1
  kill "$beat" 2> /dev/null || true; wait "$beat" 2> /dev/null || true
  [ $code = 1 ] || python3 -I scripts/slowest.py "$trx/run.trx" "$([ -n "${GITHUB_ACTIONS:-}" ] && echo 40 || echo 3)" || true # only to read: it decides nothing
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
