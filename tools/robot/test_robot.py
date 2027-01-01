"""The tools of the robot that plays the real app (T-254), without Unity and without the app. The real files are looked through in the job: .github/workflows/robot.yml."""
import contextlib, io, sys, tempfile, unittest, unittest.mock
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE), str(HERE.parent / "phone")]
import check_game, test_phone  # test_phone: a made-up login and key, put together there so that no text in the repo looks like one

PROGRAM = b"\x7fELF\2\1\1" + bytes(9) + b"\3\0" + (62).to_bytes(2, "little") + bytes(40)
MAIL, KEY = test_phone.LOGIN["UNITY_EMAIL"], test_phone.KEY


def game(**more):
    return {
        "game.x86_64": PROGRAM, "UnityPlayer.so": PROGRAM, "game_Data/globalgamemanagers": b"\0" * 40, "game_Data/Managed/Game.App.dll": test_phone.library_of_net("hello"),
        "game_Data/Managed/Game.TestBuild.dll": b"\0TestBuildFeature\0", "game_Data/Managed/Game.Robot.dll": b"\0RobotRunner\0", "game_Data/Managed/Game.Net.dll": b"\0HouseServer\0", f"game_Data/Plugins/{check_game.NATIVE}": PROGRAM, **more,
    }


class CheckGame(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        # Fetched and proved once for all tests here.
        temp = tempfile.TemporaryDirectory(); cls.addClassCleanup(temp.cleanup)
        hygiene = check_game.check_app.hygiene
        tool = hygiene.get_gitleaks(Path(temp.name))
        kept = unittest.mock.patch.object(hygiene, "get_gitleaks", lambda folder: tool); kept.start(); cls.addClassCleanup(kept.stop)

    def look(self, files, unity=None, env=test_phone.LOGIN, link=None):
        """(what it says, what is handed over)."""
        with tempfile.TemporaryDirectory() as temp:
            temp = Path(temp)
            places = [(temp / "made", files), (temp / "unity/Editor/Data/PlaybackEngines/LinuxStandaloneSupport/Variations", unity or {})]
            for folder, all_files in places:
                for name, data in all_files.items():
                    (folder / name).parent.mkdir(parents=True, exist_ok=True)
                    (folder / name).write_bytes(data)
            if link: (temp / "made" / link).symlink_to("/etc/hostname")
            said, end = io.StringIO(), ""
            with contextlib.redirect_stdout(said):
                try: check_game.main(temp / "made", temp / "out", {**env, "UNITY_ROOT": str(temp / "unity")})
                except SystemExit as error: end = str(error)
            # GitHub takes these lines as an order to hide the value, and shows none of them.
            shown = "".join(line for line in said.getvalue().splitlines(True) if not line.startswith("::add-mask::"))
            return shown + end, sorted(f.relative_to(temp / "out").as_posix() for f in (temp / "out").rglob("*") if f.is_file())

    def test_a_good_one_goes_out_whole(self):
        said, out = self.look(game(**{"game_BurstDebugInformation_DoNotShip/a.txt": b"x"}))
        self.assertIn("ok, 8 files", said)
        self.assertEqual(sorted(game()), out)

    def test_a_key_or_the_login_stops_everything(self):
        for what, data in {"a key": KEY, "the address": MAIL.encode(), "the address as C# keeps it": test_phone.library_of_net("a", MAIL, "b"), "the serial": test_phone.SERIAL.encode()}.items():
            for place in ("game_Data/level0", "game_Data/StreamingAssets/a.json", "game_Data/Managed/Game.Boot.dll"):
                with self.subTest(what, place=place):
                    said, out = self.look(game(**{place: b"\0\0" + data + b"\0"}))
                    self.assertIn("STOPPED", said); self.assertEqual([], out)
                    for value in (KEY.decode(), MAIL, test_phone.SERIAL): self.assertNotIn(value, said)

    def test_what_unity_ships_to_everybody_is_no_key(self):
        odd = PROGRAM + b"\0" + KEY + b"\0"
        self.assertIn("ok", self.look(game(**{"UnityPlayer.so": odd}), unity={"a/UnityPlayer.so": odd})[0])
        self.assertIn("STOPPED", self.look(game(**{"UnityPlayer.so": odd}), unity={"a/UnityPlayer.so": odd + b"\0"})[0], "not the very same file")
        mail = PROGRAM + MAIL.encode()
        self.assertIn("STOPPED", self.look(game(**{"UnityPlayer.so": mail}), unity={"a/UnityPlayer.so": mail})[0], "the login never is")

    def test_it_has_to_be_the_app(self):
        for gone in game():
            with self.subTest(gone):
                files = game(); del files[gone]
                self.assertIn("STOPPED", self.look(files)[0])
        self.assertIn("no program for 64-bit Linux", self.look(game(**{"game.x86_64": b"MZ"}))[0])
        self.assertIn("is a link", self.look(game(), link="game_Data/other")[0])
        self.assertIn("UNITY_PASSWORD is not set", self.look(game(), env={**test_phone.LOGIN, "UNITY_PASSWORD": ""})[0])


if __name__ == "__main__": unittest.main()
