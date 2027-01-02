"""Writes the job of one layer of T-285, and prints the words that will be sent. Sends nothing.
usage: PYTHONPATH=tools/art/jobs <python of tools/art/jobs/run.sh> art-src/places/job.py <sky_1|floor_1|camp|gate|street|stairs> <job.json>"""
import json, sys

from artjobs import PROJECT, places

if __name__ == "__main__":
    name, target = sys.argv[1:]; job = places.made(PROJECT, name)
    open(target, "w").write(json.dumps(job, indent=1, ensure_ascii=False) + "\n"); print(job["prompt"])
