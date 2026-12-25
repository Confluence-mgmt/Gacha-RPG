#!/usr/bin/env python3
"""Whether Unity's last sign-in was refused, from what GitHub remembers of the runs. A locked account is the worst that can happen here.

  python3 -I client/ci/sign_in.py guard            in the job, before anything signs in: ends well only when the last sign-in was fine
  python3 -I client/ci/sign_in.py state <commit>   for scripts/unity-state.sh: not started, running, green, red or refused

It only reads, with `gh api`. The two steps of the job that sign in are judged by how they ended, never by a text in the log.
Fine is one thing only: both ended well. Red, cut off, missing, anything else counts as refused. No answer: nobody signs in.
https://docs.github.com/en/rest/actions/workflow-jobs
"""
import json, os, re, subprocess, sys, time
from pathlib import Path

WORKFLOW = "client.yml"
GUARD, TAKE, BACK = "Was the last sign-in refused", "Take the licence", "Give the licence back"  # steps of the job. The last two sign in
EVENTS = {"push", "workflow_dispatch"}  # a copy of the repo can add runs with other events, also from a branch it calls main
AGAIN = Path(__file__).resolve().with_name("sign-in-again.txt")
TRIES, PAUSE = 4, int(os.environ.get("SIGN_IN_PAUSE", "20"))  # the run before may have ended a second ago


class NoAnswer(Exception): pass


def ask(path):
    done = subprocess.run(["gh", "api", f"repos/{os.environ['GITHUB_REPOSITORY']}/actions/{path}"], capture_output=True, text=True)
    if done.returncode: raise NoAnswer(f"GitHub gives no answer: {done.stderr.strip()[:200]}")
    return json.loads(done.stdout)


def pages(path, name):
    """The whole list. GitHub gives at most the newest 1,000."""
    found, number = {}, 1
    while True:
        answer = ask(f"{path}per_page=100&page={number}")
        found.update((one["id"], one) for one in answer[name])
        if len(found) >= min(answer["total_count"], 1000): return list(found.values())
        if not answer[name]: raise NoAnswer(f"GitHub left out some of the {name}")
        number += 1


def runs():
    return [run for run in pages(f"workflows/{WORKFLOW}/runs?branch=main&", "workflow_runs") if run["event"] in EVENTS]


def sign_ins(run, but_not=None):
    """(when, refused, id) of every sign-in of a run, all its attempts. Nothing for one that never came so far."""
    jobs = pages(f"runs/{run['id']}/jobs?filter=all&", "jobs")
    if not jobs and run["status"] == "completed" and run["conclusion"] not in ("cancelled", "skipped", "startup_failure"):
        yield run["run_started_at"], True, run["id"]
    for job in jobs:
        if job["run_attempt"] == but_not or not (job["steps"] or job["runner_id"]): continue  # no machine ever took it
        ends = tuple([step["conclusion"] for step in job["steps"] if step["name"] == name] for name in (TAKE, BACK))
        if ends != (["skipped"], ["skipped"]): yield job["started_at"], ends != (["success"], ["success"]), job["id"]


def last_sign_in(own, attempt):
    """The newest one of all runs, or None. Not simply the newest run: one that stopped here says nothing, and an old one can run again."""
    found, all_runs = [], runs()
    if own not in [run["id"] for run in all_runs]: raise NoAnswer("GitHub's list lacks this run, so it can lack others")
    for run in sorted(all_runs, key=lambda run: run["updated_at"], reverse=True):
        if found and run["updated_at"] < max(found)[0]: break  # it ended before
        found += sign_ins(run, attempt if run["id"] == own else None)
    return max(found, default=None)


def allowed():
    """The ids that a reviewed commit lists in sign-in-again.txt."""
    lines = [line.split("#")[0].strip() for line in AGAIN.read_text(encoding="utf-8").splitlines()]
    if any(line and not re.fullmatch("[0-9]+", line) for line in lines): raise NoAnswer(f"{AGAIN.name} holds a line that is no number")
    return {int(line) for line in lines if line}


def guard():
    for left in reversed(range(TRIES)):
        try:
            _, refused, job = last_sign_in(int(os.environ["GITHUB_RUN_ID"]), int(os.environ["GITHUB_RUN_ATTEMPT"])) or ("", False, 0)
            if not refused: print("sign-in: go on, the last one was fine"); return
            if job in allowed(): print(f"sign-in: go on, {AGAIN.name} allows it after job {job}"); return
            why = f"sign-in: STOPPED. The last one was refused, or nobody can say how it ended: job {job}. How to go on: client/README.md"
        except (NoAnswer, KeyError, TypeError, ValueError, OSError) as error: why = f"sign-in: STOPPED, nobody can say how the last one ended. {error!r}"
        if left: time.sleep(PAUSE)
    sys.exit(why)


def state(commit):
    """(one of the five words, what else there is to say) for the run of exactly this commit."""
    stopped = ""
    for run in sorted((run for run in runs() if run["head_sha"] == commit), key=lambda run: run["run_number"], reverse=True):
        jobs, tries = pages(f"runs/{run['id']}/jobs?filter=latest&", "jobs"), list(sign_ins(run))
        taken = any(job["steps"] or job["runner_id"] for job in jobs)
        if run["status"] != "completed": return ("running", run["html_url"]) if taken else ("not started", f"it waits for its turn: {run['html_url']}")
        if not taken and run["conclusion"] in ("cancelled", "skipped"): stopped = f"a newer one took its place, or somebody stopped it: {run['html_url']}"; continue
        if tries and max(tries)[1]: return "refused", f"job {max(tries)[2]}, {run['html_url']}"
        if run["conclusion"] == "success" and tries: return "green", run["html_url"]
        if any(step["name"] == GUARD and step["conclusion"] == "failure" for job in jobs for step in job["steps"]):
            return "refused", f"it did not even try, because of an earlier one, or GitHub could not say. Its log knows: {run['html_url']}"
        return "red", run["html_url"]
    return "not started", stopped or "GitHub has no run for it. A change that Unity does not read starts none"


if __name__ == "__main__":
    if sys.argv[1:] == ["guard"]: guard()
    elif len(sys.argv) == 3 and sys.argv[1] == "state":
        try: word, more = state(sys.argv[2])
        except (NoAnswer, KeyError, TypeError, ValueError, OSError) as error: print(f"no answer: {error!r}", file=sys.stderr); sys.exit(3)
        print(f"{word} | {more}")
        sys.exit(word != "green")
    else: sys.exit(__doc__)
