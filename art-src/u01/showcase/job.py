"""Writes the job of one of Kaeda's two paintings (T-263) from its brief, and prints the words that will be sent. Sends nothing.
usage: PYTHONPATH=tools/art/jobs <python of tools/art/jobs/run.sh> art-src/u01/showcase/job.py <showcase_true_4|showcase_super_10> <model> <job.json>"""
import json, sys

from artjobs import PROJECT, brief, showcases

if __name__ == "__main__":
    name, model, target = sys.argv[1:]; one = showcases.RULES["pictures"][name]
    job = {"kind": "still", "unit": "u01", "name": name, "trial": "showcases", "model": model, "resolution": "2K", "shape": "1:1" if "nano" in model else "auto",
           "references": list(one["along"]), "prompt": brief.prompt(brief.read(PROJECT, "u01", one["step"]), "figure", 1, False)}
    open(target, "w").write(json.dumps(job, indent=1, ensure_ascii=False) + "\n"); print(job["prompt"])
