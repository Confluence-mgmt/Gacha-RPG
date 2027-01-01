"""The scripts that make the files for phones (T-173), on made-up ones. The real files are looked through in the job: .github/workflows/phone.yml."""
import base64, concurrent.futures, contextlib, ctypes, gzip, hashlib, io, os, re, struct, subprocess, sys, tempfile, unittest, unittest.mock, zipfile, zlib
import xml.etree.ElementTree as ET
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import check_app, unpack_pkg

# Put together here, so that no text in the repo looks like a login or a key.
SERIAL = "F4-" + "-".join(["AB12", "CD34", "EF56", "GH78", "JK90"])
LOGIN = {"UNITY_EMAIL": "some.body" + "@" + "example.com", "UNITY_PASSWORD": "-".join(["wörd", "of", "nobody"]), "UNITY_SERIAL": SERIAL, "UNITY_LICENSE": ""}
KEY = b"ghp" + b"_" + hashlib.sha256(b"made up").hexdigest()[:36].encode()
made = lambda what: hashlib.sha256(f"made up {what}".encode()).hexdigest()
FINE = ("dev.gacharpg.test", 12, 29, 36, False)


# What aapt2 (from Google's Maven, 9.1.1) said of a file that Google's merger and aapt2 made out of Unity's two manifests and our two libraries.
ANDROID = "http://schemas.android.com/apk/res/android:"
MANIFEST = f"""N: android=http://schemas.android.com/apk/res/android (line=2)
  E: manifest (line=2)
    A: package="dev.gacharpg.test" (Raw: "dev.gacharpg.test")
      E: application (line=12)
        A: {ANDROID}label(0x01010001)=@0x7f020000
        A: {ANDROID}allowBackup(0x01010280)=false
        A: {ANDROID}dataExtractionRules(0x0101063e)=@0x7f040000
          E: activity (line=17)
            A: {ANDROID}name(0x01010003)="com.unity3d.player.UnityPlayerActivity" (Raw: "com.unity3d.player.UnityPlayerActivity")
            A: {ANDROID}exported(0x01010010)=true
          E: activity (line=48)
            A: {ANDROID}name(0x01010003)="com.game.handover.HandOverActivity" (Raw: "com.game.handover.HandOverActivity")
            A: {ANDROID}exported(0x01010010)=false
"""
RESOURCES = """Package name=dev.gacharpg.test id=7f
  type string id=02 entryCount=1
    resource 0x7f020000 string/app_name
      () "x"
  type xml id=04 entryCount=1
    resource 0x7f040000 xml/phone_folder_rules
      () (file) res/tt.xml type=XML
"""


def rules(file=HERE.parents[1] / "client/Assets/Plugins/PhoneFolder/PhoneFolder.androidlib/src/main/res/xml/phone_folder_rules.xml"):
    """Our own rules, as aapt2 says them."""
    return "\n".join([f"E: {one.tag} (line=1)" + "".join(f'\n  A: {name}="{value}" (Raw: "{value}")' for name, value in one.attrib.items()) for one in ET.parse(file).getroot().iter()])


def packed(files):
    out = io.BytesIO()
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as made:
        for name, data in files.items(): made.writestr(name, data)
    return out.getvalue()


def library(page=16384, bits=2):
    """The head of an ELF file with one part that is loaded and one that is not."""
    head = b"\x7fELF" + bytes([bits, 1, 1]) + bytes(9) + struct.pack("<HHIQQQIHHH", 3, 183, 1, 0, 64, 0, 0, 64, 56, 2)
    return head.ljust(64, b"\0") + struct.pack("<IIQQQQQQ", 1, 5, 0, 0, 0, 9, 9, page) + struct.pack("<IIQQQQQQ", 4, 4, 0, 0, 0, 9, 9, 4)


def archive(data, how=2, at_end=False):
    """A UnityFS archive with its one block packed by LZ4, or not at all (how=0)."""
    def lz4(raw):
        out = ctypes.create_string_buffer(len(raw) + 1000)
        size = ctypes.CDLL("liblz4.so.1").LZ4_compress_default(raw, out, len(raw), len(out))
        return out.raw[:size]
    body = lz4(data) if how in (2, 3) else data
    table = bytes(16) + struct.pack(">I", 1) + struct.pack(">IIH", len(data), len(body), how) + struct.pack(">I", 0)
    flags = 3 | 64 | (128 if at_end else 0)
    small = lz4(table)
    head = b"UnityFS\0" + struct.pack(">I", 8) + b"5.x.x\0" + b"6000.3.31f1\0" + struct.pack(">QIII", 0, len(small), len(table), flags)
    head = head.ljust(-(-len(head) // 16) * 16, b"\0")
    return head + (body + small if at_end else small + body)


def metadata(literals, names=(b"<Module>", b"Awake"), more=b"", version=39, gap=b"", last=True, head=0, wide=b"", spare=b""):
    """global-metadata.dat as Unity 6000.3 writes it: the head with 31 parts, the literals sorted and with nothing between them, the names with a zero after each, the rest.
    gap: something between the literals and the names. last: whether the table ends with the end of the last one. head: so many bytes too many in it. spare: something in the part of the table that its count leaves out. wide: something behind the names, in their part."""
    literals = sorted(literals)
    starts = [sum(map(len, literals[:i])) for i in range(len(literals) + bool(last))]
    parts = [struct.pack(f"<{len(starts)}I", *starts) + spare, b"".join(literals), b"\0".join(names) + b"\0" + wide, more] + [b""] * 27
    top, body = struct.pack("<II", 0xFAB11BAF, version), b""
    for i, (part, count) in enumerate(zip(parts, [len(starts), len(literals), len(names)] + [0] * 28)):
        top += struct.pack("<III", 380 + head + len(body), len(part), count)
        body += part + bytes(-len(part) % 4) + (gap if i == 1 else b"")
    return top + bytes(head) + body


def library_of_net(*texts):
    """As much of a .dll as is needed to read its texts: "BSJB", the list of its parts, the part #US with each text behind its length."""
    heap = b"\0"
    for text in texts:
        raw = text.encode("utf-16-le") + b"\0"
        heap += (bytes([len(raw)]) if len(raw) < 128 else (len(raw) | 0x8000).to_bytes(2, "big") if len(raw) < 0x4000 else (len(raw) | 0xC0000000).to_bytes(4, "big")) + raw
    head = b"BSJB" + struct.pack("<HHII", 1, 1, 0, 12) + b"v4.0.30319\0\0" + struct.pack("<HH", 0, 2)
    at = len(head) + 8 + 4 + 8 + 4
    return b"MZ" + bytes(50) + head + struct.pack("<II", 0, 0) + b"#~\0\0" + struct.pack("<II", at, len(heap)) + b"#US\0" + heap


META = "assets/bin/Data/Managed/Metadata/global-metadata.dat"


def app(**more):
    return {"lib/arm64-v8a/libunity.so": library(), "assets/bin/Data/x.dat": b"\0TestBuildFeature\0HouseServer\0", **more}


class Phone(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        # Unpacked and proved once for all tests here. Those that start check_app.py as a whole unpack it themselves.
        temp = tempfile.TemporaryDirectory(); cls.addClassCleanup(temp.cleanup)
        tool = check_app.hygiene.get_gitleaks(Path(temp.name))
        kept = unittest.mock.patch.object(check_app.hygiene, "get_gitleaks", lambda folder: tool); kept.start(); cls.addClassCleanup(kept.stop)

    def look(self, files, env=LOGIN, own=(), shipped=None, **more):
        return check_app.keys(list(check_app.contents("game.apk", packed(files)))[1:], env, list(own), shipped, **more)

    def test_finished_files_hold_no_key(self):
        self.assertEqual([], self.look(app(**{"assets/bin/Data/data.unity3d": archive(b"nothing in here " * 50)})))
        mail, word = LOGIN["UNITY_EMAIL"].encode(), LOGIN["UNITY_PASSWORD"]
        hidden = {
            "the serial": SERIAL.encode(), "without dashes": SERIAL.replace("-", "").encode(), "the address": b"\0\1" + mail + b"\0", "two bytes each": SERIAL.encode("utf-16-le"),
            "with an umlaut": word.encode(), "with an umlaut, two bytes": word.encode("utf-16-le"), "base64": base64.b64encode(mail), "a key": b"\0\0" + KEY + b"\0",
        }
        places = {
            "a file": lambda data: data, "a library": lambda data: library() + data, "an archive in it": lambda data: packed({"b": data}),
            "the archive of Unity": lambda data: archive(b"abcabcabc" * 40 + data), "its table at the end": lambda data: archive(b"abcabcabc" * 40 + data, at_end=True),
            "not packed": lambda data: archive(b"abcabcabc" * 40 + data, how=0),
        }
        # All in one app, each in a file of its own. Every one has to be found.
        files = {f"assets/{what}, {place}": put(data) for what, data in hidden.items() for place, put in places.items()}
        found = self.look(app(**files))
        for name in files:
            with self.subTest(name): self.assertTrue(any(line.startswith("game.apk/" + name) for line in found))
        for value in (*(LOGIN[name] for name in ("UNITY_EMAIL", "UNITY_PASSWORD", "UNITY_SERIAL")), KEY.decode()): self.assertNotIn(value, " ".join(found))
        self.assertTrue(self.look(app(**{"assets/a.keystore": b"x"})), "a file that signs")
        self.assertTrue(self.look(app(**{"assets/a": b"0123456789machine"}), own=["0123456789machine"]), "what the licence file says of the machine")

    def test_what_unity_ships_to_everybody_is_no_key(self):
        both = {"lib/arm64-v8a/libunity.so": library() + b"\0" + KEY + b"\0"}
        self.assertTrue(self.look(both))
        self.assertEqual([], self.look(both, shipped={"libunity.so": {KEY}}))
        self.assertTrue(self.look({"lib/arm64-v8a/other.so": KEY}, shipped={"libunity.so": {KEY}}), "in another file it is one")
        self.assertTrue(self.look({"lib/arm64-v8a/libunity.so": SERIAL.encode()}, shipped={"libunity.so": {SERIAL.encode()}}), "the login never is")

    def test_the_texts_of_the_program_are_read_one_by_one(self):
        """IL2CPP writes them one behind the other without a sign between them."""
        two = [b"Key was already exists. Key:", b"Look here"]
        value = made("too")[:30].encode()
        block = b"-----BEGIN " + b"PRIVATE KEY-----\n" + b"\n".join([base64.b64encode(hashlib.sha512(bytes([i])).digest())[:64] for i in range(6)]) + b"\n-----END " + b"PRIVATE KEY-----"
        harmless = {"two texts": metadata(two), "names": metadata([b"text"], [b"apiKey", b"L2DFalloffDistance2"])}
        keys = {
            "one text": metadata([*two, KEY]), "right behind another": metadata([b"gho", KEY, b"ghq"]), "with its word": metadata([*two, b"my apiKey = " + value]), "over many lines": metadata([*two, block]),
            "the last text": metadata([*two, KEY], last=False), "a name": metadata(two, [b"Awake", KEY, b"Start"]), "neither of them": metadata(two, more=b"\1\2" + KEY + b"\3"), "behind the last part": metadata(two) + b"\0" + KEY,
            "between texts and names": metadata(two, gap=b"\0" + KEY + b"\0"), "two bytes, a text": metadata([*two, KEY.decode().encode("utf-16-le")]), "two bytes, among the names": metadata(two, wide=KEY.decode().encode("utf-16-le")),
            "two bytes, the rest": metadata(two, more=KEY.decode().encode("utf-16-le")),
        }
        login = {"a text": metadata([*two, SERIAL.encode()]), "a name": metadata(two, [LOGIN["UNITY_PASSWORD"].encode()]), "the rest": metadata(two, more=LOGIN["UNITY_EMAIL"].encode("utf-16-le"))}
        # All in one app, each in a folder of its own.
        found = self.look({f"{kind}/{where}/global-metadata.dat": data for kind, all_of in (("harmless", harmless), ("keys", keys), ("login", login)) for where, data in all_of.items()} | {"plain/two bytes": b"\1" + KEY.decode().encode("utf-16-le")})
        self.assertEqual([], [line for line in found if "harmless/" in line])
        self.assertEqual(1, sum("plain/two bytes" in line for line in found))
        for where in keys:
            # Not only by the second reading: that one is there for what lies across.
            with self.subTest(where): self.assertEqual(1, sum(f"keys/{where}/" in line and "only across" not in line for line in found), "found, and once")
        self.assertEqual(1, sum("keys/one text/" in line for line in found), "what one text holds is not told again as a find across")
        for where in login:
            with self.subTest(login=where): self.assertTrue(any(f"login/{where}/" in line and "a value of the login" in line for line in found))

    def test_what_lies_across_texts_stops_too(self):
        """A key whose word stands in one text and whose value in the next. Or two harmless texts: only who knows where they come from can tell."""
        value = next(made(i)[:32] for i in range(99) if made(i)[0] == "e")
        line, = self.look({META: metadata([b"8 apiKey:", value.encode(), b"other words"])})
        for part in ("generic-api-key", "only across texts", "after key", "text 0 (under 16 long, NOT FOUND", "text 1 (32 long, NOT FOUND"): self.assertIn(part, line)
        self.assertNotIn(value[:6], line)
        line, = self.look({META: metadata([b"8 apiKey:", value.encode(), b"other words"])}, look_up=lambda texts: {b"8 apiKey:": "Unity's a.dll"})
        self.assertIn("text 0 (under 16 long, public, Unity's a.dll); text 1 (32 long, NOT FOUND", line)
        # MessagePack's own message and a name of Unity.
        two = [b"Key was already exists. Key:", b"L2DFalloffDistance2"]
        app, both = {META: metadata(two)}, lambda texts: {text: "the package of NuGet a.dll" for text in texts}
        line, = self.look(app)
        self.assertNotIn("sha256", line)
        line, = self.look(app, look_up=both)
        mark = hashlib.sha256(two[1]).hexdigest()[:12]
        self.assertIn("sha256 " + mark, line); self.assertNotIn("NOT FOUND", line)
        # One entry lets through this one, in this place, and only as long as all of it is public.
        with unittest.mock.patch.object(check_app, "NEIGHBOURS", {("generic-api-key", mark): "a test"}), contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual([], self.look(app, look_up=both))
            for why, files, places in (("not public", app, lambda texts: {}), ("half of it", app, lambda texts: {two[0]: "a"}), ("in one text", {META: metadata([b"".join(two)])}, both), ("elsewhere", {"assets/a": b"".join(two)}, both)):
                with self.subTest(why): self.assertEqual(1, len(self.look(files, look_up=places)))
            self.assertEqual(1, sum("only across" in line for line in self.look({**app, "assets/a": SERIAL.encode()}, look_up=both)), "with the login in the app nothing passes")

    def test_harmless_neighbours_are_told_and_let_through(self):
        """The find of run 52366169472: twelve texts, a long one, ten short ones, a long one. Everybody has each of them from Unity or from our own repo."""
        unity = lambda texts: {text: "Unity's Managed/a.dll" for text in texts}
        twelve = [b"An item with the same name was there before, look at its Key:", *(f"L{letter}{i}".encode() for i, letter in enumerate("QbXdWfZhPj")), b"zone.Distance2 and thirty more signs of text"]
        where = ["Unity's MonoBleedingEdge/lib/mono/4.5/mscorlib.dll", "our own server/Game.Server.Tests/Privacy/AgeServiceTests.cs", "the package com.unity.ugui@1/a.cs"]
        other = [b"Another Key:", b"L2DFalloffDistance2", b"M "]
        for why, texts in (("that find", twelve), ("another version of the app", other)):
            with self.subTest(why), contextlib.redirect_stdout(io.StringIO()) as log:
                self.assertEqual(1, len(self.look({META: metadata(texts)})), "it is a find at all")
                self.assertEqual("", log.getvalue())
                self.assertEqual([], self.look({META: metadata(texts)}, look_up=lambda asked: {text: where[0] if text == b"L2DFalloffDistance2" else where[i % 3] for i, text in enumerate(asked)}))
                said = log.getvalue()
                for part in ("check_app: ", META, "generic-api-key", "let through", "sha256", "text 0", "text 1 (", where[0]): self.assertIn(part, said)
                self.assertNotIn("Distance2", said)

        # What an attacker, or bad luck, would need to get through.
        value, falloff = next(made(i)[:32] for i in range(99) if made(i)[0] == "e").encode(), b"L2DFalloffDistance2"
        self.assertTrue(check_app.by_chance(value.decode()))
        many = [b"Another Key:", *(f"L{letter}{i % 10}".encode() for i, letter in enumerate("ABCDEFGHIJKLMNOPQRST")), b"M "]
        serial = SERIAL.encode()
        without = lambda gone: lambda texts: {text: place for text, place in unity(texts).items() if text != gone}
        named = lambda place, one: lambda texts: {**unity(texts), one: place}
        stops = {
            "one of them is not public": (twelve, without(twelve[5]), "NOT FOUND"), "the last is not public": (twelve, without(twelve[-1]), "NOT FOUND"), "none was looked up": (twelve, lambda texts: {}, "NOT FOUND"),
            "one that cannot be read": ([b"Another Key:", falloff + b"\xff"], lambda texts: unity(text for text in texts if text in check_app.public(texts, {}, HERE) or b"\xff" not in text), "NOT FOUND"),
            "more than were looked up": (many, unity, "; 2 more"),
            "in a package of somebody else": (other, named("the package com.somebody.a/a.cs", falloff), "somebody"), "from NuGet": (other, named("the package of NuGet com.unity.a/a.dll", falloff), "NuGet"),
            "it goes on into the names": ([b"Another Key:", falloff + b"s"], unity, "it lies in no text"),
            "a key that stands whole in one of our own": ([b"8 apiKey:", value, b"other words"], named("our own a.cs", value), "our own a.cs"),
            "a key with its word in one text": ([*other, b"my apiKey = " + value], unity, "after key"), "a key with a form of its own in one text": ([*other, KEY], unity, "github"),
            "a key with a form of its own over two": ([KEY[:2], KEY[2:]], unity, "github"),
            "a login value over two texts": ([b"Another Key:", serial[:9], serial[9:]] if serial[:9] < serial[9:] else [b"Another Key:", falloff, serial], unity, "a value of the login"),
            # The harmless find ends behind "apiKey". The real one begins with this word, and gitleaks reads on only behind the first.
            "a real one that begins inside a harmless one": ([b"\tA Key:", b"\tFalloff.Dist2.apiKey", b" = " + value], without(b" = " + value), "NOT FOUND"),
            "the same once more, outside the texts": ([b"B Key:\n", falloff + b" ", b"z Key:"], unity, "outside the texts too"),
        }
        # Keys that somebody forgot in our own repo, bare, behind a harmless word. All made up here.
        packed64 = lambda what, size: base64.b64encode(hashlib.sha512(what).digest()).decode()[:size]
        mixed = lambda size: next(text for i in range(999) if (text := packed64(b"%d" % i, size)).isalnum() and re.search("[0-9]", text))
        base36 = "".join("abcdefghijklmnopqrstuvwxyz0123456789"[byte % 36] for byte in hashlib.sha256(b"made up").digest())
        slashed = next(text for i in range(999) if "/" in (text := packed64(b"%d" % i, 40)) and "+" in text and text[0].isalpha())
        shapes = {"32 of hex": value.decode(), "a UUID": "-".join([value.decode()[a:b] for a, b in ((0, 8), (8, 12), (12, 16), (16, 20))] + [made("end")[:12]]), "20 mixed": mixed(20), "23 mixed": mixed(23), "40 with / and +": slashed, "32 small letters and digits": base36}
        for what, key in shapes.items(): stops[f"in our own: {what}"] = ([b"  Key:", key.encode(), b"zz "], named("our own a.cs", key.encode()), "our own a.cs")
        # What still passes, said openly: a key without any digit. Alone it is no key to gitleaks either. A digit of the next text makes it a find, and that one is let through.
        letters = lambda size: "".join(filter(str.isalpha, packed64(b"letters", 88)))[:size].encode()
        passing = {f"{size} letters": ([b"  Key:", letters(size), b"zz7 "], named("our own a.cs", letters(size)), "") for size in (16, 40)}
        def stopped(why):
            texts, look_up, _ = (stops | passing)[why]
            return " ".join(self.look({META: metadata(texts, [falloff] if why.startswith("the same") else [b"Awake"])}, look_up=look_up))
        # Side by side: gitleaks needs half a second to start, every time.
        with contextlib.redirect_stdout(io.StringIO()) as log, concurrent.futures.ThreadPoolExecutor(4) as pool: found = dict(zip([*stops, *passing], pool.map(stopped, [*stops, *passing])))
        for why, (*_, part) in stops.items():
            with self.subTest(why):
                self.assertIn(part, found[why])
                for secret in (value.decode(), KEY.decode(), SERIAL, *shapes.values()): self.assertNotIn(secret[:9], found[why] + log.getvalue())
        for why in passing:
            with self.subTest(why): self.assertEqual("", found[why])
        self.assertEqual(2, log.getvalue().count("(16 long, public, our own a.cs)") + log.getvalue().count("(40 long, public, our own a.cs)"), "but the log says so")

    def test_a_find_across_is_followed_to_its_texts(self):
        data = metadata([b"aaaaaaa", b"b:", b"ccccccc\nddddddd", b"eeeeeee"], [b"eeeeeeee"])
        for match, numbers in (("aaaab:ccc", [0, 1, 2]), ("ccc\nddd", [2]), ("dddeee", [2, 3]), ("  eeeeeee", [3]), ("eeeeeeee", []), ("not there", []), ("", [])):
            with self.subTest(match): self.assertEqual(numbers, check_app.across(data, match)[0])

    def test_what_is_public_is_found_by_whole_texts(self):
        long, longer = "a long one " * 20, "x" * 9000
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            for name, data in {"repo/a.cs": b'x = "ours \\"\\n";', "repo/b.txt": b'"no code"', "unity/deep/u.dll": library_of_net("first", "of Unity", long, longer, "\u00fc"), "unity/no.dll": b"MZ nothing", "pack/p.cs": b'y("of a package")'}.items():
                (root / name).parent.mkdir(parents=True, exist_ok=True); (root / name).write_bytes(data)
            git = lambda *args: subprocess.run(["git", "-C", temp + "/repo", "-c", "user.name=a", "-c", "user.email=a", "-c", "commit.gpgsign=false", *args], check=True, capture_output=True)
            git("init"); git("add", "."); git("commit", "-m", "a")
            (root / "repo/a.cs").write_bytes(b'x = "ours \\"\\n"; y = "put in by the build";')
            texts = [text.encode() for text in ('ours "\n', "of Unity", long, longer, "\u00fc", "of a package", "no code", "put in by the build", "Unity", "of", "of Unity ", "nowhere")] + [b"\xff\xfe"]
            found = check_app.public(texts, {"Unity's": root / "unity", "the package": root / "pack", "gone": root / "gone"}, root / "repo")
        self.assertEqual({texts[0]: "our own a.cs", **{text: "Unity's deep/u.dll" for text in texts[1:5]}, texts[5]: "the package p.cs"}, found)

    def test_no_byte_of_the_program_file_is_left_out(self):
        data = metadata([b"one", b"two", b"three"], more=b"more", gap=b"between!") + b"the end"
        self.assertEqual(data.replace(b"\0", b""), b"".join(check_app.alone(data)).replace(b"\0", b""))

    def test_a_program_file_that_nobody_understands_is_a_fault(self):
        good, starts = metadata([b"one text", b"two texts"]), 380
        check_app.program(good)
        for why, data in {
            "another version": metadata([b"one text"], version=106), "an older one": metadata([b"one text"], version=31), "no head": b"\0" + good[1:], "empty": b"", "only a head": good[:380], "half a head": good[:100],
            "cut in the texts": good[:400], "cut in the names": good[:-12], "a part begins in the head": good[:8] + struct.pack("<I", 300) + good[12:], "parts that overlap": good[:20] + struct.pack("<I", 380) + good[24:],
            "a table that counts wrong": good[:16] + struct.pack("<I", 9) + good[20:], "starts that go back": good[:starts] + struct.pack("<III", 0, 9, 8) + good[starts + 12:], "a start behind the end": good[:starts + 8] + struct.pack("<I", 99) + good[starts + 12:],
            "a longer head": metadata([b"one text", b"two texts"], head=12), "a table longer than it says": metadata([b"one text", b"two texts"], spare=b"\0" * 4),
            "a first text that is left out": good[:starts] + struct.pack("<I", 1) + good[starts + 4:],
        }.items():
            with self.subTest(why), self.assertRaises(check_app.Fault): check_app.program(data)
        # In the search itself: by the name in both kinds of files, and by how it begins under any other name.
        for name, data in ((META, good[:400]), ("base/" + META, b""), ("assets/other.name", metadata([b"one text"], version=40))):
            with self.subTest(name), self.assertRaises(check_app.Fault): self.look({name: data})

    def test_a_find_is_described_and_not_shown(self):
        value, key = made("as well")[:32], b"my apiKey = "
        chance, word, short = "q8Zt5Lw2Rk9Vb4NxT7pJ3mHd", "Tr0ub4dor" + "-and-3-horses", "q8Zt5Lw2Rk9V"
        def says(text, env=LOGIN, **more):
            line, = [line for line in self.look({"assets/a": text, **more}, env) if "assets/a" in line and "a value of the login" not in line]
            for secret in (value, chance, word, short, LOGIN["UNITY_PASSWORD"]):
                self.assertNotIn(secret[:6], line)
                if "no hash" in line: self.assertNotIn(hashlib.sha256(secret.encode()).hexdigest()[:12], line)
            return line
        line = says(key + value.encode())
        for part in ("generic-api-key", "after key", "32 long", "small letters, digits", "sha256 " + hashlib.sha256(value.encode()).hexdigest()[:12]): self.assertIn(part, line)
        self.assertIn("sha256", says(key + chance.encode()))
        # Whoever has the hash of a word that a person made up finds the word. Each of the three reasons for no hash alone.
        self.assertIn("no hash", says(key + value.encode(), **{"assets/b": LOGIN["UNITY_EMAIL"].encode()}), "the login is in the app")
        self.assertIn("no hash", says(b"pass" + b"word=" + value.encode() + b";"), "the rule is one for passwords")
        self.assertIn("password-in-address", said := says(b"postgres://" + b"keymaster:" + value.encode() + b"@host/a")); self.assertIn("no hash", said); self.assertNotIn("keymaster", said)
        self.assertIn("curl-auth-user", said := says(b"curl -u " + b"mister:" + value.encode() + b" https://host.example/a")); self.assertIn("no hash", said); self.assertNotIn("mister", said)
        self.assertIn("no hash", says(key + word.encode()), "it is not made by chance")
        # And two at once, as they were found in the review.
        self.assertIn("no hash", says(b"my secret = " + word.encode(), env={**LOGIN, "UNITY_PASSWORD": word}))
        line = says(key + short.encode())
        self.assertIn("under 16 long", line); self.assertNotIn("12 long", line); self.assertIn("no hash", line)

    def test_what_is_made_by_chance(self):
        for value in (made(1)[:32], made(1).upper()[:40], KEY.decode(), "q8Zt5Lw2Rk9Vb4NxT7pJ3mHd"):
            with self.subTest(value): self.assertTrue(check_app.by_chance(value))
        for value in ("0" * 40, "1234567890" * 4, "abcdef" * 6, "Sun-Moon-4711-and-more", "CorrectHorseBatteryStaple2024", "q8Zt5Lw2Rk9V", "L2DFalloffDistanceL2DFalloffIntensity", "summerholidays2024inthemountains"):
            with self.subTest(value): self.assertFalse(check_app.by_chance(value))

    def test_the_kind_for_google_play_is_read_the_same_way(self):
        """In an .aab the same things lie in other folders, and the rules are named instead of numbered."""
        with tempfile.TemporaryDirectory() as temp:
            tool = Path(temp, "SDK/build-tools/36.0.0/aapt2"); tool.parent.mkdir(parents=True)
            by_name = MANIFEST.replace("=@0x7f040000", '=@xml/phone_folder_rules (Raw: "@xml/phone_folder_rules")')
            tool.write_text(f"""#!/bin/bash
[ "$(unzip -Z1 "${{@: -1}}" | sort | tr '\\n' ' ')" = "AndroidManifest.xml res/tt.xml resources.pb " ] || {{ echo "wrong files"; exit 1; }}
case "$*" in *AndroidManifest*) echo '{by_name}' ;; *resources*) echo '{RESOURCES}' ;; *res/tt.xml*) echo '{rules()}' ;; esac
"""); tool.chmod(0o755)
            file = Path(temp, "game.aab")
            file.write_bytes(packed({"base/manifest/AndroidManifest.xml": b"a", "base/resources.pb": b"b", "base/res/tt.xml": b"c", "base/dex/classes.dex": b"d", "BundleConfig.pb": b"e"}))
            self.assertEqual([], check_app.read_private(file, Path(temp), "store"))

    def test_what_cannot_be_read_is_a_fault(self):
        good = archive(b"abc" * 100)
        for data in (b"\x1f\x8b" + bytes(20), good[:-9], good[:30], archive(b"abc" * 100, how=1), b"PK\3\4 and no archive"):
            with self.subTest(data=data[:12]), self.assertRaises(check_app.Fault): list(check_app.contents("a", data))

    def test_what_google_asks(self):
        says = lambda manifest=FINE, kind="test", number=12, **more: " / ".join(check_app.asked(manifest, list(app(**more).items()), kind, number))
        self.assertEqual("", says())
        self.assertIn("API level 35", says(("dev.gacharpg.test", 12, 29, 35, False)))
        self.assertEqual("", says(("dev.gacharpg.test", 12, 29, 37, False)))
        self.assertIn("API level 30", says(("dev.gacharpg.test", 12, 30, 36, False)))
        self.assertIn("debugged", says(("dev.gacharpg.test", 12, 29, 36, True)))
        self.assertIn("number 12", says(number=13))
        self.assertIn("armeabi-v7a", says(**{"lib/armeabi-v7a/libunity.so": library()}))
        self.assertIn("16 KB", says(**{"lib/arm64-v8a/old.so": library(page=4096)}))
        with self.assertRaises(check_app.Fault): says(**{"lib/arm64-v8a/old.so": library(bits=1)})
        self.assertIn("nothing", " ".join(check_app.asked(FINE, [("a", b"TestBuildFeature HouseServer")], "test", 12)), "no library at all")
        self.assertEqual({"arm64-v8a"}, check_app.libraries(["base/lib/arm64-v8a/libunity.so", "assets/lib/readme.txt"]), "in an .aab too")

    def test_no_phone_has_the_robot(self):
        robot = list(app(**{"assets/bin/Data/y.dat": b"\0RobotRunner\0"}).items())
        for kind in ("test", "store"): self.assertIn("the robot of tools/robot is in it", list(check_app.asked(FINE, robot, kind, 12)))
        self.assertEqual([], list(check_app.asked(FINE, list(app().items()), "test", 12)))

    def test_the_store_gets_no_test_build(self):
        real = ("com.example.game", 12, 29, 36, False)
        files = [("lib/arm64-v8a/libunity.so", library())]
        self.assertEqual([], list(check_app.asked(real, files, "store", 12)))
        self.assertIn("the fight without a server is in it", list(check_app.asked(real, list(app().items()), "store", 12)))
        self.assertIn("the fight without a server is missing", list(check_app.asked(FINE, files, "test", 12)))
        self.assertIn("the way to a server at home, without TLS, is in it", list(check_app.asked(real, list(app().items()), "store", 12)))
        self.assertIn("the way to a server at home, without TLS, is missing", list(check_app.asked(FINE, files, "test", 12)))
        self.assertEqual(1, len(list(check_app.asked(FINE, files, "store", 12))), "the id of a test build")
        self.assertEqual(1, len(list(check_app.asked(real, list(app().items()), "test", 12))), "the id of the store")

    def test_the_store_speaks_no_http(self):
        """The address lies in the app as the build wrote it, also inside Unity's packed archive. A test build may say http."""
        real, unity = ("com.example.game", 12, 29, 36, False), ("lib/arm64-v8a/libunity.so", library())
        said = lambda address: (b'\0\x2c{"server":"%s","store":""}\0' % address)
        self.assertEqual([], list(check_app.asked(real, [unity, ("data", said(b"https://play.example.com"))], "store", 12)))
        self.assertIn("no TLS", " ".join(check_app.asked(real, [unity, ("data", said(b"http://10.0.2.2:28211"))], "store", 12)))
        self.assertEqual([], list(check_app.asked(FINE, list(app(data=said(b"http://10.0.2.2:28211")).items()), "test", 12)))
        plain = MANIFEST.replace("allowBackup(0x01010280)=false", "allowBackup(0x01010280)=false\n        A: " + ANDROID + "usesCleartextTraffic(0x010104ec)=true")
        self.assertNotEqual(MANIFEST, plain)
        for kind, wrong in (("store", ["its manifest allows http"]), ("test", [])): self.assertEqual(wrong, list(check_app.private(check_app.tree(plain), check_app.tree(rules()), kind)))

    def test_what_our_libraries_bring_is_in_it(self):
        """Gradle leaves out a manifest that it does not find where it looks, and says nothing."""
        def says(manifest=MANIFEST, inside=None): return " / ".join(check_app.private(check_app.tree(manifest), check_app.tree(rules() if inside is None else inside)))
        self.assertEqual("", says())
        self.assertIn("does not forbid the backup", says(MANIFEST.replace("allowBackup(0x01010280)=false", "allowBackup(0x01010280)=true")))
        self.assertIn("does not forbid the backup", says(MANIFEST.replace("allowBackup", "other")))
        self.assertIn("open to other apps", says(MANIFEST[:MANIFEST.rindex("false")] + "true"))
        self.assertIn("window for saving a file is missing", says(MANIFEST[:MANIFEST.rindex("E: activity")]))
        self.assertIn("cloud-backup leave open: database, device_database", says(inside=""))
        cloud, transfer = rules().split("E: device-transfer")
        self.assertEqual(1, says(inside=cloud).count("leave open"), "a part that is missing means everything")
        self.assertIn("device-transfer leave open: external", says(inside=cloud + "E: device-transfer" + transfer.replace('domain="external"', 'domain="other"')))
        self.assertIn("leave open: file", says(inside=rules().replace('domain="file" (Raw: "file")\n  A: path="."', 'domain="file"\n  A: path="a"')))
        self.assertIn("let root into cloud-backup", says(inside=rules().replace("exclude", "include", 1)))

    def test_one_fault_and_nothing_is_handed_over(self):
        """The whole of check_app.py, with pretend tools of Google that say what the real ones say."""
        debug, other = "C=US, O=Android, CN=Android Debug", "CN=Somebody"
        clean, dirty = packed(app()), packed(app(**{"assets/a": SERIAL.encode()}))
        def look(apk=clean, aab=clean, signer=debug, aab_signer=debug, kind="test", refuses="", manifest=MANIFEST, resources=RESOURCES):
            with tempfile.TemporaryDirectory() as temp:
                android = Path(temp, "unity/Editor/Data/PlaybackEngines/AndroidPlayer")
                tools, java = android / "SDK/build-tools/36.0.0", android / "OpenJDK/bin"
                says = {
                    tools / "aapt2": f"case \"$*\" in 'dump xmltree --file AndroidManifest.xml '*) echo '{manifest}'; exit ;; 'dump resources '*) echo '{resources}'; exit ;; 'dump xmltree --file res/tt.xml '*) echo '{rules()}'; exit ;; esac; " + "echo \"package: name='dev.gacharpg.test' versionCode='12' versionName='0.1.0'\"; echo \"minSdkVersion:'29'\"; echo \"targetSdkVersion:'36'\"",
                    tools / "zipalign": "true", java / "keytool": f"echo 'Owner: {aab_signer}'",
                    java / "java": f"""case "$*" in *apksigner.jar*) echo 'Signer #1 certificate DN: {signer}' ;;
 *) echo '<manifest package="dev.gacharpg.test" android:versionCode="12"><uses-sdk android:minSdkVersion="29" android:targetSdkVersion="36"/>' ;; esac""",
                }
                for file, text in says.items():
                    file.parent.mkdir(parents=True, exist_ok=True)
                    file.write_text("#!/bin/bash\n" + ("exit 1" if file.name == refuses else text) + "\n"); file.chmod(0o755)
                (android / "Tools").mkdir(); (android / "Tools/bundletool-all-1.jar").touch()
                Path(temp, "in").mkdir()
                for name, data in (("game.apk", apk), ("game.aab", aab)):
                    if data: Path(temp, "in", name).write_bytes(data)
                done = subprocess.run([sys.executable, "-I", str(HERE / "check_app.py"), temp + "/in", temp + "/out", kind, "12"],
                                      capture_output=True, text=True, env={**os.environ, **LOGIN, "UNITY_ROOT": temp + "/unity"})
                out = Path(temp, "out")
                said = "\n".join(line for line in (done.stdout + done.stderr).splitlines() if not line.startswith("::add-mask::"))
                self.assertNotIn(SERIAL, said)
                return done.returncode, sorted(file.name for file in out.iterdir()) if out.exists() else None, said
        code, there, said = look()
        self.assertEqual((0, ["game.aab", "game.apk"]), (code, there), said)
        self.assertEqual((0, ["game.apk"]), look(aab=None)[:2], "the .aab was not built")
        for why, how in {
            "signed by": {"signer": other}, "game.aab: it is signed by": {"aab_signer": other}, "game.apk: game.apk/assets/a: a value of the login": {"apk": dirty},
            "game.aab: game.aab/assets/a: a value of the login": {"aab": dirty}, "zipalign refuses it": {"refuses": "zipalign"}, "apksigner.jar refuses it": {"refuses": "java"}, "is not one for a store build": {"kind": "store"},
            "game.aab: its manifest does not forbid the backup": {"manifest": MANIFEST.replace("allowBackup", "other")}, "game.apk: its rules for cloud-backup leave open": {"resources": RESOURCES.replace("0x7f040000", "0x7f040001")},
            "there is neither": {"apk": None, "aab": None},
        }.items():
            with self.subTest(why):
                code, there, said = look(**how)
                self.assertEqual((1, None), (code, there), said); self.assertIn(why, said)

    def test_unpacks_what_unity_packs_for_a_mac(self):
        def entry(name, mode, data=b""): return b"070707" + b"0" * 12 + b"%06o" % mode + b"0" * 35 + b"%06o%011o" % (len(name) + 1, len(data)) + name.encode() + b"\0" + data
        def pkg(cpio):
            payload = gzip.compress(cpio)
            table = zlib.compress(b"<xar><toc><file><name>a</name><file><name>Payload</name><data><offset>5</offset><length>%d</length></data></file></file></toc></xar>" % len(payload))
            return struct.pack(">4sHHQQI", b"xar!", 28, 1, len(table), 0, 1) + table + b"xxxxx" + payload
        end = entry("TRAILER!!!", 0)
        with tempfile.TemporaryDirectory() as temp:
            def unpack(cpio, name):
                Path(temp, "a.pkg").write_bytes(pkg(cpio))
                return subprocess.run([sys.executable, "-I", str(HERE / "unpack_pkg.py"), temp + "/a.pkg", f"{temp}/{name}"], capture_output=True, text=True)
            good = unpack(entry("./Tools", 0o040755) + entry("./Tools/run", 0o100755, b"hello") + end, "good")
            self.assertEqual((0, "unpack_pkg: ok, 1 files\n"), (good.returncode, good.stdout), good.stderr)
            self.assertEqual(b"hello", Path(temp, "good/Tools/run").read_bytes())
            self.assertTrue(os.access(temp + "/good/Tools/run", os.X_OK))
            for number, bad in enumerate((entry("../out", 0o100644, b"x") + end, entry("/tmp/out", 0o100644, b"x") + end, entry("a", 0o100644, b"hello")[:-2], entry("a", 0o100644), b"no cpio" * 20)):
                self.assertNotEqual(0, unpack(bad, f"bad{number}").returncode)

    def test_a_wrong_download_is_not_installed(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            (root / "a.zip").write_bytes(packed({"old/x": "1"})); (root / "b.zip").write_bytes(packed({"y": "2"}))
            sums = [hashlib.sha256((root / name).read_bytes()).hexdigest() for name in ("a.zip", "b.zip")]
            def install(name, *lines):
                (root / "list").write_text("# a comment\n" + "".join(line + "\n" for line in lines))
                done = subprocess.run(["bash", str(HERE / "install-android.sh"), str(root / "list")], capture_output=True, text=True, env={**os.environ, "UNITY_ROOT": f"{temp}/{name}", "RUNNER_TEMP": temp})
                return done.returncode, done.stdout + done.stderr, root / name / "Editor/Data/PlaybackEngines/AndroidPlayer"
            a, b = f"{sums[0]} file://{temp}/a.zip SDK/tools old>new", f"{sums[1]} file://{temp}/b.zip ."
            code, said, into = install("good", a, b)
            self.assertEqual(0, code, said)
            self.assertEqual(("1", "2"), ((into / "SDK/tools/new/x").read_text(), (into / "y").read_text()))
            for name, lines, why in (("wrong", (a, b.replace(sums[1], sums[0])), "wrong checksum"), ("gone", (a, b.replace("b.zip", "c.zip")), "could not fetch"), ("twice", (b, b), "two parts bring")):
                code, said, into = install(name, *lines)
                self.assertEqual(1, code, said); self.assertIn(why, said)

    def test_the_list_is_whole(self):
        """The parts belong to the Unity that the job installs, each has its checksum, and Google's tools are where check_app.py looks for them."""
        lines = [line.split() for line in (HERE / "android-parts.txt").read_text().splitlines() if not line.startswith("#")]
        versions = (HERE.parents[1] / "client/ci/versions.sh").read_text()
        unity, base = re.search(r"UNITY_VERSION=(\S+)", versions)[1], re.search(r"UNITY_BASE=(\S+)", versions)[1]
        self.assertEqual(1, sum(url == f"{base}/MacEditorTargetInstaller/UnitySetup-Android-Support-for-Editor-{unity}.pkg" for _, url, *_ in lines))
        for want, url, folder, *rename in lines:
            self.assertRegex(want, "^[0-9a-f]{64}$"); self.assertRegex(url, r"^https://(download\.unity3d\.com|dl\.google\.com)/")
            self.assertFalse(folder.startswith("/") or ".." in folder); self.assertLessEqual(len(rename), 1)
        self.assertIn(["SDK/build-tools", "android-16>36.0.0"], [line[2:] for line in lines])


if __name__ == "__main__": unittest.main()
