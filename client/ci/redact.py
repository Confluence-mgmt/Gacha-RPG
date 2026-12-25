#!/usr/bin/env python3
"""Reads a log from its input and prints it with everything secret taken out. The repo and its logs are public.

GitHub hides the exact value of a secret by itself. Unity prints parts and other forms of them (its own command line, half a
serial, the account's address, the machine's number), so this goes first and GitHub's own hiding comes second.
"""
import os, re, sys
import urllib.parse

NAMES = ("UNITY_LICENSE", "UNITY_EMAIL", "UNITY_PASSWORD", "UNITY_SERIAL")
SHAPES = [
    r"\b[A-Z][A-Z0-9](?:-[A-Z0-9]{4}|-X{4}){2,}\b",                # a serial, also half hidden
    r"[\w.+%-]+(?:@|%40)[\w-]+(?:\.[\w-]+)+",                      # a mail address
    r"\beyJ[\w-]{10,}(?:\.[\w-]+)*",                               # a session token
    r"(?i)(?<=bearer )\S+",
    r"[A-Za-z0-9+/_=-]{40,}(?![\w/.])",                            # long random text: tokens, signatures, machine numbers
    r"(?i)(?<=machine id)\W+\S+", r"(?i)(?<=machineid)\W+\S+", r"(?i)(?<=userid)\W+\S+",
    r"(?i)(?<=-password)\s+\S+", r"(?i)(?<=-username)\s+\S+", r"(?i)(?<=-serial)\s+\S+",
]


def forms(value):
    """The value, each line of it, and how it looks inside an address or JSON."""
    for part in {value, value.strip(), *value.splitlines()}:
        part = part.strip()
        if len(part) < 4: continue
        yield from {part, urllib.parse.quote(part, safe=""), part.replace("\\", "\\\\").replace('"', '\\"')}


def redact(text, env):
    known = sorted({f for n in NAMES if env.get(n) for f in forms(env[n])}, key=len, reverse=True)
    for k in known: text = text.replace(k, "(secret)")
    for s in SHAPES: text = re.sub(s, " (hidden)" if s.startswith("(?i)(?<=") else "(hidden)", text)
    return text


if __name__ == "__main__":
    sys.stdout.write(redact(sys.stdin.read(), os.environ))
