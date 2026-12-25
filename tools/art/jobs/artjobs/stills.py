"""Puts a picture into art-src/ together with its papers, so that a job may use it."""
import re
import shutil

from . import Refused, guard, record


def add(root, unit, name, source, tool, model, prompt, terms_page, terms_read_on, usd, references=(), pretend=False):
    for value, what in ((unit, "unit"), (name, "name")):
        if not re.fullmatch(r"[a-z][a-z0-9_]{0,30}", value): raise Refused(f"{what} is a plain id such as u01 or battle")
    for value, what in ((tool, "tool"), (model, "model"), (prompt, "prompt"), (terms_page, "terms page")):
        if not value.strip(): raise Refused(f"the {what} is missing. Law 8: every asset has its papers")
    if not re.fullmatch(r"\d{4}-\d\d-\d\d", terms_read_on): raise Refused("the day the terms were read is missing, as 2026-12-31")
    if not (0 <= usd < 1000): raise Refused("the cost is in USD, 0 or more")
    folder = root / "art-src" / "units" / unit / "still" / name
    if folder.exists(): raise Refused(f"{folder.relative_to(root)} exists already. Take a new name, or edit the file there and run: change")
    sources = [{"path": r, "sha256": guard.sha256(guard.inside(root, r, "reference"))} for r in references]
    for r in sources: guard.check_picture(root, r["path"], "reference")
    target = folder / f"{name}{source.suffix.lower()}"
    new = folder.with_name(f".{name}.new")
    if new.exists(): raise Refused(f"{new} is left over from a run that was cut off. Look at it and remove it")
    papers = {"schema": "asset.v1", "kind": "still", "unit": unit, "tool": {"name": tool}, "model": model, "prompt": prompt, "date": record.now(),
              "terms": {"page": terms_page, "read_on": terms_read_on}, "references": sources, "cost": {"usd": usd, "state": "stated"},
              "review": None, "changes": [], "pretend": pretend}
    # Checked in a side folder first: a refused picture never reaches its place.
    guard.check_text(" ".join([source.name, tool, model, prompt]), "still")
    for text in guard._hidden_text(source): guard.check_text(text, f"text inside {source.name}")
    new.mkdir(parents=True)
    shutil.copyfile(source, new / target.name)
    record.write(new, {**papers, "file": record.file_of(new / target.name)})
    new.rename(folder)
    return target
