#!/usr/bin/env bash
# Heavy commands take turns, so that many agents on one small machine do not stop each other.
#   scripts/turn.sh <command> [arguments]          a normal run, ended after 3 minutes
#   scripts/turn.sh --long <command> [arguments]   no time limit, but only one of these at a time
# As many run at once as the machine has cores. Settings: TURN_LANES, TURN_SECONDS, TURN_WAIT (seconds in line).
# Exit: that of the command. 75 waited too long, 124 ended after its time.
set -euo pipefail
command -v python3 >/dev/null 2>&1 || { echo "turn: python3 is missing on this machine" >&2; exit 2; }
# Python, because macOS has neither "flock" nor "timeout". What it starts cannot inherit the locks: a helper program that
# lived on once held ours for ever.
exec python3 -I -c '
import fcntl, os, signal, subprocess, sys, time
args = sys.argv[1:]
long_run = args[:1] == ["--long"]
if long_run: args = args[1:]
if not args: sys.exit("turn: which command?")
lanes = max(1, int(os.environ.get("TURN_LANES") or os.cpu_count() or 1))
wait = int(os.environ.get("TURN_WAIT") or 1800)
limit = None if long_run else int(os.environ.get("TURN_SECONDS") or 180)
# Always /tmp: agents have temp folders of their own, but the line is one for the whole machine.
names = [f"/tmp/loop-kit-turn-{os.getuid()}-{i}.lock" for i in range(lanes)]
if long_run: names = names[:1]
start, held = time.time(), None
while held is None:
    for name in reversed(names):
        fd = os.open(name, os.O_CREAT | os.O_RDWR | os.O_NOFOLLOW, 0o600)
        try:
            fcntl.flock(fd, fcntl.LOCK_EX | fcntl.LOCK_NB); held = fd; break
        except BlockingIOError: os.close(fd)
    if held is None:
        if time.time() - start > wait:
            print("turn: waited too long, gave up", file=sys.stderr); sys.exit(75)
        time.sleep(1)
try: child = subprocess.Popen(args, start_new_session=True)
except OSError as e: print(f"turn: cannot start {args[0]}: {e.strerror}", file=sys.stderr); sys.exit(127)
def end(sig):
    try: os.killpg(child.pid, sig)
    except ProcessLookupError: pass
def stopped(sig, _):
    end(signal.SIGTERM); sys.exit(128 + sig)
signal.signal(signal.SIGTERM, stopped); signal.signal(signal.SIGINT, stopped)
try: code = child.wait(limit)
except subprocess.TimeoutExpired:
    end(signal.SIGTERM)
    try: child.wait(5)
    except subprocess.TimeoutExpired: end(signal.SIGKILL); child.wait()
    print(f"turn: ended after {limit} seconds. Long runs: --long, or scripts/remote.sh", file=sys.stderr); code = 124
sys.exit(code if code >= 0 else 128 - code)
' "$@"
