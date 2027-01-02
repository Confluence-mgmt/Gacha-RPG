"""Writes the job of one sheet or one single thing of T-261, and prints the words that will be sent. Sends nothing.
usage: PYTHONPATH=tools/art/jobs <python of tools/art/jobs/run.sh> art-src/items/job.py <items_1|items_2|items_1_second|items_2_second|one_...> <job.json>"""
import json, sys

from artjobs import PROJECT, items

if __name__ == "__main__":
    name, target = sys.argv[1:]; job = items.made(PROJECT, name)
    open(target, "w").write(json.dumps(job, indent=1, ensure_ascii=False) + "\n"); print(job["prompt"])
