"""What is on main, and what is committed: a paid picture is bought only by the reviewed tool, with a yes that stands on main.

Everything is asked from git itself. The fingerprint of each file is worked out here (git's own: sha1 over "blob <size>\\0" and the
content), because `git diff` can be told to look away from a file. https://git-scm.com/book/en/v2/Git-Internals-Git-Objects
"""
import fcntl
import hashlib
import json
import os
import re
import shutil
import subprocess
from contextlib import contextmanager
from functools import lru_cache
from pathlib import Path

from . import JOBS, Refused, record
from .brief import NORTH

YES = "art-src/yes"
MAIN = "refs/remotes/origin/main"
TOOL = {"tools/art/jobs": JOBS, "tools/art/judge": JOBS.parent / "judge"}


def _git(root, *words, data=None):
    env = {k: v for k, v in os.environ.items() if not k.startswith("GIT_")}
    ran = subprocess.run(["git", "--no-replace-objects", "-C", str(root), *words], capture_output=True, input=data, env={**env, "GIT_TERMINAL_PROMPT": "0"}, timeout=120)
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
    if _git(root, "rev-parse", "--is-shallow-repository").strip() != b"false": raise Refused("this clone does not hold the whole history, so nobody knows what was refused or paid before. Fetch it: git fetch --unshallow")
    for _ in range(2):  # Somebody may merge between the two questions.
        try: _git(root, "fetch", "--quiet", "--no-tags", "origin", f"+refs/heads/main:{MAIN}")
        except (Refused, OSError, subprocess.TimeoutExpired) as e: raise Refused(f"main could not be read, and without it nobody knows whether the person said yes. {e}") from None
        here, there = _git(root, "rev-parse", MAIN).decode().strip(), github()
        if here == there: return here
    raise Refused(f"GitHub says main is at {there[:12]}, git fetched {here[:12]}. Something stands between this folder and GitHub")


def github():
    """The commit main is at, by GitHub's own API: a rewritten address or a server in between would have to fool both."""
    env = {k: v for k, v in os.environ.items() if not k.startswith(("GIT_", "GH_HOST", "GH_REPO"))}
    try: ran = subprocess.run(["gh", "api", "--hostname", "github.com", "repos/Confluence-mgmt/Gacha-RPG/commits/main", "--jq", ".sha"], capture_output=True, text=True, env=env, timeout=60)
    except (OSError, subprocess.TimeoutExpired) as e: raise Refused(f"GitHub could not be asked where main is ({type(e).__name__}). gh has to be installed and signed in") from None
    said = ran.stdout.strip()
    if ran.returncode or not re.fullmatch("[0-9a-f]{40}", said): raise Refused("GitHub could not be asked where main is: gh auth status")
    return said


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
    """The ledgers of the other work folders of this machine, of main and of HEAD, and the tool's own copy: {unit: [bytes]}. A folder of its own is no second purse."""
    try: folders = [Path(line[9:]) for line in _git(root, "worktree", "list", "--porcelain").decode().splitlines() if line.startswith("worktree ")]
    except (Refused, OSError): return {}  # Not a git folder. A paid run is refused there by main().
    found = {}
    for folder in folders:
        if folder.resolve() == root.resolve(): continue
        for path in folder.glob("art-src/units/*/ledger.jsonl"): found.setdefault(path.parent.name, []).append(path.read_bytes())
    for commit in (MAIN, "HEAD"):
        for unit, data in at(root, commit).items(): found.setdefault(unit, []).append(data)
    for path in sorted((_kept(root) / "ledgers").glob("*.jsonl")): found.setdefault(path.stem, []).append(path.read_bytes())
    return found


def at(root, commit):
    """{unit: its ledger in this commit}"""
    try: held = _tree(root, commit, "art-src/units")
    except Refused: return {}
    return {path.split("/")[-2]: _git(root, "cat-file", "blob", blob) for path, blob in held.items() if path.endswith("/ledger.jsonl")}


# ---- what git ever held, and the tool's own copies in the folder of git


@lru_cache(4096)
def _content(root, blob): return _git(root, "cat-file", "blob", blob)


def ever(root, name):
    """[(path, content)]: every version of the files of this name in every commit this clone knows, also of branches that are gone."""
    try: rows = _git(root, "log", "--all", "--reflog", "--full-history", "-m", "--no-renames", "--raw", "--no-abbrev", "--format=", "-z", "--", f":(glob)**/{name}").decode("utf-8", "replace").split("\0")
    except (Refused, OSError, subprocess.TimeoutExpired) as e:
        if not any((folder / ".git").exists() for folder in (root, *root.parents)): return []  # No git at all: nothing is bought there, main() refuses.
        raise Refused(f"the history of git cannot be read, so nobody knows what was paid or refused before. Look at it: git fsck. {e}") from None
    found = {}
    for what, path in zip(rows, rows[1:]):
        if not what.lstrip("\n").startswith(":"): continue
        for blob in what.split()[2:4]:
            if blob.strip("0"): found[path, blob] = None
    return [(path, _content(root, blob)) for path, blob in found]


def _common(root): return Path(_git(root, "rev-parse", "--path-format=absolute", "--git-common-dir").decode().strip())


def _kept(root): return _common(root) / "art-jobs"


def copy_of(root, *name):
    """A file of the tool's own copies, or None outside of git (main() has refused there already)."""
    try: return _kept(root).joinpath(*name)
    except (Refused, OSError): return None


def add(path, line):
    """One line more, forced to the disk. A last line that a crash cut off is left as it is."""
    path.parent.mkdir(parents=True, exist_ok=True)
    with open(path, "a+b") as copy:
        fcntl.flock(copy, fcntl.LOCK_EX)
        copy.seek(0)
        old = copy.read()
        if line in old.splitlines(): return
        copy.write((b"\n" if old and not old.endswith(b"\n") else b"") + line + b"\n")
        copy.flush()
        os.fsync(copy.fileno())


def _lines(data):
    """Whole lines only. One that a crash cut off never took effect."""
    found = []
    for line in data.splitlines():
        try:
            if isinstance(json.loads(line), dict): found.append(line)
        except ValueError: pass
    return found


def books(root, units):
    """The ledger is what the tool wrote, line by line: the tool's own copy or main knows each line, and none of a reservation that stands here is missing."""
    main_has = at(root, MAIN)
    for unit in sorted({*units, *main_has}):
        path, copy = root / "art-src/units" / unit / "ledger.jsonl", _kept(root) / "ledgers" / f"{unit}.jsonl"
        mine = set(_lines(path.read_bytes())) if path.is_file() else set()
        known = {*_lines(copy.read_bytes() if copy.is_file() else b""), *_lines(main_has.get(unit, b""))}
        ours = {json.loads(line).get("id") for line in mine}
        odd = [line for line in mine if line not in known] + [line for line in known if line not in mine and json.loads(line).get("id") in ours]
        if odd: raise Refused(f"ledger of {unit}: {odd[0].decode('utf-8', 'replace')[:160]} was changed, added or taken out by hand, another folder or the history of git says something else. "
                              f"Bring the lines back as they were. What is only missing comes back with: run.sh restore {unit}. A line another machine wrote has to be on main first")


def _joined(have, more):
    """Both lists of lines as one: each line behind those that came before it in its own list, and a reservation before what follows from it."""
    have, at_ = list(have), -1
    number = lambda line: json.loads(line).get("id")
    for line in more:
        if line in have: at_ = max(at_, have.index(line)); continue
        same = [n for n, other in enumerate(have) if number(other) == number(line)]
        if same and json.loads(line).get("event") == "reserve": here = same[0]
        else: here = max([at_, *same]) + 1
        have.insert(here, line)
        at_ = max(at_, here)
    return have


def restore(root, unit):
    """Lines and papers of this unit that the tool kept and this folder does not have. No line that can be read is lost. What cannot be read, such as the marks of a conflict, is taken out: the file as it was stays in the folder of git."""
    made, home = [], root / "art-src/units" / unit
    path, copy = home / "ledger.jsonl", copy_of(root, "ledgers", f"{unit}.jsonl")
    old = path.read_bytes() if path.is_file() else b""
    here, whole = list(dict.fromkeys(_lines(old))), []
    for lines in (_lines(at(root, MAIN).get(unit, b"")), _lines(copy.read_bytes() if copy and copy.is_file() else b""), here): whole = _joined(whole, lines)
    if whole != here or len(_lines(old)) != sum(bool(row.strip()) for row in old.splitlines()):
        home.mkdir(parents=True, exist_ok=True)
        if old and (kept := copy_of(root, "before-restore", f"{unit}-{hashlib.sha256(old).hexdigest()[:12]}.jsonl")):
            kept.parent.mkdir(parents=True, exist_ok=True)
            kept.write_bytes(old)
        new = home / "ledger.jsonl.new"
        with open(new, "wb") as file: file.write(b"".join(line + b"\n" for line in whole)); file.flush(); os.fsync(file.fileno())
        os.replace(new, path)
        made.append(path)
    papers = copy_of(root, "papers", unit)
    for file in sorted(papers.rglob("*")) if papers and papers.is_dir() else ():
        to = home / file.relative_to(papers)
        if file.is_dir() or to.exists(): continue
        to.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(file, to)
        made.append(to)
    return made


def keep_papers(root, unit, folder):
    """What was bought, a second time in the folder of git: a work folder may go before anybody commits."""
    to = copy_of(root, "papers", unit, *folder.relative_to(root / "art-src/units" / unit).parts)
    if not to: return
    to.mkdir(parents=True, exist_ok=True)
    for file in folder.iterdir():
        if file.is_file() and not file.name.startswith("."): shutil.copyfile(file, to / file.name)


def on_main(root, path):
    """A file as it stands on main, or None."""
    try: held = _tree(root, MAIN, path)
    except Refused: return None
    return _content(root, held[path]) if path in held else None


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
