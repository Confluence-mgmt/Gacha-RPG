#!/usr/bin/env python3
"""Looks through the finished files of the app before anybody gets them. The repo is public, so EVERYBODY can download what the job hands over.

  python3 -I tools/phone/check_app.py <folder with game.apk and game.aab> <new folder> <test|store> <number of the build>

1. Unpacks them, all of it, and searches for keys: every value of the Unity login in every form that client/ci/redact.py knows, whatever gitleaks
   finds (tools/hygiene), and files that sign something. The place is said and what the find looks like, never the value.
2. What Google asks of a new app: 64-bit ARM, API level 36, room for memory pages of 16 KB.
   https://developer.android.com/google/play/requirements/target-sdk  https://developer.android.com/guide/practices/page-sizes
3. That Gradle took over the manifests of our own libraries, which it can leave out without a word: no backup, and the window for saving a file.
   https://developer.android.com/identity/data/autobackup
4. A test build has its own id, the throwaway key and the fight without a server. A build for the store has none of the three.
One fault in a file, and neither goes to the new folder: they come out of the same commit.
Needs UNITY_EMAIL, UNITY_PASSWORD and the serial like client/ci/handover.py, and the Android part of Unity (install-android.sh) for Google's own tools.
"""
import ctypes, hashlib, io, os, re, shutil, struct, subprocess, sys, tempfile, zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "client/ci"), str(ROOT / "tools/hygiene")]
import handover, hygiene, redact, serial  # files of ours

FILES = ("game.apk", "game.aab")
TARGET, OLDEST, PAGE = 36, 29, 16384
TEST_ID = ".test"  # BuildOrder.TestId ends so
FIGHT = b"TestBuildFeature"  # its class. IL2CPP keeps the names of classes as plain text
DEBUG_KEY = "CN=Android Debug"
RULES = ("cloud-backup", "device-transfer")  # phone_folder_rules.xml in client/Assets/Plugins/PhoneFolder. A part that is missing means "everything"
PLACES = {far + near for far in ("", "device_") for near in ("root", "file", "database", "sharedpref")} | {"external"}
WINDOW = "com.game.handover.HandOverActivity"  # client/Assets/Plugins/HandOver
TEXT = re.compile(rb"[\t\x20-\x7e]{6,}")
# All texts and names of our program, as IL2CPP writes them. Unity 6000.3 writes version 39 of it: a head with 31 parts, each with its place, its size and its count.
# Looked up in two readers of this file, nothing copied: https://github.com/SamboyCoding/Cpp2IL (LibCpp2IL/Metadata, MIT) and https://github.com/LukeFZ/Il2CppInspectorRedux (AGPL).
PROGRAM, MAGIC, VERSION, PARTS = "global-metadata.dat", 0xFAB11BAF, 39, 31
APART = b"\n\1\n"  # between two texts. A line alone is not enough: many a rule goes on over the ends of lines. No rule takes this for a value
SIGNAL = re.compile("access|api|auth|cred|key|pass|pwd|secret|token|licen|data", re.I)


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
    return TEXT.findall(data) + [piece[::2] for piece in re.findall(rb"(?:[\x20-\x7e]\0){6,}", data)]


def program(data):
    """The pieces of global-metadata.dat: each text of the program, each name, and whatever lies around them. No byte is left out.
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
        starts = struct.unpack_from(f"<{count}I", data, table)
        if size != 4 * count or not count or starts[0] or any(a > b for a, b in zip(starts, (*starts[1:], length))): raise Fault(f"{PROGRAM} has a table of texts that is not right")
    except struct.error as error: raise Fault(f"{PROGRAM} cannot be read: {error}")
    cuts = [texts + start for start in starts] + [texts + length]
    yield data[:texts]
    for a, b in zip(cuts, cuts[1:]): yield data[a:b]
    yield data[texts + length:names]
    yield from data[names:names + named].split(b"\0")
    yield data[names + named:]


def about(find):
    """What a find of gitleaks looks like, for a log that everybody can read. The value itself is never in it."""
    value = find["Secret"] or find["Match"]
    # What stands before it can be a value too, so only a word that says "here comes a key" is told.
    word = next((word for word in reversed(re.findall("[A-Za-z]+", find["Match"].partition(value)[0])) if SIGNAL.search(word) and len(word) <= 30), "")
    kinds = [kind for kind, letters in (("capitals", "[A-Z]"), ("small letters", "[a-z]"), ("digits", "[0-9]"), ("other signs", "[^A-Za-z0-9]")) if re.search(letters, value)]
    # The hash of a word that a person made up is as good as the word: whoever tries enough words finds it.
    guess = len(value) < 16 or find["RuleID"].startswith("password") or re.search("pass|pwd", word, re.I)
    return f"after {word or 'no word that can be told'}, {len(value)} long, {', '.join(kinds)}, " + ("short or a password, so its hash is not told" if guess else f"sha256 {hashlib.sha256(value.encode()).hexdigest()[:12]}")


def keys(files, env, own, shipped=None):
    """The places with a key in [(name, bytes)]. shipped: the pieces of text that Unity itself puts into a library of this name, for everybody.
    In its libunity.so gitleaks takes one for a key. The login is looked for in there all the same."""
    values = redact.known({**env, "UNITY_LICENSE": ""}, own)
    plain = [line.strip().encode(way) for value in [env.get(n, "") for n in redact.NAMES] + own for line in value.splitlines() if len(line.strip()) >= 8 for way in ("utf-8", "utf-16-le")]
    found = []
    with tempfile.TemporaryDirectory() as temp:
        tool, folder = hygiene.get_gitleaks(Path(temp)), Path(temp, "words")
        pile = hygiene.Pile(folder)
        for name, data in files:
            if hygiene.SIGNING.search(name): found.append(f"{name}: a file that signs")
            pieces = words(data)
            text = b"\n".join(pieces)
            shown = text.decode("utf-8", "replace")
            if any(value in data for value in plain) or any(value.search(shown) or value.search(name) for value in values): found.append(f"{name}: a value of the login or the licence")
            if Path(name).name == PROGRAM or data[:4] == struct.pack("<I", MAGIC): text = APART.join(filter(None, (b"\n".join(words(piece)) for piece in program(data))))
            else: text = b"\n".join(piece for piece in pieces if piece not in (shipped or {}).get(Path(name).name, ()))
            pile.add(name, name, 1, text)
        return found + [find.strip() for find in pile.scan(tool, about)]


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


def private(manifest, rules):
    """What is wrong with (the manifest, the file that its dataExtractionRules name), both as from tree()."""
    app = next((has for what, has in manifest if what == "application"), {})
    if app.get("allowBackup") != "false": yield "its manifest does not forbid the backup"  # all that Android 10 and 11 look at
    inside, shut = "", {part: set() for part in RULES}
    for what, has in rules:
        if what == "exclude" and has.get("path") == "." and inside in shut: shut[inside].add(has.get("domain"))
        elif what == "include": yield f"its rules let {has.get('domain')} into {inside}"
        elif what != "exclude": inside = what
    for part, places in shut.items():
        if PLACES - places: yield f"its rules for {part} leave open: {', '.join(sorted(PLACES - places))}"
    windows = [has for what, has in manifest if what == "activity" and has.get("name") == WINDOW]
    if [has.get("exported") for has in windows] != ["false"]: yield "the window for saving a file is " + ("open to other apps" if windows else "missing in its manifest")


def read_private(file, android):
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
        return list(private(manifest, tree(run(tool, "dump", "xmltree", "--file", at[1], file)) if at else []))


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
    java, bad, good = android / "OpenJDK/bin/java", False, []
    there = [folder / name for name in FILES if (folder / name).is_file()]
    if not there: sys.exit("check_app: there is neither an .apk nor an .aab")
    for file in there:
        try:
            files = list(contents(file.name, file.read_bytes()))[1:]
            manifest, signer = (read_apk if file.suffix == ".apk" else read_aab)(file, android, java)
            faults = list(asked(manifest, files, kind, number)) + read_private(file, android) + keys(files, env, own, shipped)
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
