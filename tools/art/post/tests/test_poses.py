"""One test for each line of "Done when" in T-094 that belongs to the pictures: grid, checks, holds, comparison, the whole way."""
import hashlib
import json
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

from artpost import grid, papers
from artpost.compare import BACKS, FIGURE, compare, read_pack
from artpost.holds import lengths
from artpost.look import NOTHING, Still, family
from artpost.run import run
from artpost.settings import InputError, timing
from tests import pixel


class Grid(unittest.TestCase):
    def test_grid_reader_gives_back_a_drawn_figure(self):
        want, _ = pixel.figure()
        read = grid.read(pixel.model(want))
        self.assertAlmostEqual(read.about["cell"][0], 9.3, delta=.02)
        self.assertEqual(read.picture.shape, (256, 256, 4))
        self.assertGreaterEqual(pixel.right(read.picture, want), .98, read.about)
        self.assertEqual(set(np.unique(read.picture[..., 3])), {0, 255})
        # As a pose: with the colors of the still, exactly, whatever the size of a cell.
        for how in (dict(cell=8.0, start=(0, 0)), dict(cell=6.4, blur=.8, seed=2), dict(cell=9.3, drift=.4, seed=3), dict(cell=8.0, screen=pixel.MAGENTA, noise=8, start=(0, 0)), dict(cell=12.6, blur=2.0)):
            with self.subTest(**how):
                pose, _ = pixel.figure(arm=130, lean=-4)
                back = grid.read(pixel.model(pose, **how), want)
                self.assertGreaterEqual(pixel.right(back.picture, pose), .98, back.about)
                colors = lambda p: {tuple(c) for c in p[p[..., 3] > 0][:, :3].tolist()}
                self.assertLessEqual(colors(back.picture), colors(want))

    def test_picture_without_grid_is_refused(self):
        for img in (pixel.painting(), np.full((900, 900, 3), 90, np.uint8), cv2.resize(pixel.model(pixel.figure()[0], cell=8), (640, 640), interpolation=cv2.INTER_AREA)):
            with self.assertRaisesRegex(InputError, "no clear pixel grid"): grid.read(img)
        squeezed = cv2.resize(pixel.model(pixel.figure()[0], cell=10), (2560, 1900), interpolation=cv2.INTER_LINEAR)
        with self.assertRaisesRegex(InputError, "not square"): grid.read(squeezed)

    def test_a_small_color_of_its_own_outlives_many_shades(self):
        """Kaeda's green eyes, 9 cells, went grey: 48 shades of coat and hair were used more often. A mix with the screen must still go."""
        key, eye, mix = np.float32([255, 0, 0]), np.float32([40, 150, 20]), np.float32([145, 10, 30])  # On blue, dark red mixes to violet.
        shades = np.float32([(10 + 30 * (n % 4), 10 + 32 * (n // 4 % 4), 80 + 55 * (n // 16)) for n in range(64)])
        cells = np.tile(key, (60, 60, 1))
        cells[10:50, 10:50] = mix  # Two cells wide all round, so that its inner row counts as inside.
        cells[12:48, 12:48] = shades[np.arange(36 * 36).reshape(36, 36) % 64]
        cells[30:33, 30:33] = eye
        found = grid._own_colors(cells, key)
        off = lambda color: float(np.abs(found - color).max(axis=1).min())
        self.assertEqual(len(found), 48)
        self.assertLess(off(eye), 3)
        self.assertGreater(off(mix), 30)

    def test_the_rim_of_a_pose_gets_no_color_that_the_still_has_only_inside(self):
        """The colors are those of u01: a slate rim on magenta is just what green eyes with some magenta would give, so a green line ran
        along her sword."""
        line, eye, slate = (49, 52, 58), (48, 102, 16), (92, 67, 67)

        def plain(pic):  # Only outline and skin, or a cloth lies nearer to the slate than the outline does.
            out, seen = pic.copy(), pic[..., 3] > 0
            ink = (pic[..., :3] == pixel.INK).all(axis=2) & seen
            out[seen, :3] = pixel.SKIN
            out[ink, :3] = line
            return out
        still, pose = plain(pixel.figure()[0]), plain(pixel.figure(arm=130, lean=-4)[0])
        for pic in still, pose: pic[150:153, 128:131, :3] = eye
        seen = (pose[..., 3] > 0).astype(np.uint8)
        rim = (seen > 0) & (cv2.erode(seen, np.ones((3, 3), np.uint8)) == 0)
        pose[rim, :3] = slate
        got = grid.read(pixel.model(pose, cell=8.0, noise=0, blur=0, screen=pixel.MAGENTA, start=(0, 0)), still).picture
        green = (got[..., :3] == eye).all(axis=2) & (got[..., 3] > 0)
        self.assertEqual(int(green.sum()), 9)  # The eyes stay, nothing is added.

    def test_a_still_that_leaves_the_family_is_said(self):
        still, _ = pixel.figure()
        shades = still.copy()  # The drawn figure has 11 colors. Each cell of the coat gets one of 30.
        for n, (y, x) in enumerate(np.argwhere((still[..., :3] == pixel.COAT).all(axis=2))): shades[y, x, 0] += n % 30
        self.assertEqual(family(shades), [])
        self.assertIn("Is the shading missing", " ".join(family(still)))
        for tall, words in ((90, "are the ends"), (94, "small units only"), (118, "giant units only"), (156, "are the ends")):
            self.assertTrue([n for n in family(pixel.figure(tall=tall)[0]) if words in n], (tall, family(pixel.figure(tall=tall)[0])))
        # Ruling R77: a unit says in its own file how many rows it has, and is held against that alone.
        self.assertEqual([n for n in family(pixel.figure(tall=146)[0], 146) if "high" in n], [])
        self.assertIn("this unit has 146 rows", " ".join(family(still, 146)))
        pale = shades.copy()
        pale[(pale[..., :3] == pixel.INK).all(axis=2), :3] = (200, 200, 200)
        self.assertIn("of the outline is dark", " ".join(family(pale)))

    def test_a_giant_stands_on_a_larger_frame(self):
        """The tank has 320 x 320 with his feet on 160,296, a hero 256 x 256 with 128,232. Same pixels, only more room."""
        want, _ = pixel.figure(tall=146)
        got = grid.read(pixel.model(want), size=320).picture
        self.assertEqual(got.shape, (320, 320, 4))
        self.assertGreaterEqual(pixel.right(got[64:, 32:288], want), .98)
        self.assertEqual([n for n in Still(got).notes(got) if "ground line" in n], [])
        again = grid.read(pixel.model(want), got).picture  # A pose stands on the frame of its still.
        self.assertGreaterEqual(pixel.right(again, got), .98)
        with tempfile.TemporaryDirectory() as folder:
            unit, out = Path(folder) / "u07", Path(folder) / "pack"
            unit.mkdir()
            Image.fromarray(got[..., [2, 1, 0, 3]]).save(unit / "still.png")
            (unit / "unit.json").write_text(json.dumps({"unit": "u07", "kind": "unit", "pixels": True, "master": "still.png", "anchors": {"fist": [300, 200]},
                                                       "actions": {"idle": {"poses": [{"picture": "still.png"}]}}}), encoding="utf-8")
            run(unit, out, partial=True)
            doc = json.loads((out / "animation.json").read_text(encoding="utf-8"))
            self.assertEqual((doc["frame_size"], doc["pivot"]), ([320, 320], [160, 296]))
        with self.assertRaisesRegex(InputError, "frame"): grid.read(pixel.model(want), size=300)

    def test_the_rows_of_a_unit_are_read_from_its_own_file(self):
        with tempfile.TemporaryDirectory() as folder:
            unit = Path(folder) / "u07"
            out = unit / "still" / "pixels" / "pixels.png"
            self.assertEqual(papers.figure_of(out), {})
            unit.mkdir()
            (unit / "figure.json").write_text('{"rows": 146, "frame": 320, "feet": [160, 296]}', encoding="utf-8")
            self.assertEqual((papers.figure_of(out)["rows"], papers.figure_of(out)["frame"]), (146, 320))
            (unit / "figure.json").write_text('{"rows": "tall"}', encoding="utf-8")
            with self.assertRaisesRegex(InputError, "rows"): papers.figure_of(out)
            (unit / "figure.json").write_text('{"rows": 146, "frame": 320, "feet": [128, 232]}', encoding="utf-8")
            with self.assertRaisesRegex(InputError, "feet"): papers.figure_of(out)
            for crown in ('[128]', '"high"', '[128, 232]', '[300, 100]'):
                (unit / "figure.json").write_text('{"rows": 104, "frame": 256, "feet": [128, 232], "crown": %s}' % crown, encoding="utf-8")
                with self.assertRaisesRegex(InputError, "crown"): papers.figure_of(out)

    def test_a_staff_or_hat_above_the_head_is_not_counted_where_the_crown_is_marked(self):
        still, _ = pixel.figure()
        top = int(np.flatnonzero((still[..., 3] > 0).any(axis=1))[0])
        rows = 232 - top
        still[top - 60:232, 170:174] = (90, 70, 50, 255)  # A staff, much longer than the figure.
        still[top - 60:top - 30, 150:200] = (90, 70, 50, 255)
        self.assertTrue([n for n in family(still, rows) if "px high" in n])
        self.assertFalse([n for n in family(still, rows, 232 - top) if "px high" in n])
        self.assertTrue([n for n in family(still, rows, 232 - top + 5) if "px high" in n])

    def test_grid_command_uses_figure(self):
        """As typed, for a giant with a staff: he fits only on his own frame, and only his own rows and the marked crown make his height right."""
        big, _ = pixel.figure(tall=146)
        big[26:232, 170:174] = big[26:60, 150:200] = (90, 70, 50, 255)  # 60 rows above his head.
        with tempfile.TemporaryDirectory() as tmp:
            tmp = Path(tmp)
            cv2.imwrite(str(tmp / "big.png"), pixel.model(big, cell=8.0, start=(0, 0)))

            def typed(name, **told):
                (tmp / name).mkdir()
                (tmp / name / "figure.json").write_text(json.dumps({"rows": 146, "frame": 320, "feet": [160, 296], "crown": [160, 150], **told}), encoding="utf-8")
                out = tmp / name / "still/pixels/pixels.png"
                done = subprocess.run([sys.executable, "-m", "artpost", "grid", str(tmp / "big.png"), "--out", str(out)], capture_output=True, text=True, cwd=Path(__file__).resolve().parent.parent)
                self.assertEqual(done.returncode, 0, done.stdout + done.stderr)
                return done.stdout, cv2.imread(str(out), cv2.IMREAD_UNCHANGED).shape
            said, shape = typed("right")
            self.assertEqual(shape, (320, 320, 4))
            self.assertNotIn("px high", said)
            self.assertIn("146 px high, this unit has 120 rows", typed("rows", rows=120)[0])
            self.assertIn("136 px high, this unit has 146 rows", typed("crown", crown=[160, 160])[0])
            self.assertIn("206 px high, this unit has 146 rows", typed("none", crown=None)[0])

    def test_the_first_ten_stills_have_their_papers(self):
        root = Path(__file__).resolve().parents[4]
        for unit in ("u01", "u02", "u03", "u04", "u05", "u07", "u08", "u10", "u14", "u15"):
            still = root / "art-src" / "units" / unit / "still" / "pixels" / "pixels.png"
            told = papers.figure_of(still)
            self.assertTrue({"rows", "frame", "feet", "key_art", "face"} <= set(told), unit)
            self.assertTrue((root / told["key_art"]).is_file(), unit)
            self.assertEqual(papers.faults(still), [], unit)

    def test_the_check_of_the_papers_sees_each_fault(self):
        """On a machine without Git LFS the ten above are pointers. So here every rule meets a picture that breaks it."""
        good, _ = pixel.figure(tall=104)
        shades = good.copy()
        for n, (y, x) in enumerate(np.argwhere(good[..., 3] > 0)): shades[y, x, :3] = (n % 60, 0, 0)
        with tempfile.TemporaryDirectory() as tmp:
            unit = Path(tmp) / "u99"
            still = unit / "still/pixels/pixels.png"
            still.parent.mkdir(parents=True)
            (unit / "figure.json").write_text('{"rows": 104, "frame": 256, "feet": [128, 232]}', encoding="utf-8")
            whole = {"prompt": "a figure", "model": "m", "date": "2026-12-27T01:53:40Z", "terms": {"read_on": "2026-12-27", "sentence": "may be sold"}, "cost": {"usd": 0, "state": "part of the large picture"}}

            def said(picture=good, pointer=False, **change):
                data = cv2.imencode(".png", picture)[1].tobytes()
                sum_ = hashlib.sha256(data).hexdigest()
                still.write_bytes(f"version https://git-lfs.github.com/spec/v1\noid sha256:{sum_}\nsize {len(data)}\n".encode() if pointer else data)
                (still.parent / "asset.json").write_text(json.dumps({"file": {"sha256": sum_}, **whole, **change}), encoding="utf-8")
                return papers.faults(still)
            self.assertEqual((said(), said(pointer=True)), ([], []))
            for name, wrong in (("prompt", (None, "", " ")), ("model", (None, 3)), ("date", (None, "yesterday")), ("terms", (None, {}, {"read_on": "2026-12-27"}, {"sentence": "x"})), ("cost", (None, {}, {"usd": "0", "state": "x"}, {"usd": -1, "state": "x"}, {"usd": 0}))):
                for value in wrong:
                    for pointer in (True, False): self.assertEqual(said(pointer=pointer, **{name: value}), [f"the papers have no {name}"], value)
            for pointer in (True, False): self.assertEqual(said(pointer=pointer, file={"sha256": "0" * 64}), ["the papers describe another picture"])
            self.assertIn("the canvas is not 256 x 256", " ".join(said(good[:, 1:])))
            self.assertIn("the canvas is not 256 x 256", " ".join(said(good[..., :3])))
            self.assertEqual(said(shades), ["60 colors, 48 are the most"])
            self.assertEqual(said(pixel.figure(tall=98)[0]), ["98 rows high, its figure.json says 104"])

    def test_feet_are_always_checked(self):
        with tempfile.TemporaryDirectory() as folder:
            out = Path(folder) / "u07/still/pixels.png"
            (Path(folder) / "u07").mkdir()

            def told(**about):
                (Path(folder) / "u07/figure.json").write_text(json.dumps({"rows": 104, **about}), encoding="utf-8")
                return papers.figure_of(out)
            for about, feet in (({}, [128, 232]), ({"feet": [128, 232]}, [128, 232]), ({"frame": 320}, [160, 296]), ({"frame": 320, "feet": [160, 296]}, [160, 296])): self.assertEqual(told(**about)["feet"], feet)
            for wrong in ([160, 296], [128, 231], [128], [], "low", 232, None, {"x": 128}, [[128], 232]):  # Without a frame they are held against 256.
                for more in ({}, {"crown": [128, 128]}, {"frame": 256}):
                    with self.assertRaisesRegex(InputError, "feet must be"): told(feet=wrong, **more)
            for wrong in ("256", 300, 256.0, None, True, [256], {}):
                with self.assertRaisesRegex(InputError, "frame must be"): told(frame=wrong)

    def test_grid_edges(self):
        with tempfile.TemporaryDirectory() as folder:
            for rows in (0, -1, True, 104.0, None):
                (Path(folder) / "figure.json").write_text(json.dumps({"rows": rows}), encoding="utf-8")
                with self.assertRaisesRegex(InputError, "rows must be a whole number"): papers.figure_of(Path(folder) / "still/pixels.png")
        # 49 colors, one too many. The two nearest become one and count together, so it is used more than the third.
        others = [(10 + 40 * (n % 3), 10 + 60 * (n // 3 % 4), 20 + 75 * (n // 12)) for n in range(46)]
        cells = np.tile(np.float32([255, 0, 0]), (90, 90, 1))
        many = [color for color in others for _ in range(100)] + [(200, 200, 200)] * 50 + [(150, 240, 240)] * 40 + [(150, 240, 215)] * 30
        cells[10:80, 10:80] = np.float32(many + [others[0]] * (4900 - len(many))).reshape(70, 70, 3)
        found = [tuple(c) for c in grid._own_colors(cells, np.float32([255, 0, 0])).astype(int).tolist()]
        self.assertEqual(len(found), 48)
        self.assertNotIn((150, 240, 215), found)
        self.assertLess(found.index((150, 240, 240)), found.index((200, 200, 200)))  # 70 cells against 50.

    def test_a_grid_that_drifts_is_followed(self):
        still, _ = pixel.figure()
        pose, _ = pixel.figure(arm=130, lean=-4)
        for cell, drift in ((8.0, .8), (8.0, 1.2), (9.3, 1.2)):  # So many cells the lines are off, in the middle of each half.
            read = grid.read(pixel.model(pose, cell=cell, drift=drift, start=(0, 0)), still)
            self.assertGreaterEqual(pixel.right(read.picture, pose), .98, (cell, drift, read.about))

    def test_what_may_be_wrong_is_said(self):
        still, _ = pixel.figure()
        pose, _ = pixel.figure(arm=130, lean=-4)
        self.assertEqual(grid.read(pixel.model(pose, cell=8.0, start=(0, 0)), still).about["look"], [])
        for how, words in ((dict(cell=8.0, drift=2.0), "rows may be missing or double"), (dict(cell=9.3, drift=2.5), "rows may be missing or double"), (dict(cell=9.3, blur=3.0), "the grid is weak"), (dict(cell=8.0, blur=2.5), "the grid is weak")):
            said = grid.read(pixel.model(pose, start=(0, 0), **how), still).about["look"]
            self.assertTrue([s for s in said if words in s], (how, said))

    def test_clothes_near_the_color_of_the_screen_do_not_vanish_silently(self):
        """A coat of 30, 160, 74 before the green 0, 177, 64."""
        def dressed(color):
            img, _ = pixel.figure()
            img[(img[..., :3] == pixel.COAT).all(axis=2), :3] = color
            return grid.read(pixel.model(img, noise=5)).about["look"]
        self.assertIn("cleared, but their color is not quite the background's", " ".join(dressed((74, 160, 30))))
        self.assertEqual(dressed((128, 72, 62)), [])
        self.assertEqual(grid.read(pixel.model(pixel.figure()[0], noise=8, blur=1.5)).about["look"], [])  # Noise and soft rims are no clothes.

    def test_a_small_picture_with_cells_is_not_taken_for_pixels(self):
        still, _ = pixel.figure()
        twice = np.where(still[..., 3:] > 0, still[..., :3], np.uint8(pixel.GREEN)).repeat(2, 0).repeat(2, 1)
        self.assertEqual(pixel.right(grid.read(twice, still).picture, still), 1)  # Enlarged exactly: known for sure.
        noisy = np.clip(twice + np.random.RandomState(1).normal(0, 4, twice.shape), 0, 255).astype(np.uint8)
        with self.assertRaisesRegex(InputError, "no clear pixel grid"): grid.read(noisy, still)

    def test_a_mixed_cell_belongs_to_its_larger_half(self):
        green, coat = np.float32(pixel.GREEN), np.float32(pixel.COAT)
        for share, clear in ((.05, True), (.2, True), (.4, True), (.6, False), (.8, False)):
            which, _, _ = grid._pick((green + share * (coat - green))[None, None], green, np.float32([pixel.COAT, pixel.STEEL]))
            self.assertEqual(which[0, 0] < 0, clear, share)

    def test_no_rim_keeps_the_screen(self):
        want, _ = pixel.figure()
        read = grid.read(pixel.model(want, blur=3.0, noise=3))  # So soft that every rim cell is mixed.
        solid = read.picture[read.picture[..., 3] > 0][:, :3].astype(int)
        self.assertLess((solid[:, 1] - np.maximum(solid[:, 0], solid[:, 2])).max(), 20)
        self.assertTrue((read.picture[180, 100:104, 3] == 0).all())  # The gap beside the body is open.

    def test_the_soles_stand_on_the_ground_line(self):
        still, _ = pixel.figure()
        for shift in (-9, 6):
            pose = np.roll(pixel.figure(arm=5)[0], shift, axis=0)  # The blade hangs lower than the soles in none of them.
            back = grid.read(pixel.model(pose, cell=8.0, start=(0, 0)), still)
            self.assertEqual((grid.ground_of(back.picture, grid.boots_of(still)), back.about["moved_down"]), (232, -shift))
        low, _ = pixel.figure(arm=-10, blade=52)
        self.assertGreater(np.flatnonzero((low[..., 3] > 0).any(axis=1))[-1], 231)  # Here it does hang lower.
        self.assertEqual(grid.read(pixel.model(low, cell=8.0, start=(0, 0)), still).about["moved_down"], 0)
        self.assertEqual(grid.read(pixel.model(np.roll(still, -20, axis=0), cell=8.0, start=(0, 0)), still, lift=20).about["moved_down"], 0)

    def test_a_figure_in_the_color_of_its_screen_is_refused(self):
        with self.assertRaisesRegex(InputError, "too close to its background"): grid.read(pixel.model(pixel.figure()[0], screen=pixel.COAT), pixel.figure()[0])

    def test_a_picture_that_is_pixels_already_only_gets_the_colors(self):
        still, _ = pixel.figure()
        pose, _ = pixel.figure(arm=90)
        near = pose.copy()
        near[pose[..., 3] > 0, :3] = np.clip(near[pose[..., 3] > 0][:, :3].astype(int) + 4, 0, 255)  # A seller's shades, a little off.
        self.assertEqual(pixel.right(grid.read(near, still).picture, pose), 1)

    def test_the_papers_go_along(self):
        with tempfile.TemporaryDirectory() as tmp:
            old, new = Path(tmp) / "a/generated.png", Path(tmp) / "b/hit.png"
            old.parent.mkdir()
            old.write_bytes(b"large")
            record = {"schema": "asset.v1", "kind": "pose", "reservation": "r1", "request_id": "q1", "ledger_status": "done", "trial": "a", "cost": {"usd": 0.6, "state": "held"}, "review": {"verdict": "approved"}, "changes": [],
                      "references": [{"path": "x"}], "file": {"name": "generated.png", "sha256": hashlib.sha256(b"large").hexdigest()}}
            (old.parent / "asset.json").write_text(json.dumps(record))
            self.assertTrue(papers.save(pixel.figure()[0], old, new, {"cell": [8, 8]}))
            made = json.loads((new.parent / "asset.json").read_text())
            self.assertEqual((made["kind"], made["references"], made["review"], made["cost"]["usd"], made["file"]["sha256"]), ("pose", [{"path": "x"}], None, 0, hashlib.sha256(new.read_bytes()).hexdigest()))
            self.assertEqual((made["changes"][0]["from_sha256"], made["from"]), (record["file"]["sha256"], {"reservation": "r1", "request_id": "q1", "ledger_status": "done", "trial": "a", "sha256": record["file"]["sha256"]}))
            self.assertFalse({"reservation", "request_id", "ledger_status", "trial"} & set(made))
            with self.assertRaisesRegex(InputError, "Take a new folder"): papers.save(pixel.figure()[0], old, new, {})
            old.write_bytes(b"another")
            with self.assertRaisesRegex(InputError, "describes another picture"): papers.save(pixel.figure()[0], old, Path(tmp) / "c/hit.png", {})


class Look(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        still, cls.ends = pixel.figure()
        cls.still = Still(still, cls.ends)

    def said(self, words, picture, **more):
        found = [n for n in self.still.notes(picture, **more) if words in n]
        self.assertTrue(found, f"{words}: {self.still.notes(picture, **more)}")
        return found[0]

    def test_longer_weapon_is_reported(self):
        self.assertAlmostEqual(self.still.weapon[0], 36, delta=3)
        for arm in (0, 40, 95, 130, 170): self.assertEqual(self.still.notes(pixel.figure(arm=arm)[0]), [], arm)
        for blade, word in ((44, "longer"), (28, "shorter")):
            for arm in (40, 130): self.said(word, pixel.figure(arm=arm, blade=blade)[0])
        long, ends = pixel.figure(arm=130, blade=44)
        self.assertIn("23% longer", self.said("longer", long, weapon=ends))  # The two ends by hand.
        self.assertEqual(self.still.notes(pixel.figure(arm=130)[0], weapon=pixel.figure(arm=130)[1]), [])

    def test_other_faults_are_pointed_at(self):
        fine, _ = pixel.figure(arm=130)
        self.said("second weapon", pixel.figure(arm=130, second=True)[0])
        self.assertIn("104 px high", self.said("the still 100", pixel.figure(arm=130, tall=104)[0]))
        self.said("3 px above the ground line", np.roll(fine, -3, axis=0))
        self.assertFalse([n for n in self.still.notes(np.roll(fine, -3, axis=0), leap=True) if "ground line" in n])
        dusty = fine.copy(); dusty[20:24, 20:24] = (*pixel.INK, 255)
        self.said("16 stray pixels in 1 place", dusty)
        painted = fine.copy(); painted[160:200, 118:140] = (60, 200, 60, 255)
        self.said("colors that the still does not have", painted)
        shade = fine.copy(); shade[(fine[..., :3] == pixel.COAT).all(axis=2), 0] += 2
        self.said("1 shades are not exactly", shade)
        gone = fine.copy(); gone[(fine[..., :3] == pixel.STEEL).all(axis=2)] = (*pixel.INK, 255)
        self.said("not to be found", gone)
        for note in self.still.notes(painted): self.assertNotRegex(note, r"\b(good|passed|fine|ok)\b")
        self.assertIn("does not mean it is good", NOTHING)


POSES = {"idle": [dict(arm=40), dict(arm=42, lean=1), dict(arm=44, lean=2), dict(arm=42, lean=1)],
         "skill": [dict(arm=20, lean=-2), dict(arm=100, lean=-5), dict(arm=165, lean=-8), dict(arm=95, lean=9), dict(arm=60, lean=12), dict(arm=30, lean=7), dict(arm=35, lean=3)]}


def write_unit(folder, blade=36, **more):
    folder.mkdir(parents=True)
    still, ends = pixel.figure(blade=blade)
    cv2.imwrite(str(folder / "still.png"), still)
    actions = {}
    for name, poses in POSES.items():
        rows = []
        for i, pose in enumerate(poses, 1):
            cv2.imwrite(str(folder / f"{name}_{i}.png"), pixel.figure(blade=blade, **pose)[0])
            rows.append({"picture": f"{name}_{i}.png"})
        actions[name] = {"poses": rows}
    actions["skill"].update(hit=4, effects=[{"frame": 9, "id": "fx_slash", "at": "weapon"}])
    job = {"unit": "u_drawn", "kind": "unit", "pixels": True, "master": "still.png", "weapon": ends, "anchors": {"weapon": [90, 180]}, "actions": actions, **more}
    (folder / "unit.json").write_text(json.dumps(job))
    return job


class Held(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.tmp = tempfile.TemporaryDirectory()
        cls.dir = Path(cls.tmp.name)
        cls.job = write_unit(cls.dir / "unit")
        cls.report = run(cls.dir / "unit", cls.dir / "out", partial=True)
        cls.doc = json.loads((cls.dir / "out/animation.json").read_text())

    @classmethod
    def tearDownClass(cls): cls.tmp.cleanup()

    def test_held_pose_is_stored_once(self):
        skill = [json.dumps(s) for s in self.doc["actions"]["skill"]["sprites"]]
        self.assertEqual((len(skill), len(set(skill))), (20, 7))
        self.assertEqual(self.report["actions"]["skill"]["holds"], [2, 2, 4, 4, 2, 3, 3])  # 8 frames to the hit on 9, which stands to 12
        self.assertEqual((len(set(skill[4:8])), len(set(skill[8:12])), skill[7] == skill[8]), (1, 1, False))
        idle = [json.dumps(s) for s in self.doc["actions"]["idle"]["sprites"]]
        self.assertEqual((len(idle), len(set(idle))), (24, 3))  # The second and the fourth are the same picture.
        rects = {json.dumps((s["atlas"], s["rect"])) for a in self.doc["actions"].values() for s in a["sprites"]}
        self.assertEqual(len(rects), 10)
        _, frames = read_pack(self.dir / "out")
        for i, n in enumerate(self.report["actions"]["skill"]["source_frames"]):
            want, _ = pixel.figure(**POSES["skill"][n - 1])
            self.assertEqual(pixel.right(frames["skill"][1][i], want), 1)

    def test_holds_come_from_the_table_or_from_the_person(self):
        table, one = timing("unit"), [{}]
        self.assertEqual(lengths("skill", table["skill"], one * 2, 2), [8, 12])
        self.assertEqual(lengths("arts", table["arts"], one * 5, 3), [4, 9, 6, 5, 6])
        self.assertEqual(lengths("basic_1", table["basic_1"], one * 6, 5), [1, 1, 1, 1, 3, 5])
        self.assertEqual(sum(lengths("ko", table["ko"], one * 5)), 16)
        by_hand = [{"hold": n} for n in (3, 5, 7, 5)]
        self.assertEqual(lengths("skill", table["skill"], by_hand, 3), [3, 5, 7, 5])
        for poses, hit, words in ((by_hand, 2, "strike must begin on frame 9"), (by_hand[:3], 3, "add up to 15 frames, the action has 20"), ([{"hold": 8}, {}], 2, "every pose a hold, or none"),
                                  (one * 3, None, "which pose is the strike"), (one * 3, 1, "at least one pose must come before"), (one * 21, 2, "21 poses, but only 20"), (one * 12, 2, "too many poses")):
            with self.assertRaisesRegex(InputError, words): lengths("skill", table["skill"], poses, hit)

    def test_pack_keeps_the_players_format(self):
        """The same keys and rules that client/Assets/Game/FramePlayer/Logic/FrameSet.cs reads and refuses by."""
        doc = self.doc
        self.assertEqual((set(doc), doc["frame_size"], doc["pivot"], doc["fps"]), ({"unit", "fps", "pivot", "frame_size", "atlases", "anchors", "actions"}, [256, 256], [128, 232], 24))
        for name, a in doc["actions"].items():
            self.assertLessEqual({"frames", "loop", "hits", "effects", "sprites"}, set(a))
            self.assertEqual((len(a["sprites"]), type(a["loop"])), (a["frames"], bool))
            for s in a["sprites"]:
                (x, y, w, h), size = s["rect"], doc["atlases"][s["atlas"]]["size"]
                self.assertTrue(min(x, y) >= 0 and min(w, h) > 0 and x + w <= size[0] and y + h <= size[1])
        skill = doc["actions"]["skill"]
        self.assertEqual((skill["hits"], skill["smear"], skill["effects"][0]["at"] in doc["anchors"]), ([9], 8, True))
        for atlas in doc["atlases"]:
            with Image.open(self.dir / "out" / atlas["file"]) as img: self.assertEqual(list(img.size), atlas["size"])

    def test_the_sheets_never_say_that_poses_passed(self):
        for name in ("contact_sheet.png", "quarter_speed.webp", "held_poses.png"): self.assertTrue((self.dir / "out" / name).is_file(), name)
        self.assertFalse(list((self.dir / "out").glob("smear_*")))
        here = Path(__file__).resolve().parent.parent
        said = subprocess.run([str(here / "run.sh"), "run", str(self.dir / "unit"), "--out", str(self.dir / "again"), "--partial"], capture_output=True, text=True)
        self.assertEqual(said.returncode, 0, said.stderr)
        self.assertIn("skill: poses held for 2, 2, 4, 4, 2, 3, 3 frames", said.stdout)
        self.assertNotIn("passed", said.stdout)
        self.assertIn("look here", said.stdout)

    def test_wrong_units_are_refused(self):
        for i, (change, words) in enumerate((({"kind": "boss"}, "not planned yet"), ({"actions": {"idle": {"clip": "idle.mp4"}}}, "as the guide of a pose"), ({"screen": "green"}, "'screen' is not known"),
                                             ({"actions": {"idle": {"poses": [{"picture": "../still.png"}]}}}, "outside the unit's folder"), ({"weapon": [1, 2]}, "the grip and the tip"),
                                             ({"actions": {"idle": {"poses": [{"picture": "soft.png"}]}}}, "Make it so first: run.sh grid"), ({"pixels": False}, "'pixels' must be true"))):
            folder = self.dir / f"wrong{i}"
            write_unit(folder, **change)
            cv2.imwrite(str(folder / "soft.png"), cv2.GaussianBlur(pixel.figure()[0], (5, 5), 0))
            with self.subTest(words), self.assertRaisesRegex(InputError, words): run(folder, folder / "out", partial=True)

    def test_comparison_shows_all_ways(self):
        write_unit(self.dir / "b", blade=50)
        run(self.dir / "b", self.dir / "out_b", partial=True)
        ways = [("A", self.dir / "out"), ("B", self.dir / "out_b"), ("C", self.dir / "out")]
        moving, sheet = compare(ways, "skill", self.dir / "seen")
        with Image.open(moving) as img:
            # Phone wide, a row for each way, a quiet and a busy half.
            self.assertEqual((img.size, img.n_frames), ((1080, 3 * 460), 7))
            times, shots = [], []
            for i in range(img.n_frames):
                img.seek(i); img.load()
                times.append(img.info["duration"]); shots.append(np.asarray(img.convert("RGB")).astype(int))
        self.assertEqual((sum(times), times), (833, [83, 84, 166, 167, 83, 125, 125]))  # The real holds, at 24 frames in a second.
        first = shots[2]
        rows = [first[y:y + 460] for y in (0, 460, 920)]
        self.assertGreater(np.abs(rows[0][60:] - rows[1][60:]).max(), 100)  # B has the longer blade.
        self.assertLess(np.abs(rows[0][60:] - rows[2][60:]).mean(), 1)
        plain, full = BACKS[0][1](), BACKS[1][1]()
        self.assertGreater(full.std(), 3 * plain.std())
        changed = np.abs(rows[0][60:, :540] - plain[60:, :, ::-1]).max(axis=2) > 60
        self.assertGreater(np.flatnonzero(changed.any(axis=1)).size, FIGURE * .9)
        with Image.open(sheet) as img: self.assertEqual(img.size, (7 * 276 + 6, 50 + 3 * 506))
        for bad, words in ((ways[:1], "at least two"), ([ways[0], ("A", ways[1][1])], "same name"), ([ways[0], ("X", self.dir)], "holds no pack")):
            with self.assertRaisesRegex(InputError, words): compare(bad, "skill", self.dir / "seen")
        with self.assertRaisesRegex(InputError, "has no action arts"): compare(ways, "arts", self.dir / "seen")


class Commands(unittest.TestCase):
    """grid and compare as a person types them. run is in test_post.py and above."""

    def type(self, *words, code=0):
        done = subprocess.run([sys.executable, "-m", "artpost", *map(str, words)], capture_output=True, text=True, cwd=Path(__file__).resolve().parent.parent)
        self.assertEqual(done.returncode, code, done.stdout + done.stderr)
        return done.stdout + done.stderr

    def test_grid_and_compare_as_typed(self):
        with tempfile.TemporaryDirectory() as tmp:
            tmp = Path(tmp)
            cv2.imwrite(str(tmp / "big.png"), pixel.model(pixel.figure()[0], cell=8.0, start=(0, 0)))
            still = tmp / "still/still.png"
            self.assertIn("Is the shading missing", self.type("grid", tmp / "big.png", "--out", still))  # The drawn figure has ten colors: outside the family.
            self.assertIn("does not mean it is good", self.type("grid", tmp / "big.png", "--still", still, "--out", tmp / "same/same.png"))
            self.assertIn("Take a new folder", self.type("grid", tmp / "big.png", "--out", still, code=2))
            cv2.imwrite(str(tmp / "strip.png"), np.hstack([pixel.figure(arm=a)[0] for a in (0, 90, 130)]))
            weapon = ",".join(str(v) for p in pixel.figure()[1] for v in p)
            self.type("grid", tmp / "strip.png", "--still", still, "--weapon", weapon, "--part", 2, "--out", tmp / "b/b.png")
            self.assertEqual(pixel.right(cv2.imread(str(tmp / "b/b.png"), cv2.IMREAD_UNCHANGED), pixel.figure(arm=90)[0]), 1)
            self.assertIn("no strip of squares with a part 4", self.type("grid", tmp / "strip.png", "--part", 4, "--out", tmp / "c/c.png", code=2))
            cv2.imwrite(str(tmp / "leap.png"), np.roll(pixel.figure()[0], -20, axis=0))
            self.assertNotIn("moved onto it", self.type("grid", tmp / "leap.png", "--still", still, "--lift", 20, "--out", tmp / "d/d.png"))
            self.assertIn("20 px above the ground line and were moved onto it", self.type("grid", tmp / "leap.png", "--still", still, "--out", tmp / "e/e.png"))
            cv2.imwrite(str(tmp / "soft.png"), pixel.painting())
            self.assertIn("no clear pixel grid", self.type("grid", tmp / "soft.png", "--out", tmp / "f/f.png", code=2))
            self.assertFalse((tmp / "f").exists())
            self.assertIn("holds no pack", self.type("compare", "--way", f"A={tmp / 'b'}", "--way", f"B={tmp / 'd'}", "--action", "skill", "--out", tmp / "seen", code=2))


class WholeWay(unittest.TestCase):
    def test_a_bought_still_is_read_back_and_carries_the_next_pose(self):
        """Both tools together, with the bill coming in between: nothing is paid twice."""
        sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "jobs"))
        self.addCleanup(sys.path.pop, 0)
        from artjobs import record as papers_of_jobs
        from artjobs.job import Studio
        from artjobs.pretend import PretendFal
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp).resolve()
            fal = PretendFal(billed_later=True)
            studio = Studio(root, pretend=True, fal=fal)
            studio.home = root / "art-src/units"  # Where a paid run writes.
            big, about = studio.run({"kind": "still", "unit": "u01", "name": "big", "trial": "still", "prompt": "The only change: the arm points at 40 degrees.", "references": [], "model": "blackforestlabs/flux-3.1/text-to-image",
                                     "resolution": "2K", "shape": "auto", "level": 0})
            source, small = big / about["file"]["name"], root / "art-src/units/u01/still/px/px.png"
            read = grid.read(cv2.imread(str(source), cv2.IMREAD_UNCHANGED))
            papers.save(read.picture, source, small, read.about)
            papers_of_jobs.review(small.parent / "asset.json", "approved", "founder", "one clean grid")
            fal.billed_later, fal.bill = False, 0.05  # Now the bill is there.
            _, pose = studio.run({"kind": "pose", "unit": "u01", "action": "skill", "pose": "back", "trial": "a", "still": small.relative_to(root).as_posix(), "change": "the sword arm points at 130 degrees",
                                  "model": "blackforestlabs/flux-3.1/edit-image", "resolution": "2K", "level": 0})
            self.assertEqual((pose["outcome"], len(fal.sent), studio.settle(), round(studio.spent("u01"), 6), round(studio.spent("u01", trial=True), 6)), ("done", 2, 0, 0.1, 0.1))

    def test_demo_runs_without_key_or_money(self):
        art = Path(__file__).resolve().parents[2]
        subprocess.run([str(art / "jobs/run.sh"), "--help"], check=True, capture_output=True)  # Makes its Python environment, if this is the first run.
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp) / "demo"
            # No key, and no way out: whatever tried to reach a seller would fail.
            env = {k: v for k, v in os.environ.items() if not k.endswith("_KEY")} | dict.fromkeys(("HTTPS_PROXY", "https_proxy", "HTTP_PROXY", "http_proxy", "ALL_PROXY"), "http://127.0.0.1:9") | {"NO_PROXY": "", "no_proxy": ""}
            done = subprocess.run([sys.executable, str(art / "demo.py"), str(root)], capture_output=True, text=True, env=env)
            self.assertEqual(done.returncode, 0, done.stdout + done.stderr)
            with Image.open(root / "compare/compare_skill.webp") as img: self.assertEqual((img.size[1], img.n_frames), (3 * 460, 3))
            for way in "abc":
                poses = json.loads((root / "packs" / way / "report.json").read_text())["actions"]["skill"]
                self.assertEqual((poses["holds"], [n for n in poses["notes"] if "weapon" in n or "px high" in n]), ([8, 4, 8], []))
            for paper in root.rglob("asset.json"): self.assertTrue(json.loads(paper.read_text())["pretend"], paper)
            self.assertFalse(list((root / "art-src").rglob("ledger.jsonl")))  # Only the pretend ledger was written.
            self.assertTrue(list((root / "artifacts").rglob("ledger.jsonl")))
            self.assertIn("nothing was paid", done.stdout)


if __name__ == "__main__": unittest.main()
