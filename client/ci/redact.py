#!/usr/bin/env python3
"""Reads a log from its input and prints it with everything secret taken out. The repo and its logs are public.

GitHub hides the exact value of a secret by itself. Unity prints parts and other forms of them (its own command line, half a
serial, the account's address, the machine's number), so this goes first and GitHub's own hiding comes second.
"""
import os, re, sys
import urllib.parse

NAMES = ("UNITY_LICENSE", "UNITY_EMAIL", "UNITY_PASSWORD", "UNITY_SERIAL")
EDGE, END = r"(?<![A-Za-z0-9])", r"(?![A-Za-z0-9])"
SHAPES = [
    (EDGE + r"[A-Z][A-Z0-9](?:-[A-Z0-9]{4}){2,}" + END, "(hidden)"),           # a serial, also half of it or half hidden
    (EDGE + r"(?=[A-Z]*[0-9])[A-Z][A-Z0-9]{21}" + END, "(hidden)"),            # a serial without its dashes
    (r"[\w.+%-]+(?:@|%40)[\w-]+(?:\.[\w-]+)+", "(hidden)"),                    # a mail address
    (r"\beyJ[\w-]{10,}(?:\.[\w-]+)*", "(hidden)"),                            # a session token
    (r"(?<=bearer )\S+", "(hidden)"),
    (r"((?:machine ?id|userid)\W+)\S+", r"\1(hidden)"),
    (r"(-(?:password|username|serial)\s+)\S+", r"\1(hidden)"),
]
LONG = re.compile(r"[A-Za-z0-9+/_=-]{40,}")  # long random text: tokens, signatures, machine numbers


def long_text(match):
    """Keeps the path of one of our files, which compile errors start with. No part of such a path is long itself."""
    text = match.group()
    path = text.startswith(("Assets/", "Packages/")) and all(len(part) < 40 for part in text.split("/"))
    return text if path else "(hidden)"


def forms(value):
    """The value, each line of it, and how it looks inside an address, in JSON or without dashes."""
    for part in {value, value.strip(), *value.splitlines()}:
        part = part.strip()
        if len(part) < 4: continue
        yield from {part, urllib.parse.quote(part, safe=""), part.replace("\\", "\\\\").replace('"', '\\"')}
        if len(part.replace("-", "")) >= 8: yield part.replace("-", "")


def redact(text, env):
    known = sorted({f for n in NAMES if env.get(n) for f in forms(env[n])}, key=len, reverse=True)
    for k in known: text = re.sub(re.escape(k), "(secret)", text, flags=re.I)
    for shape, instead in SHAPES: text = re.sub(shape, instead, text, flags=re.I)
    return LONG.sub(long_text, text)


if __name__ == "__main__":
    sys.stdout.write(redact(sys.stdin.read(), os.environ))
