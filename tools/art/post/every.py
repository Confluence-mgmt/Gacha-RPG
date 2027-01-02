"""Runs every test_*.py of a folder by itself, each in a process of its own, two at once or as many as are asked for. Nobody names them: the tests of Kaeda's showcases and of the painted items stood in no list, and the full
check was green without them (review of T-261, 2 January 2027).
usage: every.py <tests|tests/pictures> [how many at once]        another tool with a folder tests/: EVERY_HOME=<its folder>        red: a test fails, a file runs no test, or a test_*.py lies in a folder that nobody runs. Skipped ones are red on GitHub (scripts/check.d/lib.sh)"""
import os, re, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

FOLDERS = ("tests", "tests/pictures")  # what needs no picture of Git LFS, in the part "art"; what does, in the part "pictures", which fetches them


def run(home, file):
    name = ".".join(file.relative_to(home).with_suffix("").parts)
    # One core each: small pictures gain nothing from more, and the two would fight over them.
    ran = subprocess.run([sys.executable, "-m", "unittest", "-v", name], cwd=home, text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, env={**os.environ, "OPENBLAS_NUM_THREADS": "1", "OPENCV_FOR_THREADS_NUM": "1"})
    return file, ran.returncode == 0 and re.search(r"(?m)^Ran [1-9]\d* tests? in", ran.stdout) is not None, ran.stdout


def main(home, folder, at_once=2):
    home = Path(home).resolve(); files = sorted((home / folder).glob("test_*.py"), key=lambda f: (-f.stat().st_size, f.name))
    lost = [f for f in home.rglob("test_*.py") if f.parent not in {home / one for one in FOLDERS}]
    if folder not in FOLDERS or lost or not files: print("every.py: nobody runs these:", *([f.relative_to(home) for f in lost] or [folder])); return 1
    with ThreadPoolExecutor(int(at_once)) as pool: done = list(pool.map(lambda f: run(home, f), files))
    for file, _, said in done: print(f"== {file.name}\n{said}")
    bad = [file.name for file, good, _ in done if not good]; print(f"every.py: {len(files)} files" + (f", RED or without a test: {', '.join(bad)}" if bad else ", all green")); return bool(bad)


if __name__ == "__main__": sys.exit(main(os.environ.get("EVERY_HOME", Path(__file__).parent), *sys.argv[1:3]))
