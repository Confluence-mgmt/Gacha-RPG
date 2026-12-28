"""What is on main, and what is committed: a paid picture is bought only by the reviewed tool, with a yes that stands on main.

Everything is asked from git itself. The fingerprint of each file is worked out here (git's own: sha1 over "blob <size>\\0" and the
content), because `git diff` can be told to look away from a file. https://git-scm.com/book/en/v2/Git-Internals-Git-Objects
"""
import fcntl
import hashlib
import os
import re
import subprocess
from contextlib import contextmanager
from pathlib import Path

from . import JOBS, Refused, record
from .brief import NORTH

YES = "art-src/yes"
TOOL = {"tools/art/jobs": JOBS, "tools/art/judge": JOBS.parent / "judge"}


def _git(root, *words, data=None):
    env = {k: v for k, v in os.environ.items() if not k.startswith("GIT_")}
    ran = subprocess.run(["git", "-C", str(root), *words], capture_output=True, input=data, env={**env, "GIT_TERMINAL_PROMPT": "0"}, timeout=120)
    if ran.returncode: raise Refused(f"git {words[0]} says no in {root.name}: {ran.stderr.decode('utf-8', 'replace').strip()[:300]}")
    return ran.stdout


def _blob(data): return hashlib.sha1(b"blob %d\0" % len(data) + data).hexdigest()


def _tree(root, commit, *paths):
    """{path: fingerprint} of the files below these paths in a commit."""
    rows = _git(root, "ls-tree", "-r", "-z", "--full-tree", commit, "--", *paths).decode().split("\0")
    return {row.split("\t", 1)[1]: row.split("\t", 1)[0].split()[2] for row in rows if row}


def main(root):
    """The commit main is at, asked from GitHub now: an old or made-up copy on this machine does not count."""
    # As git will really use it, after every url.<x>.insteadOf.
    try: where = _git(root, "remote", "get-url", "origin").decode().strip()
    except (Refused, OSError, subprocess.TimeoutExpired): raise Refused("origin is not our project: this is no work folder of it, and only its main says yes") from None
    if not re.fullmatch(NORTH["main"], where): raise Refused("origin is not our project, so its main cannot say yes for the person. Set it back: git remote -v")
    try: _git(root, "fetch", "--quiet", "--no-tags", "origin", "+refs/heads/main:refs/remotes/origin/main")
    except (Refused, OSError, subprocess.TimeoutExpired) as e: raise Refused(f"main could not be read, and without it nobody knows whether the person said yes. {e}") from None
    return _git(root, "rev-parse", "refs/remotes/origin/main").decode().strip()


def tool(root, commit):
    """The code that runs, its lists and the rulings are exactly those of main. A changed limit is first reviewed, then used."""
    for path, folder in TOOL.items():
        ours = {f"{path}/{p.relative_to(folder).as_posix()}": _blob(p.read_bytes()) for p in folder.rglob("*") if p.is_file() and "__pycache__" not in p.parts and p.relative_to(folder).parts[0] != "tests"}
        theirs = {k: v for k, v in _tree(root, commit, path).items() if not k.startswith(f"{path}/tests/")}
        odd = sorted(k for k in {*ours, *theirs} if ours.get(k) != theirs.get(k))
        if odd: raise Refused(f"this tool is not the one on main: {', '.join(odd[:4])}. Money is spent only by the reviewed tool. Bring the change to main, or main into this branch")
    ours, theirs = root / "docs/RULINGS.md", _tree(root, commit, "docs/RULINGS.md")
    if not ours.is_file() or theirs != {"docs/RULINGS.md": _blob(ours.read_bytes())}: raise Refused("docs/RULINGS.md is not the one on main, so nobody knows how much money may be spent. Bring main into this branch")


def yes_files(root, commit):
    return {k.rsplit("/", 1)[1]: _git(root, "cat-file", "blob", v) for k, v in _tree(root, commit, YES).items()}


def committed(root, paths):
    """What the tool decided by lies in the history of this branch, so a review sees it. A picture in Git LFS is there as its note."""
    held = _tree(root, "HEAD", *paths) if paths else {}
    for path in paths:
        data = (root / path).read_bytes()
        if held.get(path) == _blob(data): continue
        note = re.search(rb"^oid sha256:([0-9a-f]{64})$", _git(root, "cat-file", "blob", held[path])[:300], re.M) if path in held else None
        if not note or note[1].decode() != hashlib.sha256(data).hexdigest(): raise Refused(f"{path} is not committed as it is here. Commit it first: what decided about money must be seen in the review")


def elsewhere(root):
    """The ledgers of the other work folders of this machine and of main: {unit: [bytes]}. A folder of its own is no second purse."""
    try: folders = [Path(line[9:]) for line in _git(root, "worktree", "list", "--porcelain").decode().splitlines() if line.startswith("worktree ")]
    except (Refused, OSError): return {}  # Not a git folder. A paid run is refused there by main().
    found = {}
    for folder in folders:
        if folder.resolve() == root.resolve(): continue
        for path in folder.glob("art-src/units/*/ledger.jsonl"): found.setdefault(path.parent.name, []).append(path.read_bytes())
    # HEAD too: a line that was committed and is gone from the file was still paid.
    for commit in ("refs/remotes/origin/main", "HEAD"):
        try: held = _tree(root, commit, "art-src/units")
        except Refused: held = {}
        for path, blob in held.items():
            if path.endswith("/ledger.jsonl"): found.setdefault(path.split("/")[-2], []).append(_git(root, "cat-file", "blob", blob))
    try: copies = _kept(root).glob("*.jsonl")
    except (Refused, OSError): copies = ()
    for path in copies: found.setdefault(path.stem, []).append(path.read_bytes())
    return found


def _common(root): return Path(_git(root, "rev-parse", "--path-format=absolute", "--git-common-dir").decode().strip())


def _kept(root): return _common(root) / "art-jobs"


def keep(root, unit, path):
    """Every line of a paid ledger a second time, in the folder of git itself. It holds from the first moment, before anybody commits."""
    try: folder = _kept(root)
    except (Refused, OSError): return  # Not a git folder: main() has refused there already.
    folder.mkdir(exist_ok=True)
    with open(folder / f"{unit}.jsonl", "a+b") as copy:
        fcntl.flock(copy, fcntl.LOCK_EX)
        copy.seek(0)
        old = copy.read()
        have = set(old.splitlines())
        new = b"".join(line + b"\n" for line in path.read_bytes().splitlines() if line.strip() and line not in have)
        copy.write((b"\n" if old and not old.endswith(b"\n") else b"") + new)
        copy.flush()
        os.fsync(copy.fileno())


def first(root, path):
    """A file as it was when it first came into the history of this branch, or None."""
    found = _git(root, "log", "--format=%H", "--diff-filter=A", "--no-renames", "HEAD", "--", path).decode().split()
    return _git(root, "cat-file", "blob", f"{found[-1]}:{path}") if found else None


@contextmanager
def lock(root):
    """One paid start at a time in all work folders of this machine: they share the folder of git."""
    try: home = _common(root)
    except (Refused, OSError): yield lambda: None; return
    with record.held(home / "art-jobs.lock", 60, "another work folder is just starting an art job. Try again in a moment") as release: yield release
