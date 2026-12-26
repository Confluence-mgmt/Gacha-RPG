#!/usr/bin/env bash
# Where a Unity that hangs stands: client/ci/stacks.sh <process> <file with what it prints>
# For unity-tests.sh, which puts it through redact.py and ends Unity afterwards. From the harmless to the risky: the last steps can end
# Unity by themselves. No arguments of functions: they could hold anything.
set -uo pipefail
pid=$1 out=$2 here=$(cd "$(dirname "$0")" && pwd)
root() { if [ "$(id -u)" = 0 ]; then "$@"; else sudo -n "$@"; fi; }
if ! command -v gdb > /dev/null; then
  { root timeout 60 apt-get update -q; root timeout 120 apt-get install -y -q gdb; } > /dev/null 2>&1 || echo "stacks: gdb could not be installed"
fi
debug() {
  root timeout -k 5 "$1" gdb -nx -batch -iex 'set debuginfod enabled off' -iex 'set auto-load off' -iex 'set pagination off' -iex 'set width 0' \
    -iex 'set print frame-arguments none' -iex 'set print entry-values no' -p "$pid" "${@:2}" 2>&1 < /dev/null \
    | grep -vE '^(\[New LWP|warning: |\[Thread debugging|Using host libthread_db|\[Inferior|Download|$)' || true
}
echo "== the threads, those at work first (R: runs, S and D: wait)"
ps -L -p "$pid" -o lwp,stat,pcpu,cputimes,wchan:24,comm --sort=-pcpu | head -n 40
echo "== the main thread, and once more some seconds later: a loop moves, a wait does not"
debug 90 -ex 'thread apply 1 bt 100'
sleep 2
debug 60 -ex 'thread apply 1 bt 100'
echo "== all threads"
debug 90 -ex 'thread apply all bt 30'
echo "== C# on the stack of the main thread, the innermost first. Found by its addresses, so old calls can be among them"
debug 60 -x "$here/managed.py"
echo "== what Mono says about its threads, if it still answers"
before=$(wc -c < "$out")
kill -QUIT "$pid" 2> /dev/null
sleep 3
tail -c "+$((before + 1))" "$out" | head -n 400
