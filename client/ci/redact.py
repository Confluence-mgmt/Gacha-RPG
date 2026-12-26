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
# "access token pmuZ...": Unity prints the first ten characters, too few for any other rule. After = or in JSON all of it goes. After a
# space only what is no plain word: "the access token is missing" has to stay.
TOKEN = r"(\baccess[ \t_-]{0,9}token"
PLAIN_WORD = r"(?-i:[A-Z]?[a-z]{1,20}|[A-Z]{1,20})(?:'[a-z]{1,2})?(?![\"')\]]?\.\.)[.,;:!?)\]'\"]{0,3}(?:\s|$)"
SHAPES = [(re.compile(shape, re.I), instead) for shape, instead in [
    (SERIAL, "(hidden)"),
    (MAIL, "(hidden)"),
    (r"\beyJ[\w-]{10,}(?:\.[\w-]+)*", "(hidden)"),  # a session token
    (TOKEN + r"(?:[\"']?[ \t]{0,9}=|[\"'][ \t]{0,9}:)[ \t]{0,9}[\"']?)[^\s\"',;<&]+", r"\1(hidden)"),
    (TOKEN + r"[\"']?[ \t]{0,9}:?[ \t]{0,9}(?:\b(?:is|was)[ \t]{1,9})?(?<!\w)[\"'(\[]?)(?![\"'(\[])(?!" + PLAIN_WORD + r")[+/-]?\w\S*", r"\1(hidden)"),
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
GAP = r"(?:[ \t]{0,20}(?:\n|(?:\\{1,4}r)?\\{1,4}n)[ \t]{0,20})?"  # a value can go on in the next line
ENTITY = {'"': "quot", "'": "apos", "<": "lt", ">": "gt"}


def one(char):
    """One character of a value, in every way a log writes it: as it is, for JSON, XML or an address."""
    ways = [r"\\{1,4}u%04x" % int.from_bytes(char.encode("utf-16-be")[i:i + 2], "big") for i in range(0, len(char.encode("utf-16-be")), 2)]
    code = ord(char)
    ways = ["".join(ways), r"&(?:amp;){0,2}#(?:0{0,4}%d|x0{0,4}%x);" % (code, code), "".join("%%(?:25){0,2}%02x" % b for b in char.encode())]
    if char in ENTITY: ways.append("&(?:amp;){0,2}" + ENTITY[char] + ";")
    if char == "&": ways.append("&(?:amp;){1,3}")
    if char == " ": ways.append(r"\+")
    ways.append(re.escape(char) if char.isalnum() else r"\\{0,7}" + re.escape(char))  # three times JSON: seven
    return "(?:" + "|".join(ways) + ")"


def written(value):
    loose = len(value.replace("-", "")) >= 8  # without its dashes too
    parts = []
    for piece in re.findall(r"\\+|[^\\]", value):
        if piece[0] == "\\": parts.append(r"(?:\\{%d,%d}|(?:\\{1,4}u005c|%%(?:25){0,2}5c|&(?:amp;){0,2}#(?:0{0,4}92|x0{0,4}5c);){%d})" % (len(piece), 8 * len(piece), len(piece)))
        elif piece == "-" and loose: parts.append("(?:" + one(piece) + "|[ _\u2010-\u2015])?")
        else: parts.append(one(piece))
    return GAP.join(parts)


def base64_of(data):
    """The characters that stay the same wherever the data stands inside something longer that was packed as base64."""
    for before in range(3):
        packed = base64.b64encode(b"\0" * before + data).decode()
        core = packed[(before * 8 + 5) // 6:(before + len(data)) * 8 // 6]
        if len(core) >= 5:
            yield GAP.join({"+": "[+-]", "/": r"\\?[/_]"}.get(c, c) for c in core) + "[A-Za-z0-9+/_-]{0,4}={0,2}"  # the end, and = packed once more


def packed(value):
    """The value as base64, once or twice, and as hex."""
    for text in {value, value.lower(), value.upper(), value.replace("-", "")}:
        data = text.encode()
        yield from base64_of(data)
        yield from base64_of(base64.b64encode(data).rstrip(b"="))
        yield from base64_of(text.encode("utf-16-le"))
        yield from base64_of(text.encode("utf-16-be"))
        yield r"(?i:(?:0x|\\{1,4}x)?" + r"[ :,-]?(?:0x|\\{1,4}x)?".join("%02x" % b for b in data) + ")"


def known(env, more=()):
    values = {name: env.get(name, "").strip() for name in NAMES}
    for name, value in values.items():
        if 0 < len(value) < 4: sys.exit(f"redact: {name} has fewer than 4 characters. Nothing is shown, because it could not be hidden.")
    values.update(enumerate(more))
    lines = {line.strip() for value in values.values() for line in value.splitlines()}
    lines = sorted((line for line in lines if len(line) >= 4), key=lambda line: (-len(line), line))
    # A licence file has a hundred lines, and packed as base64 it is long enough for RUN.
    single = {value for value in values.values() if value and len(value.splitlines()) == 1}
    return [re.compile(written(line), re.I) for line in lines] + [re.compile(p) for v in sorted(single) for p in sorted(set(packed(v)), key=lambda p: (-len(p), p))]


def hides_login(text):
    """Whether text is base64 of something with a serial or a mail address in it."""
    for start in range(4):
        part = re.sub("=.*", "", text[start:]).replace("-", "+").replace("_", "/")
        try: plain = base64.b64decode(part[:len(part) // 4 * 4]).decode("latin-1")
        except (binascii.Error, ValueError): continue
        if re.search(SERIAL, plain, re.I) or re.search(MAIL, plain, re.I): return True
    return False


def average(found):
    """Letters in a word. Capitals in a row count as words of two, so that random capitals do not look like long words."""
    return sum(map(len, found)) / sum((len(w) + 1) // 2 if w.isupper() else 1 for w in found)


def words(text):
    """Whether text is made of words, like the name of a test. Random text changes between A, a and 1 all the time. In doubt: no."""
    if not re.search("[A-Za-z0-9]", text): return True  # a line of ----- or =====
    if not re.search("[A-Z]", text) and not re.search("[_/]", text): return False
    if sum(c.isdigit() for c in text) > 8 or average(WORD.findall(text)) < 3.3: return False
    for part in re.split("[/+_=-]+", text):
        found = WORD.findall(part)
        if len(part) <= 20 and part != text: continue
        if not re.search("[A-Z]", part) and re.search("[a-z][0-9]+[a-z]|[a-z]{17}", part): return False
        if average(found) < 3 or max(map(len, found)) > 16: return False
        for word in found:  # English words have vowels, and never many of one kind in a row
            if len(word) >= 3 and word[-1].islower() and not re.search("[aeiouy]", word, re.I): return False
            if re.search("[^aeiouy0-9]{6}|[aeiouy]{5}", word, re.I): return False
    return True


def folder(part):
    """Whether part can be a folder or a file in a path. Random text with / in it falls apart into short pieces too."""
    if len(part) > 20: return words(part)
    return len(part) < 8 or average(WORD.findall(part) or [part]) >= 2.4


def long_text(match):
    text = match.group()
    if hides_login(text): return "(hidden)"
    if len(text) < 40 or words(text): return text
    parts = text.split("/")
    return text if FOLDERS & set(parts[:-1]) and all(folder(p) for p in parts) else "(hidden)"


def shorten(text, limit, change):
    """Changes the text with its lines cut at the limit. The end of a cut line goes too: it can be half a value."""
    # The sign for a cut is a character that redact() has taken out everywhere else.
    text = change("\n".join(line if len(line) <= limit else line[:limit] + "\0" for line in text.split("\n")))
    return "\n".join(line[:-TAIL - 1] + " (cut)" if line.endswith("\0") else line for line in text.split("\n"))


def redact(text, env, more=()):
    values = known(env, more)

    def without_values(part):
        for value in values: part = value.sub("(secret)", part)
        return part

    def without_shapes(part):
        part = without_values(part)
        for shape, instead in SHAPES: part = shape.sub(instead, part)
        return RUN.sub(long_text, PLAIN.sub("(hidden)", part))

    text = re.sub(r"\r+\n?", "\n", text.replace("\0", ""))
    text = shorten(text, 5 * LINE, without_values)  # before the colours go: a value can look like one itself
    return shorten(UNSEEN.sub("", COLOUR.sub("", text)), LINE, without_shapes)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stdout.write(redact(sys.stdin.buffer.read().decode("utf-8", "replace"), os.environ))
