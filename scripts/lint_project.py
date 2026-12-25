#!/usr/bin/env python3
"""The project's own rules, checked by scripts/check.sh. Needs nothing but Python 3.8 and git.

  lint_project.py                      tickets, rulings, PROGRESS.md, secrets
  lint_project.py --secrets [file...]  only secrets, in the project and in the files named
  lint_project.py --tickets <folder>   only the tickets in that folder
"""
import fnmatch, re, subprocess, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
STATE = re.compile(r"todo|in flight|review|approved [0-9a-f]{7,40}|merged|parked")
FIELDS = ["User", "Lane", "Borrows", "Owns", "Stays out of", "Blocked by", "Done when", "Must-hold"]
SECRETS = {
    "a GitHub token": r"\b(gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{30,})",
    "an AWS key": r"\bAKIA[0-9A-Z]{16}\b",
    "a Google key": r"\bAIza[0-9A-Za-z_-]{35}",
    "an API key (sk-...)": r"(?<![\w-])sk-(?=[\w-]*\d)(?=[\w-]*[A-Z])[\w-]{24,}",
    "a Stripe live key": r"\b[sr]k_live_[A-Za-z0-9]{16,}",
    "a Slack token": r"\bxox[abprs]-[A-Za-z0-9-]{20,}",
    "a private key": r"-----BEGIN [A-Z ]*PRIVATE KEY-----",
    "a password in an address": r"\b[a-z][a-z0-9+]*://[^\s/:@<>{}$\"']+:(?!password@|pass@|xxx)[^\s/:@<>{}$\"']{6,}@",
}
SECRET_FILES = re.compile(r"(^|/)(\.env(\.(?!example$|sample$|template$)[^/]*)?|id_(rsa|ed25519|ecdsa)|[^/]*\.(pem|p12|pfx|key))$")


def field(text, name):
    m = re.search(rf"^\*\*{re.escape(name)}:\*\*(.*?)(?=^\*\*[A-Z][^*\n]*:\*\*|\Z)", text, re.S | re.M)
    return m.group(1).strip() if m else None


def overlap(a, b):
    """Can one file belong to both? A path that ends in / owns everything below it."""
    a, b = (p + "*" if p.endswith("/") else p for p in (a, b))
    if fnmatch.fnmatchcase(a, b) or fnmatch.fnmatchcase(b, a): return True
    wild = r"[*?\[]"
    if not (re.search(wild, a) and re.search(wild, b)): return False
    (sa, ea), (sb, eb) = ((re.split(wild, p)[0], re.split(r"[*?\]]", p)[-1]) for p in (a, b))
    return (sa.startswith(sb) or sb.startswith(sa)) and (ea.endswith(eb) or eb.endswith(ea))


def lint_tickets(folder):
    errors, tickets, index = [], {}, {}
    for f in sorted(folder.glob("T-*.md")):
        text = f.read_text(encoding="utf-8")
        m = re.match(r"T-\d{3,}(?=-|$)", f.stem)
        if not m: errors.append(f"{f.name}: the name must be T-000.md or T-000-short-name.md"); continue
        tid = m.group()
        if tid in tickets: errors.append(f"{tid} has two files"); continue
        if not re.match(rf"## {tid} [^\s<]", text): errors.append(f"{f.name}: the first line must be '## {tid} <name>'")
        vals = {n: field(text, n) or "" for n in FIELDS}
        errors += [f"{f.name}: '{n}' is missing or empty" for n, v in vals.items() if not v]
        if vals["Lane"] and vals["Lane"].split()[0] not in ("parallel", "serial"): errors.append(f"{f.name}: Lane is parallel or serial")
        if vals["Done when"] and not re.search(r"`[^`<]+`", vals["Done when"]): errors.append(f"{f.name}: 'Done when' names no test in `backticks`")
        owns = re.findall(r"`([^`]+)`", vals["Owns"])
        if vals["Owns"] and not owns: errors.append(f"{f.name}: 'Owns' names no file in `backticks`")
        tickets[tid] = dict(owns=owns, after=set(re.findall(r"T-\d{3,}", vals["Blocked by"])))
    for line in (folder / "README.md").read_text(encoding="utf-8").splitlines():
        m = re.match(r"\|\s*(T-\d{3,})\s*\|.*\|\s*([^|]*?)\s*\|\s*$", line)
        if not m: continue
        if m.group(1) in index: errors.append(f"index: {m.group(1)} is listed twice")
        index[m.group(1)] = m.group(2)
        if not STATE.fullmatch(m.group(2)): errors.append(f"index: {m.group(1)} has the unknown state '{m.group(2)}'")
    errors += [f"{t} has a file but no line in the index" for t in sorted(set(tickets) - set(index))]
    errors += [f"{t} has a line in the index but no file" for t in sorted(set(index) - set(tickets))]
    for t, d in tickets.items():
        errors += [f"{t}: blocked by {b}, which does not exist" for b in sorted(d["after"] - set(tickets))]

    def before(t):
        seen, todo = set(), [t]
        while todo:
            for b in tickets.get(todo.pop(), {}).get("after", ()):
                if b not in seen: seen.add(b); todo.append(b)
        return seen
    order = {t: before(t) for t in tickets}
    errors += [f"{t}: blocked by itself in a circle" for t in tickets if t in order[t]]
    ids = [t for t in sorted(tickets) if index.get(t) not in ("merged", "parked")]
    for i, a in enumerate(ids):
        for b in ids[i + 1:]:
            if a in order[b] or b in order[a]: continue
            hits = [f"{x} / {y}" if x != y else x for x in tickets[a]["owns"] for y in tickets[b]["owns"] if overlap(x, y)]
            if hits: errors.append(f"{a} and {b} can run at the same time but both own {'; '.join(hits)}. Let one wait for the other")
    return errors, len(tickets)


def lint_notes():
    errors = []
    progress, rulings = ROOT / "PROGRESS.md", ROOT / "docs" / "RULINGS.md"
    if progress.is_file():
        n = len(progress.read_text(encoding="utf-8").splitlines())
        if n > 100: errors.append(f"PROGRESS.md has {n} lines. Move history to docs/archive/, aim for 80")
    if rulings.is_file():
        seen = re.findall(r"^\|\s*(R\d+)\s*\|", rulings.read_text(encoding="utf-8"), re.M)
        errors += [f"docs/RULINGS.md: {r} is used twice" for r in sorted({r for r in seen if seen.count(r) > 1})]
    return errors


def project_files():
    """Everything git would take, new files included. Without git: every file."""
    run = subprocess.run(["git", "ls-files", "-co", "--exclude-standard", "-z"], cwd=ROOT, capture_output=True)
    if run.returncode == 0: return sorted({n for n in run.stdout.decode("utf-8", "surrogateescape").split("\0") if n})
    return sorted(str(p.relative_to(ROOT)) for p in ROOT.rglob("*") if p.is_file() and ".git" not in p.parts)


def lint_secrets(extra=()):
    bad = []
    for name in [*project_files(), *extra]:
        p = ROOT / name
        if not p.is_file(): continue
        if SECRET_FILES.search(name): bad.append(f"{name}: files of this kind hold secrets. Put it in .gitignore")
        if p.stat().st_size > 2_000_000: continue
        text = p.read_text(encoding="utf-8", errors="ignore")
        bad += [f"{name}: looks like it holds {what}" for what, s in SECRETS.items() if re.search(s, text)]
        if re.search(r"^<{7} ", text, re.M) and re.search(r"^>{7} ", text, re.M): bad.append(f"{name}: holds a clash that was not settled")
    return bad


if __name__ == "__main__":
    args, count = sys.argv[1:], None
    if args[:1] == ["--secrets"]: errors = lint_secrets(args[1:])
    elif args[:1] == ["--tickets"] and len(args) == 2: errors, count = lint_tickets(Path(args[1]))
    elif args: sys.exit(__doc__)
    else:
        errors, count = lint_tickets(ROOT / "docs" / "tickets")
        errors += lint_notes() + lint_secrets()
    for e in errors: print("  problem:", e)
    if errors: sys.exit("rules: FAILED")
    print("rules: ok" + ("" if count is None else f", {count} tickets"))
