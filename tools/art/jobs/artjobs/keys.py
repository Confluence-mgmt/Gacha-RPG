"""The two keys: checked before use, and never in a text that leaves this program."""
import os
import re

from . import Refused
import media_config  # noqa: E402  (the Forge)


def use(name):
    """The key, or None. FAL_KEY may also be in the Forge's own settings file."""
    key = (os.environ.get("FAL_BILLING_KEY") or "").strip() if name == "FAL_BILLING_KEY" else media_config.api_key("fal")
    if key and not re.fullmatch(r"[!-~]+", key): raise Refused(f"{name} holds a space, a line break or an odd sign. Set it again. Nothing was sent")
    return key or None


def clean(text):
    """Takes out both keys, whole or in parts, as they are or as Python prints them."""
    whole = [os.environ.get("FAL_KEY"), os.environ.get("FAL_BILLING_KEY"), *media_config.known_secrets()]
    parts = {p for w in whole if w for v in (w, w.strip()) for p in (v, repr(v)[1:-1], repr(v.encode())[2:-1], *re.split(r"[\s:]+", v)) if len(p) >= 6}
    for part in sorted(parts, key=len, reverse=True): text = text.replace(part, "[key]")
    return text


class Clean:
    """Stands before stdout and stderr, the last place a text passes."""

    def __init__(self, stream): self.stream = stream
    def write(self, text): return self.stream.write(clean(text))
    def __getattr__(self, name): return getattr(self.stream, name)
