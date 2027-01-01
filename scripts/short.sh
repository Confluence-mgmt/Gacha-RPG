# shellcheck shell=bash
# Shared by the scripts that show what a run said (T-256). What an agent reads stays in its conversation and is paid for again at every step,
# so a green run says one line and a red one its failures. The whole log is always in a file that is named.

# log_file <name>: a place for a whole log. The same run from the same folder writes over its old one, so they do not pile up.
log_file() {
  local dir
  dir="${TMPDIR:-/tmp}/check-logs-$(id -u)/$(pwd | cksum | cut -d' ' -f1)"
  mkdir -p "$dir"
  printf '%s/%s-%s.log\n' "$dir" "$(printf '%s' "$1" | tr -c 'A-Za-z0-9' '-' | tail -c 60)" "$(printf '%s' "$1" | cksum | cut -d' ' -f1)"
}
# short_green <pattern> <file> <name>: the line that proves that tests ran, and whatever was left out.
short_green() {
  echo "ok: $3: $(grep -E "$1" "$2" | tail -n 1 | sed 's/^ *//' | cut -c1-200)"
  grep -iE '^ *Failed [^:]|^ +Skipped [^:]|skipped=[1-9]|Skipped: +[1-9]|left out' "$2" | head -n 10 || true
  echo "  all of it: $2"
}
# short_red <file>: the lines that name a fault with what stands below them, then the end, which shows a fault of an unknown kind.
short_red() {
  local lines
  lines=$(grep -vE '^ +Passed [^:]' "$1" || true)
  if [ "$(wc -l <<< "$lines")" -gt 70 ]; then
    grep -E -A 9 '^ *(Failed|FAILED) [^:]|^(FAIL|ERROR): |error [A-Z]+[0-9]+:|^ *problem: |Traceback|[Uu]nhandled exception|test running when the crash' <<< "$lines" | head -n 50 || true
    echo "  [...] the end:"
    tail -n 20 <<< "$lines"
  else echo "$lines"; fi
  echo "  all of it: $1"
}
