"""The two keys: checked before use, and never in a text that leaves this program."""
import os
import re
from urllib.parse import quote

from . import Refused


def use(name):
    """The key, or None. Keys come from the environment only, never from a file in the project."""
    key = (os.environ.get(name) or "").strip()
    if key and not re.fullmatch(r"[!-~]+", key): raise Refused(f"{name} holds a space, a line break or an odd sign. Set it again. Nothing was sent")
    return key or None


def clean(text):
    """Takes out both keys, whole or in parts, as they are, as Python prints them or as an address holds them, in any case.

    Clean first and cut afterwards: half a key is not found any more."""
    whole = [os.environ.get("FAL_KEY"), os.environ.get("FAL_BILLING_KEY")]
    parts = {p for w in whole if w for v in (w, w.strip()) for p in (v, quote(v, safe=""), repr(v)[1:-1], repr(v.encode())[2:-1], *re.split(r"[\s:]+", v)) if len(p) >= 6}
    for part in sorted(parts, key=len, reverse=True): text = re.sub(re.escape(part), "[key]", text, flags=re.IGNORECASE)
    return text


def clean_all(value):
    """The same for everything inside a record or a ledger line. They are public."""
    if isinstance(value, str): return clean(value)
    if isinstance(value, dict): return {k: clean_all(v) for k, v in value.items()}
    if isinstance(value, (list, tuple)): return [clean_all(v) for v in value]
    return value


def plain_code(code):
    """A short word for the program, or None. Free text from outside is never one."""
    return code if isinstance(code, str) and re.fullmatch(r"[a-z0-9_]{1,60}", code) and clean(code) == code else None


class Clean:
    """Stands before stdout and stderr, the last place a text passes."""

    def __init__(self, stream): self.stream = stream
    def write(self, text): return self.stream.write(clean(text))
    def __getattr__(self, name): return getattr(self.stream, name)
