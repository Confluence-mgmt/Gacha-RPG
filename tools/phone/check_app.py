#!/usr/bin/env python3
"""Looks through the finished files of the app before anybody gets them. The repo is public, so EVERYBODY can download what the job hands over.

  python3 -I tools/phone/check_app.py <folder with game.apk and game.aab> <new folder> <test|store> <number of the build>

1. Unpacks them, all of it, and searches for keys: every value of the Unity login in every form that client/ci/redact.py knows, whatever gitleaks
   finds (tools/hygiene), and files that sign something. The place is said and what the find looks like, never the value.
2. What Google asks of a new app: 64-bit ARM, API level 36, room for memory pages of 16 KB.
   https://developer.android.com/google/play/requirements/target-sdk  https://developer.android.com/guide/practices/page-sizes
3. That Gradle took over the manifests of our own libraries, which it can leave out without a word: no backup, and the window for saving a file.
   https://developer.android.com/identity/data/autobackup
4. A test build has its own id, the throwaway key, the fight without a server and the way to a server at home. A build for the store has none of the four, and no address without TLS.
One fault in a file, and neither goes to the new folder: they come out of the same commit.
Needs UNITY_EMAIL, UNITY_PASSWORD and the serial like client/ci/handover.py, and the Android part of Unity (install-android.sh) for Google's own tools.
"""
import bisect, ctypes, hashlib, io, os, re, shutil, struct, subprocess, sys, tempfile, zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "client/ci"), str(ROOT / "tools/hygiene")]
import handover, hygiene, redact, serial  # files of ours

FILES = ("game.apk", "game.aab")
TARGET, OLDEST, PAGE = 36, 29, 16384
TEST_ID = ".test"  # BuildOrder.TestId ends so
FIGHT = b"TestBuildFeature"  # its class. IL2CPP keeps the names of classes as plain text
HOUSE = b"HouseServer"  # the same for the way to a server at home, which speaks http: client/Assets/Game/Net/Logic/HouseServer.cs
ROBOT = b"RobotRunner"  # what lets our robot play the app for Linux (client/Assets/Game/Robot). No phone may have it, a tester's neither
PLAIN = re.compile(rb'"server"\s*:\s*"http:')  # app-settings.json, which a build takes in as it is
DEBUG_KEY = "CN=Android Debug"
RULES = ("cloud-backup", "device-transfer")  # phone_folder_rules.xml in client/Assets/Plugins/PhoneFolder. A part that is missing means "everything"
PLACES = {far + near for far in ("", "device_") for near in ("root", "file", "database", "sharedpref")} | {"external"}
WINDOW = "com.game.handover.HandOverActivity"  # client/Assets/Plugins/HandOver
TEXT, WIDE = re.compile(rb"[\t\x20-\x7e]{6,}"), re.compile(rb"(?:[\x20-\x7e]\0){6,}")  # one byte for a letter, and two
# All texts and names of our program, as IL2CPP writes them. Unity 6000.3 writes version 39 of it: a head with 31 parts, each with its place, its size and its count.
# Looked up in two readers of this file, nothing copied: https://github.com/SamboyCoding/Cpp2IL (LibCpp2IL/Metadata, MIT) and https://github.com/LukeFZ/Il2CppInspectorRedux (AGPL).
PROGRAM, MAGIC, VERSION, PARTS = "global-metadata.dat", 0xFAB11BAF, 39, 31
APART = b"\n\1\n"  # between two texts. A line alone is not enough: many a rule goes on over the ends of lines. No rule takes this for a value
# What a find may be told to stand behind: these words and no other. What stands before a value can be a value too, or the name of a person.
TOLD = {"key", "apikey", "api", "token", "secret", "password", "passwd", "pass", "pwd", "auth", "authorization", "access", "credential", "credentials", "creds", "bearer", "client", "private"}
# Finds that are there only because two harmless texts of the program lie side by side. {(rule, start of the SHA-256 as the log told it): why it is no key}.
# One passes only while every text it goes over is public. For texts of other makers' packages: harmless() lets through the rest by itself.
NEIGHBOURS = {}
OURS, UNITYS = "our own ", ("Unity's ", "the package com.unity.")  # how public() names the places that harmless() trusts


class Fault(Exception): pass


def unlz4(data, size):
    """One block, by the library that every Ubuntu has (systemd needs it). Python itself has none."""
    out = ctypes.create_string_buffer(size)
    if ctypes.CDLL("liblz4.so.1").LZ4_decompress_safe(data, out, len(data), size) != size: raise Fault("a packed block of Unity cannot be read")
    return out.raw


def unbundle(data):
    """The content of data.unity3d, Unity's own archive ("UnityFS"): a head, a list of blocks, the blocks."""
    def unpack(raw, size, how):
        if how & 63 == 0: return raw
        if how & 63 in (2, 3): return unlz4(raw, size)
        raise Fault(f"an archive of Unity is packed in a way nobody here knows: {how & 63}")
    try:
        at = 8 + 4
        for _ in range(2): at = data.index(b"\0", at) + 1  # two versions, as words
        version = struct.unpack_from(">I", data, 8)[0]
        _, packed, size, flags = struct.unpack_from(">QIII", data, at)
        at += 20
        if version >= 7: at = -(-at // 16) * 16
        if flags & 128: table = data[len(data) - packed:]
        else: table, at = data[at:at + packed], at + packed
        if flags & 512: at = -(-at // 16) * 16
        table, out = unpack(table, size, flags), []
        for i in range(struct.unpack_from(">I", table, 16)[0]):
            size, packed, how = struct.unpack_from(">IIH", table, 20 + 10 * i)
            if at + packed > len(data): raise Fault("an archive of Unity ends in the middle")
            out.append(unpack(data[at:at + packed], size, how)); at += packed
        return b"".join(out)
    except (struct.error, ValueError) as error: raise Fault(f"an archive of Unity cannot be read: {error}")


def contents(name, data):
    """(name, bytes) of everything inside, also of an archive in an archive."""
    yield name, data
    if data[:4] == b"PK\3\4":
        try:
            with zipfile.ZipFile(io.BytesIO(data)) as packed:
                for one in packed.infolist():
                    if not one.is_dir(): yield from contents(f"{name}/{one.filename}", packed.read(one))
        except (zipfile.BadZipFile, RuntimeError, NotImplementedError) as error: raise Fault(f"{name} cannot be unpacked: {error}")
    elif data[:8] == b"UnityFS\0": yield name + "/unpacked", unbundle(data)
    elif data[:2] == b"\x1f\x8b" or data[:6] == b"\xfd7zXZ\0" or data[:4] == b"\x28\xb5\x2f\xfd": raise Fault(f"{name} is packed (gzip, xz or zstd), and nobody looked into it")


def words(data):
    """What can be read in it, piece by piece. Text of two bytes for a letter too. Other letters than those of English: keys() looks for the bytes."""
    return TEXT.findall(data) + wide(data)


def wide(data):
    return [piece[::2] for piece in WIDE.findall(data)]


def program(data):
    """Where the texts of our program lie in global-metadata.dat: ([begin of the first, of the second, ..., end of the last], begin of the names, their end).
    The texts lie one behind the other with nothing between them, sorted. Read as one line, "...Key:" runs into the next text, and that looks like a key."""
    try:
        magic, version = struct.unpack_from("<II", data)
        if magic != MAGIC: raise Fault(f"{PROGRAM} does not begin as it should")
        if version != VERSION: raise Fault(f"{PROGRAM} has version {version}, and only {VERSION} is known here")
        parts, end = [struct.unpack_from("<III", data, 8 + 12 * i) for i in range(PARTS)], 8 + 12 * PARTS
        if parts[0][0] != end: raise Fault(f"{PROGRAM} has a head of another length")
        for at, size, _ in parts:
            if at < end or at + size > len(data): raise Fault(f"{PROGRAM} is cut off, or its parts do not lie one behind the other")
            end = at + size
        (table, size, count), (texts, length, _), (names, named, _) = parts[:3]
        if size != 4 * count: raise Fault(f"{PROGRAM} counts its texts in another way")
        starts = struct.unpack_from(f"<{count}I", data, table)
        if not count or starts[0] or any(a > b for a, b in zip(starts, (*starts[1:], length))): raise Fault(f"{PROGRAM} has a table of texts that is not right")
    except struct.error as error: raise Fault(f"{PROGRAM} cannot be read: {error}")
    return [texts + start for start in starts] + [texts + length], names, names + named


def alone(data):
    """The pieces of global-metadata.dat: each text, each name, and whatever lies around them. No byte is left out."""
    cuts, names, end = program(data)
    yield data[:cuts[0]]
    for a, b in zip(cuts, cuts[1:]): yield data[a:b]
    yield data[cuts[-1]:names]
    yield from data[names:end].split(b"\0")
    yield data[end:]


def across(data, match):
    """The numbers of the texts over which a find goes that shows only when the file is read as it lies there."""
    cuts, _, _ = program(data)
    runs = [(m.start(), 1, m[0]) for m in TEXT.finditer(data)] + [(m.start(), 2, m[0][::2]) for m in WIDE.finditer(data)]
    line, begins, out = b"\n".join(run for *_, run in runs), [0], set()
    for *_, run in runs: begins.append(begins[-1] + len(run) + 1)
    def place(at):
        i = bisect.bisect_right(begins, at) - 1
        return runs[i][0] + runs[i][1] * (at - begins[i])
    match, at, outside = match.strip().encode(), -1, False
    while match and (at := line.find(match, at + 1)) >= 0:
        first, last = place(at), place(at + len(match) - 1)
        if first <= last < cuts[-1] and first >= cuts[0]: out.update(range(bisect.bisect_right(cuts, first) - 1, bisect.bisect_right(cuts, last)))
        else: outside = True
    return [i for i in sorted(out) if cuts[i] < cuts[i + 1]], cuts, outside


def harmless(rule, texts, places):
    """Does a find across texts give away nothing? Then everybody can read each of them, whole, in Unity's own files or in our public repo.
    Only for the rule that takes any word behind "key" for one, and never when a text of our own could be a key by itself: 16 signs in a row with a digit among them. by_chance() is made for something else and knows too few."""
    ours = lambda text: not any(re.search("[0-9]", run) for run in re.findall(r"[\w.=+/-]{16,}", text))
    return rule == "generic-api-key" and all(places[text].startswith(UNITYS) or places[text].startswith(OURS) and ours(text.decode()) for text in texts)


def texts_of(library):
    """The texts in a .dll, each as it is written there: a part called #US, and in it a length, the text with two bytes for a letter, one byte more.
    ECMA-335, II.24.2: https://ecma-international.org/publications-and-standards/standards/ecma-335/"""
    try:
        root = library.index(b"BSJB")
        at = root + 16 + struct.unpack_from("<I", library, root + 12)[0] + 4
        for _ in range(struct.unpack_from("<H", library, at - 2)[0]):
            place, size = struct.unpack_from("<II", library, at)
            end = library.index(b"\0", at + 8)
            if library[at + 8:end] == b"#US": return library[root + place:root + place + size]
            at = at + 8 + (end - at - 8) // 4 * 4 + 4
    except (ValueError, struct.error): pass  # no library of .NET
    return b""


def in_library(heap, text):
    """Is this one of the texts of that part, a whole one?"""
    wanted, at = text.encode("utf-16-le"), 1
    if wanted not in heap: return False
    while at < len(heap):
        size, more = heap[at], 1
        if size >= 192: size, more = int.from_bytes(heap[at:at + 4], "big") & 0x1FFFFFFF, 4
        elif size >= 128: size, more = int.from_bytes(heap[at:at + 2], "big") & 0x3FFF, 2
        if size == len(wanted) + 1 and heap[at + more:at + more + size - 1] == wanted: return True
        at += more + size
    return False


def public(texts, places, own):
    """{text: where everybody can read it}, for whole texts only. places: {who it comes from: folder}, their .dll and .cs. own: our repo, as its commit has it, not as the build left it."""
    out, wanted = {}, {}
    for raw in texts:
        try: text = raw.decode()
        except UnicodeDecodeError: continue
        wanted[raw] = text, '"' + "".join({"\\": "\\\\", '"': '\\"', "\n": "\\n", "\r": "\\r", "\t": "\\t", "\0": "\\0"}.get(letter, letter) for letter in text) + '"'
    for raw, (_, quoted) in wanted.items():
        done = subprocess.run(["git", "-C", str(own), "grep", "-lF", "-e", quoted, "HEAD", "--", "*.cs"], capture_output=True, text=True)
        if done.returncode == 0: out[raw] = "our own " + done.stdout.split("\n")[0].partition(":")[2]
    for who, folder in places.items():
        for file in sorted(folder.rglob("*")):
            if len(out) == len(wanted): return out
            if file.suffix not in (".dll", ".cs") or not file.is_file(): continue
            data = file.read_bytes()
            heap = texts_of(data) if file.suffix == ".dll" else b""
            for raw, (text, quoted) in wanted.items():
                if raw not in out and (in_library(heap, text) if file.suffix == ".dll" else quoted.encode() in data): out[raw] = f"{who} {file.relative_to(folder)}"
    return out


def by_chance(value):
    """Is a part of it so clearly made by a machine that nobody finds it by trying? Better one too few: it only decides whether a hash is told."""
    if any(len(set(part)) >= 10 and re.search("[0-9]", part) and re.search("[a-fA-F]", part) for part in re.findall("[0-9a-f]{32,}|[0-9A-F]{32,}", value)): return True
    kind = lambda letter: letter.isdigit() + 2 * letter.isupper()
    return any(len({*map(kind, part)}) == 3 and not re.search("[a-z]{5}|[A-Z]{5}", part) and 2 * sum(kind(a) != kind(b) for a, b in zip(part, part[1:])) >= len(part) for part in re.findall("[A-Za-z0-9]{24,}", value))


def print_of(find):
    return hashlib.sha256((find["Secret"] or find["Match"]).encode()).hexdigest()[:12]


def about(find, login=False, known=False):
    """What a find of gitleaks looks like, for a log that everybody can read. The value itself is never in it.
    login: a value of the login is in the app. known: the whole of the find is public anyway."""
    value = find["Secret"] or find["Match"]
    parts = re.findall("[A-Z]?[a-z]+|[A-Z]+(?![a-z])", find["Match"].partition(value)[0])
    word = next((part.lower() for part in reversed(parts) if part.lower() in TOLD), "")
    kinds = [kind for kind, letters in (("capitals", "[A-Z]"), ("small letters", "[a-z]"), ("digits", "[0-9]"), ("other signs", "[^A-Za-z0-9]")) if re.search(letters, value)]
    # The hash of a word that a person made up is as good as the word: whoever tries enough words finds it.
    guess = login or re.match("password|curl-auth", find["RuleID"]) or not (known or by_chance(value))
    size = f"{len(value)} long" if len(value) >= 16 else "under 16 long"
    return f"after {word or 'no word that can be told'}, {size}, {', '.join(kinds)}, " + ("no hash, because it could be guessed" if guess else f"sha256 {print_of(find)}")


def keys(files, env, own, shipped=None, look_up=lambda texts: {}, near=None):
    """The places with a key in [(name, bytes)]. shipped: the pieces of text that Unity itself puts into a library of this name, for everybody.
    In its libunity.so gitleaks takes one for a key. The login is looked for in there all the same.
    near(name, find): more words on a find, such as what lies around it. They must not show it.
    global-metadata.dat is read twice: each text alone, and as it lies there. A find of the second kind stops too, unless it is harmless(). look_up(texts) says which of its texts are public."""
    values = redact.known({**env, "UNITY_LICENSE": ""}, own)
    plain = [line.strip().encode(way) for value in [env.get(n, "") for n in redact.NAMES] + own for line in value.splitlines() if len(line.strip()) >= 8 for way in ("utf-8", "utf-16-le")]
    found, login, programs, seen, again = [], False, {}, set(), []
    with tempfile.TemporaryDirectory() as temp:
        tool = hygiene.get_gitleaks(Path(temp))
        pile, lying = hygiene.Pile(Path(temp, "words")), hygiene.Pile(Path(temp, "lying"))
        for name, data in files:
            if hygiene.SIGNING.search(name): found.append(f"{name}: a file that signs")
            pieces = words(data)
            text = b"\n".join(pieces)
            shown = text.decode("utf-8", "replace")
            if any(value in data for value in plain) or any(value.search(shown) or value.search(name) for value in values): login = True; found.append(f"{name}: a value of the login or the licence")
            if Path(name).name == PROGRAM or data[:4] == struct.pack("<I", MAGIC):
                programs[name] = data
                lying.add(name, name, 1, text)
                _, names, end = program(data)
                text = APART.join(filter(None, [b"\n".join(words(piece)) for piece in alone(data)] + wide(data[names:end])))
            else: text = b"\n".join(piece for piece in pieces if piece not in (shipped or {}).get(Path(name).name, ()))
            pile.add(name, name, 1, text)

        def tell(where, find):
            seen.add((where, find["RuleID"], find["Secret"]))
            return about(find, login) + (f"; {near(where, find)}" if near else "")

        def tell_across(where, find):
            if {(where, find["RuleID"], find["Secret"]), (where, find["RuleID"], find["Match"], "let through")} & seen: return None
            data = programs[where]
            numbers, cuts, outside = across(data, find["Match"])
            parts = [data[cuts[i]:cuts[i + 1]] for i in numbers[:20]]
            places = look_up(parts) if parts else {}
            known = bool(parts) and len(parts) == len(numbers) and all(part in places for part in parts)
            passes = known and not login and not outside and ((find["RuleID"], print_of(find)) in NEIGHBOURS or harmless(find["RuleID"], parts, places))
            texts = [f"text {i} ({len(part) if len(part) >= 16 else 'under 16'} long, {'public, ' + places[part] if part in places else 'NOT FOUND in anything public'})" for i, part in zip(numbers, parts)]
            said = f"only across texts: {about(find, login, known)}; " + ("; ".join(texts) or "it lies in no text of the program") + (f"; {len(numbers) - 20} more" if len(numbers) > 20 else "") + ("; it lies outside the texts too" if numbers and outside else "")
            if not passes: return said
            seen.add((where, find["RuleID"], find["Match"], "let through"))
            print("check_app: " + redact.redact(f"{where}: {find['RuleID']}: let through, everybody can read each of its texts: {said}", env, own), flush=True)
            # gitleaks reads on only behind a find. A real one can begin inside of this one: look once more from its value on.
            line, match = b"\n".join(words(data)), find["Match"].strip()
            again.extend((where, line[m.start() + max(match.find(find["Secret"]), 0):][:2000]) for m in re.finditer(re.escape(match.encode()), line))
            return None

        found += pile.scan(tool, tell)
        if programs: found += lying.scan(tool, tell_across)
        while again:
            lying = hygiene.Pile(Path(tempfile.mkdtemp(dir=temp)))
            for i, (name, text) in enumerate(again): lying.add(f"{name} {i}", name, 1, text)
            again.clear()
            found += lying.scan(tool, tell_across)
        return [find.strip() for find in found]


def libraries(names):
    """{architecture: ...} of every library, wherever it lies in an .apk or an .aab."""
    return {m[1] for m in (re.search(r"(?:^|/)lib/([^/]+)/[^/]+\.so$", name) for name in names) if m}


def page_sizes(data):
    """The alignment of each part of a library that is loaded (ELF, 64 bit)."""
    if data[:5] != b"\x7fELF\2": raise Fault("a library is not for 64 bit")
    start, = struct.unpack_from("<Q", data, 32)
    size, count = struct.unpack_from("<HH", data, 54)
    return [struct.unpack_from("<Q", data, start + i * size + 48)[0] for i in range(count) if struct.unpack_from("<I", data, start + i * size)[0] == 1]


def asked(manifest, files, kind, number):
    """What is wrong with (id, number, oldest, target, debuggable), as Google and we want it."""
    app, own, oldest, target, debuggable = manifest
    if app.endswith(TEST_ID) != (kind == "test"): yield f"its id is {app}, and that is not one for a {kind} build"
    if own != number: yield f"it says that it is number {own}, and this is {number}"
    if target < TARGET: yield f"it is made for API level {target}, and Google Play asks for {TARGET}"
    if oldest != OLDEST: yield f"its oldest Android is API level {oldest}, and ours is {OLDEST}"
    if debuggable: yield "it can be debugged, and Google Play refuses that"
    kinds = libraries(name for name, _ in files)
    if kinds != {"arm64-v8a"}: yield f"its libraries are for {sorted(kinds) or 'nothing'}, and not for 64-bit ARM alone"
    for name, data in files:
        if name.endswith(".so") and min(page_sizes(data), default=0) < PAGE: yield f"{name} has no room for memory pages of 16 KB"
    if any(FIGHT in data for _, data in files) != (kind == "test"): yield "the fight without a server is " + ("missing" if kind == "test" else "in it")
    if any(HOUSE in data for _, data in files) != (kind == "test"): yield "the way to a server at home, without TLS, is " + ("missing" if kind == "test" else "in it")
    if any(ROBOT in data for _, data in files): yield "the robot of tools/robot is in it"
    if kind == "store" and any(PLAIN.search(data) for _, data in files): yield "its server has no TLS: the address begins with http:"


def run(*command):
    done = subprocess.run([str(part) for part in command], capture_output=True, text=True)
    if done.returncode: raise Fault(f"{Path(command[2] if command[1] == '-jar' else command[0]).name} refuses it: {(done.stdout + done.stderr).strip()[-600:]}")
    return done.stdout


def one(text, pattern):
    found = re.findall(pattern, text)
    if len(found) != 1: raise Fault(f"its manifest has {len(found)} times {pattern}")
    return found[0]


def tree(said):
    """[(element, {attribute: value})] of what aapt2 says about a packed XML file."""
    out = []
    for line in said.splitlines():
        if m := re.match(r"\s*E: (\S+)", line): out.append((m[1], {}))
        elif (m := re.match(r'\s*A: (?:\S*:)?(\w+)(?:\(0x\w+\))?=(?:"([^"]*)"|(\S+))', line)) and out: out[-1][1][m[1]] = m[2] if m[3] is None else m[3]
    return out


def private(manifest, rules, kind="store"):
    """What is wrong with (the manifest, the file that its dataExtractionRules name), both as from tree()."""
    app = next((has for what, has in manifest if what == "application"), {})
    if app.get("allowBackup") != "false": yield "its manifest does not forbid the backup"  # all that Android 10 and 11 look at
    # Android asks this of its own network code. Ours comes with a library and keeps to AppSettings: https://developer.android.com/guide/topics/manifest/application-element#usesCleartextTraffic
    if kind == "store" and app.get("usesCleartextTraffic") == "true": yield "its manifest allows http"
    inside, shut = "", {part: set() for part in RULES}
    for what, has in rules:
        if what == "exclude" and has.get("path") == "." and inside in shut: shut[inside].add(has.get("domain"))
        elif what == "include": yield f"its rules let {has.get('domain')} into {inside}"
        elif what != "exclude": inside = what
    for part, places in shut.items():
        if PLACES - places: yield f"its rules for {part} leave open: {', '.join(sorted(PLACES - places))}"
    windows = [has for what, has in manifest if what == "activity" and has.get("name") == WINDOW]
    if [has.get("exported") for has in windows] != ["false"]: yield "the window for saving a file is " + ("open to other apps" if windows else "missing in its manifest")


def read_private(file, android, kind):
    """private() of a finished file. An .aab has the same things in other folders: put where Google's aapt2 looks for them."""
    tool = android / "SDK/build-tools/36.0.0/aapt2"
    with tempfile.TemporaryDirectory() as temp:
        if file.suffix == ".aab":
            with zipfile.ZipFile(file) as packed, zipfile.ZipFile(Path(temp, "base.apk"), "w") as made:
                for name in packed.namelist():
                    if re.match(r"base/(manifest/AndroidManifest\.xml$|resources\.pb$|res/.)", name): made.writestr(re.sub("^base/(manifest/)?", "", name), packed.read(name))
            file = Path(temp, "base.apk")
        manifest = tree(run(tool, "dump", "xmltree", "--file", "AndroidManifest.xml", file))
        name = next((has.get("dataExtractionRules", "") for what, has in manifest if what == "application"), "")
        # By its number in an .apk, where Gradle also shortens the name of the file, and by its name in an .aab.
        own = re.escape(name[1:])
        at = own and re.search(rf"resource (?:{own} \S+|\S+ {own})\n\s*\(\) \(file\) (\S+)", run(tool, "dump", "resources", file))
        return list(private(manifest, tree(run(tool, "dump", "xmltree", "--file", at[1], file)) if at else [], kind))


def read_apk(file, android, java):
    """(manifest, who signed it), by Google's aapt2, zipalign and apksigner. The last one is what a phone would say."""
    tools = android / "SDK/build-tools/36.0.0"
    said = run(tools / "aapt2", "dump", "badging", file)
    run(tools / "zipalign", "-c", "-P", "16", "4", file)
    signer = run(java, "-jar", tools / "lib/apksigner.jar", "verify", "--print-certs", file)
    return (one(said, r"(?m)^package: name='([^']+)'"), int(one(said, r"(?m)^package: .*? versionCode='(\d+)'")), int(one(said, r"(?m)^(?:minSdkVersion|sdkVersion):'(\d+)'")),
            int(one(said, r"(?m)^targetSdkVersion:'(\d+)'")), "application-debuggable" in said), one(signer, r"(?m)^Signer #1 certificate DN: (.*)$")


def read_aab(file, android, java):
    """The same for the file of Google Play, by Google's bundletool and the JDK."""
    said = run(java, "-jar", next((android / "Tools").glob("bundletool-all-*.jar")), "dump", "manifest", f"--bundle={file}")
    signer = run(java.with_name("keytool"), "-J-Duser.language=en", "-printcert", "-jarfile", file)
    return (one(said, r'<manifest [^>]*\bpackage="([^"]+)"'), int(one(said, r'android:versionCode="(\d+)"')), int(one(said, r'android:minSdkVersion="(\d+)"')),
            int(one(said, r'android:targetSdkVersion="(\d+)"')), 'android:debuggable="true"' in said), one(signer, r"(?m)^Owner: (.*)$")


def main(folder, target, kind, number, env):
    for name in ("UNITY_EMAIL", "UNITY_PASSWORD"):
        if not env.get(name, "").strip(): sys.exit(f"check_app: {name} is not set, so nobody could look for it")
    masked, _ = serial.masked(env, sys.stdout)
    env = {**env, "UNITY_SERIAL": masked}
    own = handover.personal(env.get("UNITY_LICENSE", ""))
    say = lambda text: print("check_app: " + redact.redact(text, env, own), flush=True)
    android = Path(env["UNITY_ROOT"]) / "Editor/Data/PlaybackEngines/AndroidPlayer"
    shipped = {file.name: set(words(file.read_bytes())) for file in (android / "Variations/il2cpp/Release/Libs/arm64-v8a").glob("*.so")}
    places = {"Unity's": Path(env["UNITY_ROOT"]) / "Editor/Data", "the package": ROOT / "client/Library/PackageCache", "the package of NuGet": ROOT / "client/Assets/Plugins/NuGet"}
    look_up = lambda texts: public(texts, places, ROOT)
    java, bad, good = android / "OpenJDK/bin/java", False, []
    there = [folder / name for name in FILES if (folder / name).is_file()]
    if not there: sys.exit("check_app: there is neither an .apk nor an .aab")
    for file in there:
        try:
            files = list(contents(file.name, file.read_bytes()))[1:]
            manifest, signer = (read_apk if file.suffix == ".apk" else read_aab)(file, android, java)
            faults = list(asked(manifest, files, kind, number)) + read_private(file, android, kind) + keys(files, env, own, shipped, look_up)
            if (DEBUG_KEY in signer) != (kind == "test"): faults.append(f"it is signed by {signer}")
        except Fault as fault: faults = [str(fault)]
        for fault in faults[:20]: say(f"{file.name}: {fault}")
        if len(faults) > 20: say(f"{file.name}: {len(faults) - 20} more")
        bad = bad or bool(faults)
        if not faults: good.append(file); say(f"{file.name}: ok, {manifest[0]}, number {manifest[1]}, API level {manifest[3]}, {file.stat().st_size / 1e6:.0f} MB, {len(files)} files looked through")
    if bad: sys.exit("check_app: STOPPED, nothing is handed over")
    target.mkdir(parents=True)  # red when it is there already: only what was looked through may lie in it
    for file in good: shutil.copyfile(file, target / file.name)


if __name__ == "__main__":
    if len(sys.argv) != 5 or sys.argv[3] not in ("test", "store"): sys.exit(__doc__)
    sys.stdout.reconfigure(encoding="utf-8")
    main(Path(sys.argv[1]), Path(sys.argv[2]), sys.argv[3], int(sys.argv[4]), os.environ)
