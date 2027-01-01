#!/usr/bin/env python3
"""What has GitHub proved about a commit? (T-256) Asked by scripts/lib.sh, and by the first job of .github/workflows/check.yml.

  proof.py state <owner/name> <commit>              green | red <job:id ...> | pending <n> of <m> parts are green | none
                                                    Green is only: every part that the commit's own check.yml names, in one run of it
  proof.py state <owner/name> <commit> --main       the same for main, where its run may have taken over what was proved before
  proof.py state <owner/name> <commit> --job <name> for a workflow with one job, like remote.yml
  proof.py need                                     on GitHub, after a push to main: all | notes | nothing. Any doubt is "all"
  proof.py hide <part>                              on GitHub: takes the notes away from a part that says it does not read them

The same files give the same result. So main need not repeat what was proved for a commit below it that has the same files, byte for byte (git's
tree), or the same but for notes. Only a run of all parts counts as proof, never one that leaned on another proof.
"""
import json, os, re, subprocess, sys
from pathlib import Path

FLOW = ".github/workflows/check.yml"
SUMMARY = "check"
READ_NOTES = ("rules", "art")  # the parts that run again when only notes changed. All others never see a note: hide()
EVENTS = ("push", "workflow_dispatch", "schedule")  # each needs the right to write to this repo. A fork has only pull_request
DEPTH, ASKS = 60, 40  # how far back, and how many commits GitHub is asked about


def git(*args): return subprocess.run(["git", *args], check=True, capture_output=True, text=True).stdout


def api(path):
    return json.loads(subprocess.run(["gh", "api", path], check=True, capture_output=True, text=True).stdout)


def notes():
    """One list for everybody: NOTES in lib.sh."""
    return re.compile(re.search(r"(?m)^NOTES='(.+)'$", (Path(__file__).resolve().parent / "lib.sh").read_text()).group(1))


def parts(commit):
    """The jobs that its own check.yml promises."""
    flow = git("show", f"{commit}:{FLOW}")
    named = re.search(r"\n  part:\n(?:    .*\n)*?        part: \[(.+)\]\n", flow)
    return [f"part {one}" for one in named.group(1).split(", ")] if named else [SUMMARY]


def own_runs(repo, commit):
    """Runs of our own check.yml, started by somebody who may write here."""
    found = api(f"repos/{repo}/actions/workflows/check.yml/runs?head_sha={commit}&per_page=100")["workflow_runs"]
    return [run for run in found if run["head_sha"] == commit and run["path"].split("@")[0] == FLOW and run["event"] in EVENTS
            and run["repository"]["full_name"] == repo and (run["head_repository"] or {}).get("full_name") == repo]


def green_parts(repo, run, wanted):
    """How many of the wanted jobs are green in this run. Left out, cancelled, twice or not there is not green."""
    jobs = api(f"repos/{repo}/actions/runs/{run['id']}/jobs?per_page=100")["jobs"]
    ends = {name: [job["conclusion"] for job in jobs if job["name"] == name and job["head_sha"] == run["head_sha"]] for name in wanted}
    return sum(end == ["success"] for end in ends.values())


def fully_green(repo, commit, strict=False):
    wanted = parts(commit)
    for run in own_runs(repo, commit):
        if run["conclusion"] not in (None, "success"): continue
        if strict and run["run_attempt"] != 1: continue  # red first, green when it was run again: that proves nothing
        if green_parts(repo, run, wanted) == len(wanted): return True
    return False


def state(repo, commit, main=False, job=None):
    jobs = api(f"repos/{repo}/commits/{commit}/check-runs?per_page=100")["check_runs"]
    bad = [one for one in jobs if one["status"] == "completed" and one["conclusion"] not in ("success", "skipped", "neutral")]
    if bad: return "red " + " ".join(f"{one['name'].replace(' ', '-')}:{one['id']}" for one in bad)
    if job:
        if any(one["status"] != "completed" for one in jobs): return "pending"
        return "green" if any(one["name"] == job and one["conclusion"] == "success" for one in jobs) else "none"
    # The last job only adds the others up, and it can stand in the queue for long after they are green (#356). Nobody waits for it.
    waiting = [one for one in jobs if one["status"] != "completed" and one["name"] != SUMMARY]
    wanted = parts(commit)
    if not waiting:
        if wanted != [SUMMARY] and fully_green(repo, commit): return "green"
        runs = own_runs(repo, commit)
        if main or wanted == [SUMMARY]:
            if any(run["conclusion"] == "success" for run in runs): return "green"
        if all(run["status"] == "completed" for run in runs): return "none"
    good = len({one["name"] for one in jobs if one["name"] in wanted and one["conclusion"] == "success"})
    return f"pending {good} of {len(wanted)} parts are green"


def need(repo, commit):
    """What main still has to run, and why."""
    for event in ("schedule", "workflow_dispatch"):  # the full runs that lean on nothing
        ended = [run for run in api(f"repos/{repo}/actions/workflows/check.yml/runs?branch=main&event={event}&status=completed&per_page=10")["workflow_runs"]
                 if run["conclusion"] != "cancelled"]
        if ended and ended[0]["conclusion"] != "success": return "all", f"the last full run of main was red ({event})"
    note, asked = notes(), 0
    for below in git("rev-list", "--topo-order", f"--max-count={DEPTH}", "--skip=1", commit).split():
        changed = [one for one in git("diff", "--no-renames", "--name-only", "-z", below, commit).split("\0") if one]
        if not all(note.search(one) for one in changed): continue
        same = git("rev-parse", f"{below}^{{tree}}") == git("rev-parse", f"{commit}^{{tree}}")
        if same != (not changed): return "all", "git contradicts itself"
        asked += 1
        if asked > ASKS: break
        if fully_green(repo, below, strict=True):
            return ("nothing", f"{below} has the same files and is green") if same else ("notes", f"only notes changed since {below}, which is green")
    return "all", "nothing below it with the same files is proved"


def hide(part):
    if os.environ.get("GITHUB_ACTIONS") != "true": sys.exit("proof: this deletes files, so it runs only on GitHub's machine")
    if part in READ_NOTES: return
    for name in git("ls-files", "-z").split("\0"):
        if name and notes().search(name): os.remove(name)


def main(args):
    if args[:1] == ["state"] and len(args) in (3, 4, 5):
        print(state(args[1], args[2], main=args[3:] == ["--main"], job=args[4] if args[3:4] == ["--job"] else None))
    elif args == ["need"]:
        env = os.environ
        try:
            if (env["GITHUB_EVENT_NAME"], env["GITHUB_REF"]) != ("push", "refs/heads/main"): answer, why = "all", "not a push to main"
            else: answer, why = need(env["GITHUB_REPOSITORY"], env["GITHUB_SHA"])
        except Exception as fault:  # whatever it is, the full check is the answer
            answer, why = "all", f"{type(fault).__name__}: {fault}"
        print(f"need: {answer}: {why}")
        with open(env["GITHUB_OUTPUT"], "a") as out: out.write(f"need={answer}\n")
    elif args[:1] == ["hide"] and len(args) == 2: hide(args[1])
    else: sys.exit(__doc__)


if __name__ == "__main__":
    main(sys.argv[1:])
