#!/usr/bin/env python3
"""Reads a log from its input and prints it with everything secret taken out. The repo and its logs are public.

GitHub hides the exact value of a secret by itself. Unity prints parts and other forms of them (its own command line, half a
serial, the account's address, the machine's number), so this goes first and GitHub's own hiding comes second.
Every repeat in a pattern has an upper limit, or cannot start again inside itself: a strange log must not stop the job.
"""
import base64, binascii, os, re, sys

NAMES = ("UNITY_LICENSE", "UNITY_EMAIL", "UNITY_PASSWORD", "UNITY_SERIAL")
EDGE, END = r"(?<![A-Za-z0-9])", r"(?![A-Za-z0-9])"
SERIAL = EDGE + r"[A-Z][A-Z0-9](?:-[A-Z0-9]{4}){2,}" + END  # also half of it, or half hidden
MAIL = r"[\w.+%-]{1,64}(?:@|%40|\\u0040|&#64;|&#x40;)(?:[\w-]{1,63}\.){1,8}[A-Z]{2,24}"  # name@1.20.2 is a package, no address
SHAPES = [(re.compile(shape, re.I), instead) for shape, instead in [
    (SERIAL, "(hidden)"),
    (MAIL, "(hidden)"),
    (r"\beyJ[\w-]{10,}(?:\.[\w-]+)*", "(hidden)"),  # a session token
    (r"(\bbearer\s{1,9})\S+", r"\1(hidden)"),
    # Always after a sign, and after a space only when there is a digit: "'userId' does not exist" is a compile error.
    (r"((?:machine ?id|userid)[\"']?\s{0,9}(?:value\s{0,9})?[:=>]\s{0,9})[^\s<]+", r"\1(hidden)"),
    (r"((?:machine ?id|userid)\W{1,9}(?:value\W{1,9})?)(?=\S{0,80}\d)\S+", r"\1(hidden)"),
    (r"((?<!\w)-(?:password|username|serial)(?:\s{1,9}|=))(?:\"[^\"\n]*\"|'[^'\n]*'|\S+)", r"\1(hidden)"),
]]
# A serial without its dashes. All in one case: a name of 22 characters has both.
PLAIN = re.compile(EDGE + r"(?=[A-Za-z]*[0-9])(?:[A-Z][A-Z0-9]{21}|[a-z][a-z0-9]{21})" + END)
RUN = re.compile(r"[A-Za-z0-9+/_=-]{20,}")
WORD = re.compile(r"[A-Z]?[a-z]+|[A-Z]+(?![a-z])|[0-9]+")
FOLDERS = {"Assets", "Packages", "ProjectSettings", "Library"}

COLOUR = re.compile(r"(?:\x1b|\\u001b|\\x1b|\\033|\\e)\[[0-?]{0,32}[ -/]{0,4}[@-~]|\x9b[0-?]{0,32}[@-~]|\x1b\][^\x07\x1b\n]*(?:\x07|\x1b\\)?", re.I)
UNSEEN = re.compile("[\x00-\x08\x0b-\x1f\x7f-\x9f\u00ad\u200b-\u200f\u2028-\u202e\u2060-\u2064\ufeff]")
LINE, TAIL = 4000, 1000  # longer lines are cut, and the tail goes too: it could end in the middle of a value
GAP = r"(?:[ \t]{0,20}(?:\n|\\r\\n|\\n)[ \t]{0,20})?"  # a value can go on in the next line
ENTITY = {'"': "quot", "'": "apos", "<": "lt", ">": "gt"}


def one(char):
    """One character of a value, in every way a log writes it: as it is, for JSON, XML or an address."""
    ways = [r"\\{1,4}u%04x" % int.from_bytes(char.encode("utf-16-be")[i:i + 2], "big") for i in range(0, len(char.encode("utf-16-be")), 2)]
    code = ord(char)
    ways = ["".join(ways), r"&(?:amp;){0,2}#(?:0{0,4}%d|x0{0,4}%x);" % (code, code), "".join("%%(?:25){0,2}%02x" % b for b in char.encode())]
    if char in ENTITY: ways.append("&(?:amp;){0,2}" + ENTITY[char] + ";")
    if char == "&": ways.append("&(?:amp;){1,3}")
    if char == " ": ways.append(r"\+")
    ways.append(re.escape(char) if char.isalnum() else r"\\{0,3}" + re.escape(char))
    return "(?:" + "|".join(ways) + ")"


def written(value):
    loose = len(value.replace("-", "")) >= 8  # without its dashes too
    parts = []
    for piece in re.findall(r"\\+|[^\\]", value):
        if piece[0] == "\\": parts.append(r"(?:\\{%d,%d}|(?:\\{1,4}u005c|%%(?:25){0,2}5c|&(?:amp;){0,2}#(?:0{0,4}92|x0{0,4}5c);){%d})" % (len(piece), 4 * len(piece), len(piece)))
        elif piece == "-" and loose: parts.append("(?:" + one(piece) + "|[ _\u2010-\u2015])?")
        else: parts.append(one(piece))
    return GAP.join(parts)


def base64_of(value):
    """The characters that stay the same wherever the value stands inside a longer text that was packed as base64."""
    for text in {value, value.lower(), value.upper(), value.replace("-", "")}:
        data = text.encode()
        for before in range(3):
            packed = base64.b64encode(b"\0" * before + data).decode()
            whole = (before + len(data)) * 8 // 6
            core = packed[(before * 8 + 5) // 6:whole]
            if len(core) >= 5:
                yield GAP.join({"+": "[+-]", "/": r"\\?[/_]"}.get(c, c) for c in core) + "[A-Za-z0-9+/_-]?={0,2}"


def known(env):
    lines = {line.strip() for name in NAMES for line in env.get(name, "").splitlines()}
    lines = sorted((line for line in lines if len(line) >= 4), key=len, reverse=True)
    # A licence file has a hundred lines, and packed as base64 it is long enough for RUN.
    single = {env[name].strip() for name in NAMES if len(env.get(name, "").strip()) >= 4 and len(env[name].splitlines()) == 1}
    return [re.compile(written(line), re.I) for line in lines] + [re.compile(p) for value in sorted(single) for p in sorted(set(base64_of(value)), key=len, reverse=True)]


def hides_login(text):
    """Whether text is base64 of something with a serial or a mail address in it."""
    for start in range(4):
        part = re.sub("=.*", "", text[start:]).replace("-", "+").replace("_", "/")
        try: plain = base64.b64decode(part[:len(part) // 4 * 4]).decode("latin-1")
        except (binascii.Error, ValueError): continue
        if re.search(SERIAL, plain, re.I) or re.search(MAIL, plain, re.I): return True
    return False


def words(text):
    """Whether text is made of words, like the name of a test. Random text changes between A, a and 1 all the time."""
    found = WORD.findall(text)
    if sum(c.isupper() for c in text) > 0.45 * len(text): return False
    return not found or (sum(map(len, found)) >= 3.3 * len(found) and max(map(len, found)) <= 20 and sum(c.isdigit() for c in text) <= 8)


def long_text(match):
    text = match.group()
    if hides_login(text): return "(hidden)"
    if len(text) < 40 or words(text): return text
    parts = text.split("/")
    return text if FOLDERS & set(parts[:-1]) and all(len(p) <= 20 or words(p) for p in parts) else "(hidden)"


def redact(text, env):
    text = UNSEEN.sub("", COLOUR.sub("", text.replace("\r\n", "\n").replace("\r", "\n")))
    # The sign for a cut is a character that UNSEEN has just taken out everywhere else.
    text = "\n".join(line if len(line) <= LINE else line[:LINE] + "\0" for line in text.split("\n"))
    for value in known(env): text = value.sub("(secret)", text)
    for shape, instead in SHAPES: text = shape.sub(instead, text)
    text = RUN.sub(long_text, PLAIN.sub("(hidden)", text))
    return "\n".join(line[:-TAIL - 1] + " (cut)" if line.endswith("\0") else line for line in text.split("\n"))


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stdout.write(redact(sys.stdin.buffer.read().decode("utf-8", "replace"), os.environ))
