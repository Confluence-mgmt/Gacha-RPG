"""The scripts that make the files for phones (T-173), on made-up ones. The real files are looked through in the job: .github/workflows/phone.yml."""
import base64, ctypes, gzip, hashlib, io, os, re, struct, subprocess, sys, tempfile, unittest, zipfile, zlib
import xml.etree.ElementTree as ET
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import check_app, unpack_pkg

# Put together here, so that no text in the repo looks like a login or a key.
SERIAL = "F4-" + "-".join(["AB12", "CD34", "EF56", "GH78", "JK90"])
LOGIN = {"UNITY_EMAIL": "some.body" + "@" + "example.com", "UNITY_PASSWORD": "-".join(["wörd", "of", "nobody"]), "UNITY_SERIAL": SERIAL, "UNITY_LICENSE": ""}
KEY = b"ghp" + b"_" + hashlib.sha256(b"made up").hexdigest()[:36].encode()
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


def metadata(literals, names=(b"<Module>", b"Awake"), more=b"", version=39):
    """global-metadata.dat as Unity 6000.3 writes it: the head with 31 parts, the literals sorted and with nothing between them, the names with a zero after each, the rest."""
    literals = sorted(literals)
    starts = [sum(map(len, literals[:i])) for i in range(len(literals) + 1)]
    parts = [struct.pack(f"<{len(starts)}I", *starts), b"".join(literals), b"\0".join(names) + b"\0", more] + [b""] * 27
    head, body = struct.pack("<II", 0xFAB11BAF, version), b""
    for part, count in zip(parts, [len(starts), len(literals), len(names)] + [0] * 28):
        head += struct.pack("<III", 380 + len(body), len(part), count)
        body += part + bytes(-len(part) % 4)
    return head + body


META = "assets/bin/Data/Managed/Metadata/global-metadata.dat"


def app(**more):
    return {"lib/arm64-v8a/libunity.so": library(), "assets/bin/Data/x.dat": b"\0TestBuildFeature\0", **more}


class Phone(unittest.TestCase):
    def look(self, files, env=LOGIN, own=(), shipped=None):
        return check_app.keys(list(check_app.contents("game.apk", packed(files)))[1:], env, list(own), shipped)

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
        """IL2CPP writes them one behind the other without a sign between them. MessagePack's own message and a name of Unity are no key together."""
        two = [b"Key was already exists. Key:", b"L2DFalloffDistance2"]
        self.assertIn("generic-api-key", " ".join(self.look({"assets/a": b"".join(two)})), "as one line they look like one, or this test proves nothing")
        value = hashlib.sha256(b"made up too").hexdigest()[:30].encode()
        block = b"-----BEGIN " + b"PRIVATE KEY-----\n" + b"\n".join([base64.b64encode(hashlib.sha512(bytes([i])).digest())[:64] for i in range(6)]) + b"\n-----END " + b"PRIVATE KEY-----"
        harmless = {"two texts": metadata(two), "a password": metadata([b"the Password=", b"theLongNameOfSomething"]), "three": metadata([b"a token:", b"a token: ", b"b8Zt5Lw2Rk9Vb4Nx"]), "names": metadata([b"text"], [b"apiKey", b"L2DFalloffDistance2"])}
        keys = {
            "one text": metadata([*two, KEY]), "right behind another": metadata([b"gho", KEY, b"ghq"]), "with its word": metadata([*two, b"my apiKey = " + value]), "over many lines": metadata([*two, block]),
            "a name": metadata(two, [b"Awake", KEY, b"Start"]), "neither of them": metadata(two, more=b"\1\2" + KEY + b"\3"), "behind the last part": metadata(two) + b"\0" + KEY,
        }
        login = {"a text": metadata([*two, SERIAL.encode()]), "a name": metadata(two, [LOGIN["UNITY_PASSWORD"].encode()]), "the rest": metadata(two, more=LOGIN["UNITY_EMAIL"].encode("utf-16-le"))}
        # All in one app, each in a folder of its own.
        found = self.look({f"{kind}/{where}/global-metadata.dat": data for kind, all_of in (("harmless", harmless), ("keys", keys), ("login", login)) for where, data in all_of.items()})
        self.assertEqual([], [line for line in found if "harmless/" in line])
        for where in keys:
            with self.subTest(where): self.assertEqual(1, sum(f"keys/{where}/" in line for line in found), "found, and once")
        for where in login:
            with self.subTest(login=where): self.assertTrue(any(f"login/{where}/" in line and "a value of the login" in line for line in found))

    def test_no_byte_of_the_program_file_is_left_out(self):
        data = metadata([b"one", b"two", b"three"], more=b"more") + b"the end"
        self.assertEqual(data.replace(b"\0", b""), b"".join(check_app.program(data)).replace(b"\0", b""))

    def test_a_program_file_that_nobody_understands_is_a_fault(self):
        good, starts = metadata([b"one text", b"two texts"]), 380
        list(check_app.program(good))
        for why, data in {
            "another version": metadata([b"one text"], version=106), "an older one": metadata([b"one text"], version=31), "no head": b"\0" + good[1:], "empty": b"", "only a head": good[:380], "half a head": good[:100],
            "cut in the texts": good[:400], "cut in the names": good[:-12], "a part begins in the head": good[:8] + struct.pack("<I", 300) + good[12:], "parts that overlap": good[:20] + struct.pack("<I", 380) + good[24:],
            "a table that counts wrong": good[:16] + struct.pack("<I", 9) + good[20:], "starts that go back": good[:starts] + struct.pack("<III", 0, 9, 8) + good[starts + 12:], "a start behind the end": good[:starts + 8] + struct.pack("<I", 99) + good[starts + 12:],
            "a first text that is left out": good[:starts] + struct.pack("<I", 1) + good[starts + 4:],
        }.items():
            with self.subTest(why), self.assertRaises(check_app.Fault): list(check_app.program(data))
        # In the search itself: by the name in both kinds of files, and by how it begins under any other name.
        for name, data in ((META, good[:400]), ("base/" + META, b""), ("assets/other.name", metadata([b"one text"], version=40))):
            with self.subTest(name), self.assertRaises(check_app.Fault): self.look({name: data})

    def test_a_find_is_described_and_not_shown(self):
        value = hashlib.sha256(b"made up as well").hexdigest()[:32]
        line, = self.look({META: metadata([b"some words", b"my apiKey = " + value.encode()])})
        for part in ("generic-api-key", "after apiKey", "32 long", "small letters, digits", "sha256 " + hashlib.sha256(value.encode()).hexdigest()[:12]): self.assertIn(part, line)
        self.assertNotIn(value[:6], line)
        # Whoever has the hash of a word that a person made up finds the word. And what stands before a value can be a value too.
        word = "-".join(["Sun", "Moon", "4711", "and", "more"])
        line, = self.look({"assets/a": f"password={word};".encode()})
        self.assertIn("password-value", line); self.assertNotIn("sha256", line); self.assertNotIn(word[:4], line)
        self.assertNotIn(hashlib.sha256(word.encode()).hexdigest()[:12], line)
        line, = self.look({"assets/a": b"postgres://" + b"mister:" + word.encode() + b"@host/a"})
        self.assertIn("password-in-address", line); self.assertNotIn("mister", line); self.assertNotIn(word[:4], line)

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
            self.assertEqual([], check_app.read_private(file, Path(temp)))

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
        self.assertIn("nothing", " ".join(check_app.asked(FINE, [("a", b"TestBuildFeature")], "test", 12)), "no library at all")
        self.assertEqual({"arm64-v8a"}, check_app.libraries(["base/lib/arm64-v8a/libunity.so", "assets/lib/readme.txt"]), "in an .aab too")

    def test_the_store_gets_no_test_build(self):
        real = ("com.example.game", 12, 29, 36, False)
        files = [("lib/arm64-v8a/libunity.so", library())]
        self.assertEqual([], list(check_app.asked(real, files, "store", 12)))
        self.assertIn("the fight without a server is in it", list(check_app.asked(real, list(app().items()), "store", 12)))
        self.assertIn("the fight without a server is missing", list(check_app.asked(FINE, files, "test", 12)))
        self.assertEqual(1, len(list(check_app.asked(FINE, files, "store", 12))), "the id of a test build")
        self.assertEqual(1, len(list(check_app.asked(real, list(app().items()), "test", 12))), "the id of the store")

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
