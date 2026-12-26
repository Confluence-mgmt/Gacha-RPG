"""The keys: checked before use, and never in a text that leaves this program."""
import os
import re
from urllib.parse import quote

from . import Refused

NAMES = ("FAL_KEY", "FAL_BILLING_KEY", "PIXELLAB_KEY")


def use(name):
    """The key, or None. Keys come from the environment only, never from a file in the project.

    It may be a stand-in: where a proxy adds the real key on the way out, the variable holds any word. So no form is asked for."""
    key = (os.environ.get(name) or "").strip()
    if key and not re.fullmatch(r"[!-~]+", key): raise Refused(f"{name} holds a space, a line break or an odd sign. Set it again. Nothing was sent")
    return key or None


def _stand_in(key):
    """A plain short word such as "dummy" or "set-by-proxy" is no secret. Taking it out would tear holes into our records."""
    return re.fullmatch(r"[A-Za-z]+([ ._-][A-Za-z]+)*", key.strip()) is not None and len(key.strip()) <= 24


def clean(text):
    """Takes out all keys, whole or in parts, as they are, as Python prints them or as an address holds them, in any case.

    Clean first and cut afterwards: half a key is not found any more."""
    whole = [w for w in map(os.environ.get, NAMES) if w and not _stand_in(w)]
    parts = {p for w in whole for v in (w, w.strip()) for p in (v, quote(v, safe=""), repr(v)[1:-1], repr(v.encode())[2:-1], *re.split(r"[\s:]+", v)) if len(p) >= 6}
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
