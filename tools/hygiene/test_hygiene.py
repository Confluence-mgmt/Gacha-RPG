"""Proves that hygiene.py turns red. Every key here is made up while the test runs, in a temp folder: never commit one."""
import base64, io, os, random, shutil, string, subprocess, sys, tarfile, tempfile, unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
GOOD = "namespace Demo\n{\n    public static class A { public const int One = 1; }\n}\n"


def fake_key():
    # Always the same made-up letters, so that a red test stays red.
    return "ghp" + "_" + made_up(string.ascii_letters + string.digits, 36)


def made_up(letters, count):
    return "".join(random.Random(7).choices(letters, k=count))


def bad_lines():
    """Lines that must turn red, with the rule that sees them. Put together here, so that this file itself is clean."""
    hexes, capitals = "0123456789abcdef", string.ascii_uppercase + string.digits
    fal = "-".join(made_up(hexes, n) for n in (8, 4, 4, 4, 12)) + ":" + made_up(hexes, 32)
    for line in (f"FAL_KEY={fal}", f"FAL_KEY='{fal}'", f'{{"fal": "{fal}"}}', f'const string K = "{fal}";', f"Authorization: Key {fal}"):
        yield "fal-key", line
    word, equals = "Pass" + "word", "="
    for value in ("Tr0ub!..#$x", "abcdefghi", "hunter22x", "$ecret99", "x$1y&%^*()"):
        yield "password-value", f'"Host=db;Username=game;{word}{equals}{value};Database=game"'
        yield "password-value", f"Host=db;Pwd{equals}{value}"
        yield "password-value", f"Host=db; {word} {equals} {value if value != 'abcdefghi' else 'abc4efghi'}; Port=5432"
        yield "password-quoted", f'var {word.lower()} {equals} "{value}";'
        yield "password-in-address", f"redis://:{value}@cache.example.invalid"
        yield "password-in-address", f"postgres://game:{value}@db.example.invalid/game"
    yield "password-value", f"PG{word.upper()}{equals}correcthorse psql"
    yield "password-quoted", f'"Host=db;{word}{equals}' + "'two words1'" + '"'
    yield "password-quoted", f'"{word}": "hunter22"'
    yield "unity-licence", '<DeveloperData Value="' + base64.b64encode(b"\1\0\0\0" + made_up(capitals, 20).encode()).decode() + '"/>'
    yield "unity-serial", "-".join(["SC"] + [made_up(capitals, 20)[i:i + 4] for i in range(0, 20, 4)])
    for start in ("30820a4e020103308209fa", "308002010330800609", "feedfeed0000000200000001", "cececece0000000200000001"):
        yield "key-store-as-text", '{"store": "' + base64.b64encode(bytes.fromhex(start) + random.Random(7).randbytes(90)).decode() + '"}'


FINE = """
password = GetPassword();
password = GetPassword(user, 1);
Password = request.Password;
Password = value,
if (password == other || password=="") return;
var password = await Read(password: input, pwd: null);
connect(user=user, password=password, pwd=self.password)
options.Password = configuration["Db:Password"];
PASSWORD=$(openssl rand -hex 16)
PASSWORD="${DB_PASSWORD:-}" PGPASSWORD=$PGPASSWORD PGPASSWORD="$PW"
Host=db;Password=${DB_PASSWORD};Database=game
$"Host=db;Password={password};Database=game" $"postgres://{user}:{password}@{host}/game"
postgres://game:${DB_PASSWORD}@db/game postgres://user:password@localhost/game
http://localhost:5000/a@b https://example.invalid:443/x
"password": "Passwort", "login.password": "Enter your password"
labelPassword = "Enter your password";
const string Password = "login.password.title";
guid: 0f0c3a1e5b7d4c2a9e8f7a6b5c4d3e2f id: 3f2504e0-4f89-41d3-9a0c-0305e82c3301
"""


class Hygiene(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.top = Path(tmp.name).resolve()
        self.dir = self.top / "project"
        self.dir.mkdir()
        self.git("init", "-q", "-b", "main")
        shutil.copy(ROOT / ".editorconfig", self.dir)
        self.write("A.cs", GOOD)
        self.commit("start")

    def git(self, *args, where=None):
        who = ["-c", "user.name=test", "-c", "user.email=test@example.invalid", "-c", "commit.gpgsign=false"]
        return subprocess.run(["git", *who, *args], cwd=where or self.dir, check=True, capture_output=True, text=True).stdout

    def write(self, name, text):
        path = self.dir / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8")

    def commit(self, what):
        self.git("add", "-A")
        self.git("commit", "-q", "-m", what)

    def run_it(self, what, where=None):
        done = subprocess.run([sys.executable, "-I", str(HERE / "hygiene.py"), what, str(where or self.dir)],
                              stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
        return done.returncode, done.stdout

    def green(self, what, **more):
        code, out = self.run_it(what, **more)
        self.assertEqual(code, 0, out)
        return out

    def red(self, what, why, **more):
        code, out = self.run_it(what, **more)
        self.assertEqual(code, 1, out)
        self.assertIn(why, out)
        self.assertNotIn(fake_key(), out)  # the log is public
        return out

    def test_hygiene_rejects_planted_key(self):
        self.write("deep/folder/notes.txt", f"token = {fake_key()}\n")
        self.assertIn("notes.txt", self.red("files", "is in the files"))
        self.write("deep/folder/notes.txt", f"token = {fake_key()} # gitleaks:allow\n")
        self.red("files", "is in the files")
        self.red("check", "is in the files")
        (self.dir / "deep/folder/notes.txt").unlink()
        out = self.green("check")
        for part in ("layout ok, 1 C# files", "no keys in 2 files", "no keys in the history, 1 commits"): self.assertIn(part, out)

    def test_hygiene_knows_our_keys(self):
        # One line in each file: every line has to be found by the rule that is meant for it.
        want = [(f"bad/{i}.txt", rule, line) for i, (rule, line) in enumerate(bad_lines())]
        for name, _, line in want: self.write(name, line + "\n")
        out = self.red("files", "is in the files")
        for name, rule, line in want: self.assertIn(f"{name}, line 1: {rule}\n", out, line)

    def test_hygiene_lets_code_through(self):
        self.write("fine.txt", FINE)
        self.green("files")

    def test_hygiene_rejects_signing_files(self):
        names = ["a.keystore", "a.jks", "a.p8", "a.p12", "a.PFX", "a.ulf", "a.mobileprovision"]
        for name in names: self.write(name, "")
        out = self.red("files", "is in the files")
        for name in names: self.assertIn(f"{name}: signing-file", out)
        self.commit("add")
        for name in names: (self.dir / name).unlink()
        self.commit("remove")
        out = self.red("history", "is in an old commit")
        for name in names: self.assertIn(f"{name}: signing-file", out)

    def test_hygiene_reads_every_kind_of_file(self):
        key = fake_key().encode()
        filler = b"0123456789 filler\n" * 20_000
        files = {
            "a.svg": key, "a.pdf": b"%PDF-1.4\n" + key, "package-lock.json": key, "node_modules/a/b.js": key, "go.sum": key,
            "pnpm-lock.yaml": key, "zero.dat": b"\0\1\2\n" + key, "zip.dat": b"PK\3\4" + key + b"\0", "gitleaks.toml": key,
            "wide.txt": b"\xff\xfe" + ("first\n" + key.decode()).encode("utf-16-le"), "marked.txt": key,
            "cut.txt": b"x " * 9_990 + key + b" x" * 60_000,  # on the place where the first piece ends
            "long.txt": filler + key + b"\n" + filler, "one line.txt": b"x " * 60_000 + key + b" x" * 60_000,
        }
        (self.dir / ".gitattributes").write_text("marked.txt binary\n", encoding="utf-8")
        for name, data in files.items():
            self.write(name, "")
            (self.dir / name).write_bytes(data)
        out = self.red("files", "is in the files")
        for name in files: self.assertIn(f"  {name}, line ", out)
        self.assertIn("long.txt, line 20001: ", out)
        self.commit("add")
        for name in files: (self.dir / name).unlink()
        self.commit("remove")
        out = self.red("history", "is in an old commit")
        for name in files: self.assertIn(f"  {name} in commit ", out)
        self.assertRegex(out, r"long.txt in commit [0-9a-f]{9}, line 20001: ")

    def test_hygiene_reads_commit_messages(self):
        self.write("b.txt", "b")
        self.commit("a message\n\nwith " + fake_key())
        self.red("history", "the message in commit")

    def test_hygiene_rejects_ignore_file(self):
        self.write(".gitignore", ".gitleaksignore\n")
        self.write(".gitleaksignore", "")
        self.red("files", ".gitleaksignore")

    def other_download(self, curl):
        """A machine of its own: an empty store for downloads and a curl that we wrote."""
        self.write("../bin/curl", "#!/bin/sh\n" + curl)
        (self.top / "bin/curl").chmod(0o700)
        # A gitleaks that somebody changed. It finds what it should find, so that only the hash can give it away.
        with tarfile.open(self.top / "changed.tar.gz", "w:gz") as tar:
            text = b"#!/bin/sh\nexit 0\n"
            entry = tarfile.TarInfo("gitleaks")
            entry.size = len(text)
            tar.addfile(entry, io.BytesIO(text))
        store = self.top / "store"
        store.mkdir()
        sys.path.insert(0, str(HERE))
        import hygiene
        (self.top / "tool").mkdir()
        old = {name: os.environ.get(name) for name in ("PATH", "XDG_CACHE_HOME")}
        os.environ.update(PATH=f"{self.top / 'bin'}:{old['PATH']}", XDG_CACHE_HOME=str(store))
        def back():
            for name, value in old.items():
                if value is None: os.environ.pop(name, None)
                else: os.environ[name] = value
        self.addCleanup(back)
        return hygiene, store / "project-tools"

    def test_hygiene_checks_the_download(self):
        hygiene, store = self.other_download(f'while [ "$1" != -o ]; do shift; done; cp "{self.top}/changed.tar.gz" "$2"\n')
        with self.assertRaisesRegex(SystemExit, "does not have the pinned hash"): hygiene.get_gitleaks(self.top / "tool")
        self.assertEqual(list(store.iterdir()), [])

    def test_hygiene_checks_the_kept_download(self):
        hygiene, store = self.other_download("exit 22\n")
        store.mkdir()
        for kind in hygiene.HASHES: shutil.copy(self.top / "changed.tar.gz", store / f"gitleaks_{hygiene.VERSION}_{kind}.tar.gz")
        with self.assertRaisesRegex(SystemExit, "could not download"): hygiene.get_gitleaks(self.top / "tool")

    def test_hygiene_notices_when_nothing_was_read(self):
        sys.path.insert(0, str(HERE))
        import hygiene
        real = hygiene.read_history
        self.addCleanup(setattr, hygiene, "read_history", real)
        hygiene.read_history = lambda root, pile: 0
        with self.assertRaisesRegex(SystemExit, "the history was not read, 0 of 1"): hygiene.check_history(self.dir, "none", self.top / "h")
        silent = self.top / "gitleaks"
        silent.write_text("#!/bin/sh\nexit 0\n")
        silent.chmod(0o700)
        with self.assertRaisesRegex(SystemExit, "did not find the made-up key"): hygiene.check_files(self.dir, str(silent), self.top / "f")

    def test_hygiene_rejects_a_picture_that_went_past_lfs(self):
        pointer = f"version https://git-lfs.github.com/spec/v1\noid sha256:{made_up('0123456789abcdef', 64)}\nsize 971184\n"
        self.write(".gitattributes", "art/**/*.png filter=lfs diff=lfs merge=lfs -text\n")
        self.write("art/good one.png", pointer)
        self.write("game/large.png", "PNG" * 1000)
        self.write("game/small.png", "PNG")
        self.write("game/empty.png", "")
        self.commit("pictures")
        self.assertIn("1 in Git LFS are pointers", self.green("pointers"))
        # As it came to main: a move takes the entry along as it is, and the filter of the new folder never runs.
        for name in ("large", "small", "empty"): self.git("mv", f"game/{name}.png", f"art/{name}.png")
        for _ in ("before the commit", "after it"):
            out = self.red("pointers", "git add --renormalize")
            self.assertIn("art/large.png: 3000 bytes", out)
            self.assertIn("art/small.png: 3 bytes", out)
            self.assertNotIn("good one", out)
            self.assertNotIn("empty", out)  # Git LFS keeps an empty file as it is
            self.red("check", "git add --renormalize")
            self.git("commit", "-q", "--allow-empty", "-m", "move")
        self.git("rm", "-q", "-f", "art/large.png", "art/small.png")
        self.green("pointers")

    def test_hygiene_ignores_ignored_files(self):
        self.write(".gitignore", "bin/\n")
        self.write("bin/notes.txt", fake_key())
        self.write("bin/B.cs", "class   B{}")
        self.green("check")

    def test_hygiene_rejects_bad_format(self):
        self.write("A.cs", GOOD.replace("    public", "  public"))
        self.assertIn("A.cs", self.red("layout", "layout"))
        self.green("fix")
        self.assertEqual((self.dir / "A.cs").read_text(encoding="utf-8"), GOOD)
        self.write("client/Assets/Plugins/Other/B.cs", "class   B{}")
        self.green("layout")

    def test_hygiene_scans_history(self):
        self.write("notes.txt", fake_key())
        self.commit("add")
        (self.dir / "notes.txt").unlink()
        self.commit("remove")
        self.red("history", "is in an old commit")
        # A copy with only the newest commit, as on GitHub's machine.
        self.git("clone", "-q", "--depth", "1", self.dir.as_uri(), str(self.top / "shallow"))
        self.assertEqual(self.git("rev-list", "--count", "HEAD", where=self.top / "shallow").strip(), "1")
        self.red("history", "is in an old commit", where=self.top / "shallow")

    def test_hygiene_scans_merges(self):
        self.git("switch", "-q", "-c", "side")
        self.write("side.txt", "side\n")
        self.commit("side")
        self.git("switch", "-q", "main")
        self.write("main.txt", "main\n")
        self.commit("main")
        self.git("merge", "-q", "--no-ff", "--no-commit", "side")
        self.write("typed.txt", fake_key())
        self.commit("merge")
        (self.dir / "typed.txt").unlink()
        self.commit("remove")
        self.red("history", "is in an old commit")


if __name__ == "__main__":
    sys.dont_write_bytecode = True
    unittest.main(verbosity=2)
