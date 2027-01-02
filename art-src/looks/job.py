"""Writes the job of one look of T-262, and prints the words that will be sent. Sends nothing.
usage: PYTHONPATH=tools/art/jobs <python of tools/art/jobs/run.sh> art-src/looks/job.py <look_a|look_b|look_c, or with _second> <job.json>"""
import json, sys

from artjobs import PROJECT, looks

if __name__ == "__main__":
    name, target = sys.argv[1:]; job = looks.made(PROJECT, name)
    open(target, "w").write(json.dumps(job, indent=1, ensure_ascii=False) + "\n"); print(job["prompt"])
