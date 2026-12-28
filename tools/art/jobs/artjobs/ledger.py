"""The ledger of one unit: every reservation of money, one JSON object a line, only ever added to.

A line is written and forced to the disk before the step it speaks of is taken. So after a crash at any point the ledger
says at least as much as happened, never less:

  reserve   the money is taken aside. Written before anything is sent
  note      facts that came later, such as the request number
  commit    how it ended: done, failed, not_sent or unknown. Again with actual_usd when the bill came

Each reservation has one random number that is never used twice. `failed` and `not_sent` are the only ends that give the
money back, and only from `reserved`: what the provider once took stays paid until a bill says otherwise.
"""
import fcntl
import json
import os
import uuid
from datetime import datetime, timezone

from . import Refused, amount, keys, reviewed

ENDS = ("done", "failed", "not_sent", "unknown")
FREE = ("failed", "not_sent")
TORN = b"#torn"


class Ledger:
    def __init__(self, folder, data=None, copy=None):
        """data: a ledger that is only read, from another work folder or from git. Nobody can mend an old commit, so there a damaged line is
        passed over and every reservation that can be read counts. copy: where each line of a paid one is written first."""
        self.folder, self.path, self.data, self.copy = folder, folder / "ledger.jsonl", data, copy

    # ---- reading

    def _lines(self):
        """The objects in the file. Only a last line that a crash cut off may be unreadable: it never took effect."""
        try: data = self.path.read_bytes() if self.data is None else self.data
        except FileNotFoundError: return []
        rows = data.split(b"\n")
        found = []
        for i, row in enumerate(rows):
            if not row.strip(): continue
            try:
                line = json.loads(row)
                if not isinstance(line, dict): raise ValueError
            except ValueError:
                if i == len(rows) - 1 or row.endswith(TORN) or self.data is not None: continue
                raise Refused(f"{self.path.name} of {self.folder.name}: line {i + 1} cannot be read. It may hide money that was spent, so nothing goes on. Mend it: run.sh restore {self.folder.name}") from None
            found.append((i + 1, line))
        return found

    def entries(self):
        """{number: what is known of it now}"""
        found = {}
        for number, line in self._lines():
            event, key = line.get("event"), line.get("id")
            facts = {k: v for k, v in line.items() if k not in ("event", "id", "at")}
            if event == "reserve" and isinstance(key, str) and isinstance(line.get("jobDir"), str):
                # The same line twice (joined branches) is one reservation.
                if key not in found: found[key] = {**facts, "status": "reserved", "reservedAt": line.get("at")}
            elif event in ("note", "commit") and key in found:
                # Checked when written. Checked again here, for a file that was joined or edited by hand.
                if event == "commit" and facts.get("status") in FREE and found[key]["status"] not in ("reserved", *FREE): facts.pop("status")
                found[key].update(facts)
            elif self.data is None: raise Refused(f"{self.path.name} of {self.folder.name}: line {number} makes no sense here. Nothing goes on until it is mended: run.sh restore {self.folder.name}")
        return found

    # ---- writing

    def _append(self, event, key, facts, check=None):
        """The one place where the file is written, so here every text loses a key that somebody may have quoted."""
        facts = keys.clean_all({k: v for k, v in facts.items() if k != "code"}) | ({"code": keys.plain_code(facts["code"]) or "odd_code"} if facts.get("code") is not None else {})
        line = json.dumps({"event": event, "id": key, "at": datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"), **facts}, ensure_ascii=False, allow_nan=False)
        new = not self.path.exists()
        self.folder.mkdir(parents=True, exist_ok=True)
        with open(self.path, "a+b") as file:
            fcntl.flock(file, fcntl.LOCK_EX)
            if check: check(self.entries())
            file.seek(0)
            tail = file.read().rsplit(b"\n", 1)[-1]
            before = b""
            if tail:
                # A crash cut the last line. Nothing is taken out: it gets a mark and stays. A crash in the middle of
                # this leaves again a last line without an end, so the next writer does the same.
                try: json.loads(tail); before = b"\n"
                except ValueError: before = TORN + b"\n"
            if self.copy: reviewed.add(self.copy, line.encode())
            file.write(before + line.encode() + b"\n")
            file.flush()
            os.fsync(file.fileno())
        if new: self._keep_name()

    def _keep_name(self):
        """A new file survives a power cut only when its folders are on the disk as well."""
        for folder in (self.folder, self.folder.parent):
            handle = os.open(folder, os.O_RDONLY)
            try: os.fsync(handle)
            finally: os.close(handle)

    def reserve(self, facts):
        """Takes the money aside. Gives the number of the reservation."""
        if not isinstance(facts.get("jobDir"), str): raise Refused("a reservation names its folder")
        amount(facts.get("reservedUsd"), "the money to reserve")
        key = uuid.uuid4().hex
        self._append("reserve", key, facts)
        return key

    def _known(self, key, status=None):
        def check(entries):
            if key not in entries: raise Refused(f"the ledger has no reservation {key}")
            now = entries[key]["status"]
            if status == "reserved" and now != "reserved": raise Refused(f"reservation {key} has ended as {now} and is not opened again")
            if status in FREE and now not in ("reserved", *FREE): raise Refused(f"reservation {key} is {now}: the provider took it, so it is not free any more. Only a bill changes that")
        return check

    def note(self, key, **facts):
        self._append("note", key, facts, self._known(key, "reserved"))
        return self.entries()[key]

    def commit(self, key, status, actual_usd=None, **facts):
        if status not in ENDS: raise Refused(f"a reservation ends as one of {', '.join(ENDS)}, not as {status}")
        if actual_usd is not None: facts["actualUsd"] = amount(actual_usd, "the bill")
        self._append("commit", key, {"status": status, **facts}, self._known(key, status))
        return self.entries()[key]
