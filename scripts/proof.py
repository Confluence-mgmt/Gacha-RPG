#!/usr/bin/env python3
"""What has GitHub proved about a commit? (T-256) Asked by scripts/lib.sh, and by the first job of .github/workflows/check.yml.

  proof.py state <owner/name> <commit>              green | red <job:id ...> | pending <n> of <m> parts are green | lost | none
                                                    Green is only: every part that the commit's own check.yml names, in one run of it,
                                                    and no red one beside it. Lost: GitHub stopped it, so it says nothing, neither good nor bad
  proof.py state <owner/name> <commit> --main       the same for main, where its run may have taken over what was proved before
  proof.py state <owner/name> <commit> --job <name> for a workflow with one job, like remote.yml
  proof.py cut <owner/name> <commit>                the parts that ran into their time limit, each on a line. GitHub calls them cancelled, like those that a newer push stopped
  proof.py need                                     on GitHub, after a push to main: all | notes | nothing. Any doubt is "all"
  proof.py hide <part>                              on GitHub: takes the notes away from a part that says it does not read them

The same files give the same result. So main need not repeat what was proved for a commit below it that has the same files, byte for byte (git's
tree), or the same but for notes. Only a run of all parts counts as proof, never one that leaned on another proof.
"""
import datetime, json, os, re, subprocess, sys
from pathlib import Path

FLOW = ".github/workflows/check.yml"
SUMMARY = "check"
READ_NOTES = ("rules", "art")  # the parts that run again when only notes changed. All others never see a note: hide()
EVENTS = ("push", "workflow_dispatch", "schedule")  # each needs the right to write to this repo. A fork has only pull_request
LOST = ("cancelled", "stale", "skipped", "neutral")  # no verdict: nobody is guilty for it, and it proves nothing
MAX_AGE = datetime.timedelta(hours=50)  # a full run of main has to be younger than this: one daily run may fail to come, two not
LIMIT = datetime.timedelta(minutes=15)  # timeout-minutes of a part in check.yml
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


def jobs_of(repo, run):
    return [job for job in api(f"repos/{repo}/actions/runs/{run['id']}/jobs?per_page=100")["jobs"] if job["head_sha"] == run["head_sha"]]


def whole(jobs, wanted):
    """Is each wanted job there once, and green? Left out, cancelled, twice or not there is not green."""
    return all([job["conclusion"] for job in jobs if job["name"] == name] == ["success"] for name in wanted)


def red_in(run, jobs):
    """The jobs that really failed. The last one only adds up: it counts when nothing else explains a red run."""
    bad = [job for job in jobs if job["status"] == "completed" and job["conclusion"] not in ("success", *LOST)]
    parts_bad = [job for job in bad if job["name"] != SUMMARY]
    if parts_bad: return parts_bad
    lost = any(job["conclusion"] in ("cancelled", "stale") for job in jobs)
    return [] if lost or run["conclusion"] in (None, "success", *LOST) else bad or [{"name": SUMMARY, "id": 0}]


def proved(repo, commit):
    """Strictly: one whole green run at the first try, and no red run of the same commit beside it."""
    wanted, found = parts(commit), False
    for run in own_runs(repo, commit):
        jobs = jobs_of(repo, run)
        if run["run_attempt"] != 1 or red_in(run, jobs): return False  # red first and green when it ran again proves nothing
        found = found or (run["conclusion"] in (None, "success") and whole(jobs, wanted))
    return found


def state(repo, commit, main=False, job=None):
    checks = api(f"repos/{repo}/commits/{commit}/check-runs?per_page=100")["check_runs"]
    ill = lambda one: one["status"] == "completed" and one["conclusion"] not in ("success", "skipped", "neutral")
    say_red = lambda bad: "red " + " ".join(f"{one['name'].replace(' ', '-')}:{one['id']}" for one in bad)
    if job:
        if bad := [one for one in checks if ill(one)]: return say_red(bad)
        if any(one["status"] != "completed" for one in checks): return "pending"
        return "green" if any(one["name"] == job and one["conclusion"] == "success" for one in checks) else "none"
    wanted = parts(commit)
    good = len({one["name"] for one in checks if one["name"] in wanted and one["conclusion"] == "success"})
    pending = f"pending {good} of {len(wanted)} parts are green"
    # Mostly a run is under way and nothing is wrong: then one question is enough. The last job only adds the others up, and it can stand in the
    # queue for long after they are green (#356). Nobody waits for it.
    if not any(map(ill, checks)) and any(one["status"] != "completed" and one["name"] != SUMMARY for one in checks): return pending
    runs = own_runs(repo, commit)
    jobs = {run["id"]: jobs_of(repo, run) for run in runs}
    others = [one for one in checks if not any(f"/runs/{run['id']}/" in (one.get("details_url") or "") for run in runs)]
    bad = [one for run in runs for one in red_in(run, jobs[run["id"]])] + [one for one in others if ill(one) and one["name"] not in (*wanted, SUMMARY)]
    if bad: return say_red(bad)
    if any(one["status"] != "completed" for one in others): return pending
    if any(run["conclusion"] in (None, "success") and whole(jobs[run["id"]], wanted) for run in runs): return "green"
    if main and any(run["conclusion"] == "success" for run in runs): return "green"
    if any(run["status"] != "completed" for run in runs): return pending
    return "lost" if runs else "none"


def cut(repo, commit):
    """Nobody is guilty for a part that was cut off, and asking again seldom helps: it is too slow."""
    when = lambda text: datetime.datetime.fromisoformat(text.replace("Z", "+00:00"))
    return sorted({job["name"] for run in own_runs(repo, commit) for job in jobs_of(repo, run)
                   if job["conclusion"] == "cancelled" and job.get("started_at") and job.get("completed_at") and when(job["completed_at"]) - when(job["started_at"]) >= LIMIT})


def trouble_on_main(repo):
    """Why nothing may be taken over, or None. The newest whole green run of main has to be young, and no run after it red."""
    runs = api(f"repos/{repo}/actions/workflows/check.yml/runs?branch=main&status=completed&per_page=100")["workflow_runs"]
    for run in sorted((run for run in runs if run["event"] in EVENTS), key=lambda run: run["created_at"], reverse=True):
        jobs = jobs_of(repo, run)
        if red_in(run, jobs): return f"run {run['id']} of main was red, and none of all parts was green since"
        if run["run_attempt"] == 1 and run["conclusion"] == "success" and whole(jobs, parts(run["head_sha"])):
            age = datetime.datetime.now(datetime.timezone.utc) - datetime.datetime.fromisoformat(run["created_at"].replace("Z", "+00:00"))
            return None if age < MAX_AGE else f"the last run of all parts on main is {age} old"
    return "main has no green run of all parts"


def need(repo, commit):
    """What main still has to run, and why."""
    if why := trouble_on_main(repo): return "all", why
    note, asked = notes(), 0
    for below in git("rev-list", "--topo-order", f"--max-count={DEPTH}", "--skip=1", commit).split():
        changed = [one for one in git("diff", "--no-renames", "--name-only", "-z", below, commit).split("\0") if one]
        if not all(note.search(one) for one in changed): continue
        same = git("rev-parse", f"{below}^{{tree}}") == git("rev-parse", f"{commit}^{{tree}}")
        if same != (not changed): return "all", "git contradicts itself"
        asked += 1
        if asked > ASKS: break
        if proved(repo, below):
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
    elif args[:1] == ["cut"] and len(args) == 3: print("\n".join(cut(args[1], args[2])))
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
