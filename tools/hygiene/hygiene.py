#!/usr/bin/env python3
"""Layout of the C# files and the search for keys and passwords. Part of scripts/check.sh.

  python3 -I tools/hygiene/hygiene.py [check|layout|files|history|fix] [folder]

check    the three below, one after the other
layout   the layout of the C# files
files    keys in the files as they are now
history  keys in every commit behind HEAD
fix      puts the layout right
"""
import hashlib, os, platform, re, subprocess, sys, tarfile, tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parents[2]
# gitleaks, MIT licence. The hashes are from the maker's own checksums file of this release.
VERSION = "8.30.1"
HASHES = {
    "linux_x64": "551f6fc83ea457d62a0d98237cbad105af8d557003051f41f3e7ca7b3f2470eb",
    "linux_arm64": "e4a487ee7ccd7d3a7f7ec08657610aa3606637dab924210b3aee62570fb4b080",
    "darwin_x64": "dfe101a4db2255fc85120ac7f3d25e4342c3c20cf749f2c20a18081af1952709",
    "darwin_arm64": "b40ab0ae55c505963e365f271a8d3846efbc170aa17f2607f13df610a9aeb6a5",
}


def fail(text):
    sys.exit(f"hygiene: FAILED, {text}")


def git(root, *args):
    done = subprocess.run(["git", "-C", str(root), *args], capture_output=True)
    if done.returncode: fail(f"git {args[0]}: {done.stderr.decode(errors='replace').strip()}")
    return done.stdout.decode(errors="surrogateescape")


def project_files(root, *patterns):
    """Tracked and new files, without what git ignores."""
    names = git(root, "ls-files", "-z", "-co", "--exclude-standard", "--", *patterns).split("\0")
    return sorted({n for n in names if n and (root / n).is_file()})


def get_gitleaks(folder):
    """Unpacks gitleaks into folder. The download is kept, and its hash is checked at every use."""
    cpu = {"x86_64": "x64", "amd64": "x64", "aarch64": "arm64", "arm64": "arm64"}.get(platform.machine().lower())
    kind = f"{platform.system().lower()}_{cpu}"
    if kind not in HASHES: fail(f"no gitleaks is pinned for {kind}")
    name = f"gitleaks_{VERSION}_{kind}.tar.gz"
    cache = Path(os.environ.get("XDG_CACHE_HOME") or Path.home() / ".cache") / "project-tools"
    kept = cache / name
    good = lambda p: p.is_file() and hashlib.sha256(p.read_bytes()).hexdigest() == HASHES[kind]
    if not good(kept):
        cache.mkdir(parents=True, exist_ok=True)
        fresh = folder / name
        address = f"https://github.com/gitleaks/gitleaks/releases/download/v{VERSION}/{name}"
        if subprocess.run(["curl", "-fsSL", "--retry", "4", "--max-time", "120", "-o", str(fresh), address]).returncode:
            fail(f"could not download {address}")
        if not good(fresh): fail(f"{name} does not have the pinned hash")
        # Written beside its place and then renamed, so that two checks at the same time cannot spoil it.
        fd, part = tempfile.mkstemp(dir=cache)
        with os.fdopen(fd, "wb") as out: out.write(fresh.read_bytes())
        os.replace(part, kept)
    with tarfile.open(kept) as tar: (folder / "gitleaks").write_bytes(tar.extractfile("gitleaks").read())
    (folder / "gitleaks").chmod(0o700)
    return str(folder / "gitleaks")


def gitleaks(tool, where, *args):
    # --redact: the log of a public project is public too.
    done = subprocess.run(
        [tool, *args, "--config", str(HERE / ".gitleaks.toml"), "--redact", "--verbose", "--no-banner", "--no-color",
         "--ignore-gitleaks-allow"], cwd=where, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    return done.returncode, done.stdout.decode(errors="replace")


def check_layout(root, fix=False):
    names = project_files(root, "*.cs")
    if not names: print("hygiene: layout, no C# files"); return
    dotnet = Path(os.environ.get("DOTNET_ROOT") or Path.home() / ".dotnet") / "dotnet"
    run = [str(dotnet) if dotnet.is_file() else "dotnet", "format", "whitespace", ".", "--folder"]
    if not fix: run.append("--verify-no-changes")
    # In portions, because a command line has a longest length.
    for i in range(0, len(names), 500):
        if subprocess.run([*run, "--include", *names[i:i + 500]], cwd=root).returncode:
            fail("the layout of the C# above is not right. Run: python3 -I tools/hygiene/hygiene.py fix")
    print(f"hygiene: layout ok, {len(names)} C# files")


def check_files(root, tool, folder):
    # gitleaks would read ignored folders too (bin, the Unity library), so it gets links to the project's files only.
    names, links = project_files(root), folder / "files"
    for name in names:
        link = links / name
        link.parent.mkdir(parents=True, exist_ok=True)
        link.symlink_to((root / name).resolve())
    code, out = gitleaks(tool, links, "dir", ".", "--follow-symlinks")
    if code: print(out); fail("a key or password is in the files, see above")
    print(f"hygiene: no keys in {len(names)} files")


def check_history(root, tool):
    if git(root, "rev-parse", "--is-shallow-repository").strip() == "true":
        print("hygiene: this copy has only the newest commits, fetching the rest")
        git(root, "fetch", "--quiet", "--unshallow", "--no-tags", "origin")
    # Only what is behind HEAD: another branch has its own check. remerge-diff also shows what was typed during a merge.
    code, out = gitleaks(tool, root, "git", ".", "--log-opts=--full-history --remerge-diff HEAD")
    if code: print(out); fail("a key or password is in an old commit, see above. Withdraw the key: taking it out of the file is not enough")
    seen = re.search(r"\b([1-9]\d*) commits scanned", out)
    if not seen: print(out); fail("the history was not read")
    print(f"hygiene: no keys in the history, {seen[1]} commits")


def main(args):
    what = args.pop(0) if args else "check"
    if what not in ("check", "layout", "files", "history", "fix") or len(args) > 1: sys.exit(__doc__)
    root = Path(args[0] if args else HERE).resolve()
    if what in ("check", "layout", "fix"): check_layout(root, fix=what == "fix")
    if what in ("layout", "fix"): return
    with tempfile.TemporaryDirectory() as tmp:
        tool = get_gitleaks(Path(tmp))
        if what in ("check", "files"): check_files(root, tool, Path(tmp))
        if what in ("check", "history"): check_history(root, tool)


if __name__ == "__main__":
    sys.stdout.reconfigure(line_buffering=True)
    main(sys.argv[1:])
