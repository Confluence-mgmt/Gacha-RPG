#!/usr/bin/env python3
"""Layout of the C# files and the search for keys and passwords. Part of scripts/check.sh.

  python3 -I tools/hygiene/hygiene.py [check|layout|pointers|files|history|fix] [folder]

check    the four below, one after the other
layout   the layout of the C# files
pointers every file of Git LFS is in the repo as its pointer, and not as the whole picture
files    keys in the files as they are now
history  keys in every commit behind HEAD, messages too
fix      puts the layout right

What it cannot see: keys inside something packed (zip, apk, docx, a compressed pdf or png), files in Git LFS, a password
in a sentence, "password = word" with spaces and letters only (that is what code looks like), tags and branch names.
"""
import hashlib, json, os, platform, re, subprocess, sys, tarfile, tempfile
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
# Their content cannot be read, so the kind of file is enough.
SIGNING = re.compile(r"\.(keystore|jks|p8|p12|pfx|ulf|mobileprovision)$", re.I)


def fail(text):
    sys.exit(f"hygiene: FAILED, {text}")


def git(root, *args, input=""):
    done = subprocess.run(["git", "-C", str(root), *args], input=input.encode(errors="surrogateescape"), capture_output=True)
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


class Pile:
    """Text for gitleaks, under names that say nothing.

    gitleaks passes over files by name (.svg, lock files, node_modules) and by kind (anything binary). So it gets numbered
    files that start with an empty line. Bytes of zero are taken out: that makes UTF-16 readable.
    """
    SIZE, OVERLAP = 20_000, 4_000

    def __init__(self, folder):
        self.folder, self.numbers, self.lines, self.marks = folder, {}, {}, {}
        # A made-up key that must be found, so that a scan that read nothing cannot look green.
        self.add("canary", "canary", 1, b"ghp" + b"_" + hashlib.sha256(b"canary").hexdigest()[:36].encode())

    def add(self, path, where, line, data):
        """where and line: what to tell the person about a find in data."""
        data = data.replace(b"\0", b"")
        if path not in self.numbers:
            # The few rules of gitleaks that want a certain kind of file still get it.
            kind = re.search(r"\.(php|tf|hcl|ya?ml)$", path, re.I)
            name = "nuget.config" if path.lower().endswith("nuget.config") else "x" + kind[0] if kind else "text"
            self.numbers[path] = Path(str(len(self.numbers)), name)
            (self.folder / self.numbers[path]).parent.mkdir(parents=True)
            self.lines[path], self.marks[path] = 1, []
        out, start = [], 0
        while start < len(data):
            # gitleaks reads in pieces and cuts at empty lines. Pieces of our own that overlap: no key is cut in two.
            end = min(start + self.SIZE, len(data))
            if end < len(data): end = data.rfind(b"\n", end - 1_000, end) + 1 or end
            piece = data[start:end]
            self.marks[path].append((self.lines[path] + 2, where, line + data.count(b"\n", 0, start)))
            out.append(b"\n\n" + piece)
            self.lines[path] += 2 + piece.count(b"\n")
            if end == len(data): break
            start = data.rfind(b"\n", end - self.OVERLAP, end - self.OVERLAP + 1_000) + 1 or end - self.OVERLAP
        with open(self.folder / self.numbers[path], "ab") as f: f.write(b"".join(out))

    def scan(self, tool, about=None):
        """The places with a key. Never the key itself: the log of a public project is public too.
        about(where, find): more words on a find, for whoever cannot look into the file, or None to leave it out. It gets the key, so what it says
        must not show it."""
        report = self.folder / "report.json"
        done = subprocess.run(
            [tool, "dir", ".", "--config", str(HERE / ".gitleaks.toml"), *([] if about else ["--redact"]), "--no-banner", "--no-color",
             "--ignore-gitleaks-allow", "--exit-code", "9", "--report-format", "json", "--report-path", str(report)],
            cwd=self.folder, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        finds = json.loads(report.read_text(encoding="utf-8")) if done.returncode == 9 else []
        paths, places = {str(number): path for path, number in self.numbers.items()}, set()
        for find in finds:
            path = paths[str(Path(find["File"]))]
            first, where, line = [m for m in self.marks[path] if m[0] <= max(find["StartLine"], self.marks[path][0][0])][-1]
            more = about(where, find) if about and where != "canary" else ""
            if more is not None: places.add((where, line + max(find["StartLine"] - first, 0), find["RuleID"], more and ": " + more))
        if not any(where == "canary" for where, *_ in places):
            print(done.stdout.decode(errors="replace"))
            fail("gitleaks did not find the made-up key, so it did not work")
        return [f"  {where}, line {line}: {rule}{more}" for where, line, rule, more in sorted(places) if where != "canary"]


def check_names(names, text):
    bad = sorted({n for n in names if SIGNING.search(n)})
    if bad: print("\n".join(f"  {n}: signing-file" for n in bad)); fail(text)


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


def check_pointers(root):
    """What is committed, or will be next. A whole file goes past the filter without a word: "git mv" out of a folder without Git LFS takes the entry along as it is, and then every checkout shows a changed file (T-276)."""
    rows = [row.split("\t", 1) for row in git(root, "ls-files", "-s", "-z").split("\0") if row]
    attributes = git(root, "check-attr", "-z", "--stdin", "filter", input="\0".join(name for _, name in rows)).split("\0")
    large = {name for name, value in zip(attributes[::3], attributes[2::3]) if value == "lfs"}
    blobs = [(info.split()[1], name) for info, name in rows if name in large and info[:3] == "100"]
    sizes = git(root, "cat-file", "--batch-check=%(objectsize)", input="".join(f"{blob}\n" for blob, _ in blobs)).split()
    if len(sizes) != len(blobs): fail(f"{len(sizes)} of {len(blobs)} files of Git LFS could be read")
    # A pointer is never larger (https://github.com/git-lfs/git-lfs/blob/main/docs/spec.md), and an empty file has none.
    small = [blob for (blob, _), size in zip(blobs, sizes) if 0 < int(size) < 1024]
    start, text = "version https://git-lfs.github.com/spec/v1", git(root, "cat-file", "--batch", input="".join(f"{blob}\n" for blob in small))
    good = {blob for blob in small if re.search(rf"^{blob} blob \d+\n{re.escape(start)}\n", text, re.M)}
    bad = [f"  {name}: {size} bytes" for (blob, name), size in zip(blobs, sizes) if int(size) and blob not in good]
    if bad: print("\n".join(bad)); fail("these belong into Git LFS and are in the repo whole. Run: git add --renormalize <file>, and commit")
    print(f"hygiene: {len(blobs)} in Git LFS are pointers")


def check_files(root, tool, folder):
    names = project_files(root)
    if (root / ".gitleaksignore").exists() or any(Path(n).name == ".gitleaksignore" for n in names):
        fail("a .gitleaksignore file can hide a key. Take it out. False alarms belong in .gitleaks.toml, with a reason")
    text = "a key or password is in the files, see above"
    check_names(names, text)
    # Pictures, films and sounds in Git LFS are big and hold no text.
    attributes = git(root, "check-attr", "-z", "--stdin", "filter", input="\0".join(names)).split("\0")
    large = {n for n, value in zip(attributes[::3], attributes[2::3]) if value == "lfs"}
    pile = Pile(folder)
    for name in names:
        if name not in large: pile.add(name, name, 1, (root / name).read_bytes())
    finds = pile.scan(tool)
    if finds: print("\n".join(finds)); fail(text)
    print(f"hygiene: no keys in {len(names) - len(large)} files, {len(large)} in Git LFS not read")


# Only what is behind HEAD: another branch has its own check. remerge-diff also shows what was typed during a merge.
LOG = ["--no-replace-objects", "-c", "core.quotePath=false", "log", "--full-history", "--remerge-diff", "--no-color",
       "--no-ext-diff", "--no-textconv", "--no-show-signature"]


def read_history(root, pile):
    """Puts every added line and every commit message on the pile. --text: binary files too."""
    run = subprocess.Popen(["git", "-C", str(root), *LOG, "--pretty=raw", "--text", "-U0", "--src-prefix=a/",
                            "--dst-prefix=b/", "HEAD"], stdout=subprocess.PIPE)
    commits, commit, path, line, inside, added = 0, "", "", 1, False, []

    def put():
        if added: pile.add(path, f"{path} in commit {commit[:9]}", line, b"".join(added)); added.clear()

    for row in run.stdout:
        if inside and row[:1] == b"+": added.append(row[1:]); continue
        if inside and row[:1] in b"-\\": continue
        put()
        if row.startswith(b"commit "):
            commits += 1; commit = row[7:].decode().strip(); inside, path, line = False, "the message", 1
        elif row.startswith(b"diff --git "): inside = False
        elif row.startswith(b"+++ "): path = row[4:].decode(errors="replace").strip().strip('"')[2:]
        elif row.startswith(b"@@"): inside = True; line = int(re.search(rb"\+(\d+)", row)[1])
        elif row.startswith(b"    ") and not inside: added.append(row[4:]); path = "the message"
    put()
    if run.wait(): fail("git log ended with an error")
    return commits


def check_history(root, tool, folder):
    if git(root, "rev-parse", "--is-shallow-repository").strip() == "true":
        print("hygiene: this copy has only the newest commits, fetching the rest")
        git(root, "fetch", "--quiet", "--unshallow", "--no-tags", "origin")
    text = "a key or password is in an old commit, see above. Withdraw the key: taking it out of the file is not enough"
    check_names(git(root, *LOG, "--format=", "--name-only", "--no-renames", "-z", "HEAD").split("\0"), text)
    pile = Pile(folder)
    commits, all_commits = read_history(root, pile), int(git(root, "--no-replace-objects", "rev-list", "--count", "HEAD"))
    if commits != all_commits: fail(f"the history was not read, {commits} of {all_commits} commits")
    finds = pile.scan(tool)
    if finds: print("\n".join(finds)); fail(text)
    print(f"hygiene: no keys in the history, {commits} commits")


def main(args):
    what = args.pop(0) if args else "check"
    if what not in ("check", "layout", "pointers", "files", "history", "fix") or len(args) > 1: sys.exit(__doc__)
    root = Path(args[0] if args else HERE).resolve()
    if what in ("check", "layout", "fix"): check_layout(root, fix=what == "fix")
    if what in ("check", "pointers"): check_pointers(root)
    if what in ("layout", "pointers", "fix"): return
    with tempfile.TemporaryDirectory() as tmp:
        tool = get_gitleaks(Path(tmp))
        if what in ("check", "files"): check_files(root, tool, Path(tmp, "files"))
        if what in ("check", "history"): check_history(root, tool, Path(tmp, "history"))


if __name__ == "__main__":
    sys.stdout.reconfigure(line_buffering=True)
    main(sys.argv[1:])
