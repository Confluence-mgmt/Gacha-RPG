"""R116: both tries for a drawing are used, each has its fault in another part, and code joins the good parts. What may then go along, and what stays refused.
Every test goes through the paid door with the pretend seller behind it."""
import io
import json
from unittest import mock

import numpy as np
from PIL import Image

from artjobs import Refused, joined, record, sheets, stills

from .test_sheets import Sheets, drawing

GROUND = (0, 172, 56)


def figure(head, body):
    """256 x 256 cells of 8: a head and a body of colored cells on flat ground. Another number is another drawing, and a third of the body is the same in all of them."""
    cells = np.full((256, 256, 3), GROUND, np.uint8)
    paint = lambda seed, high, wide: np.repeat(np.repeat(np.random.RandomState(seed).randint(0, 8, (high // 4, wide // 4, 3)) * 32, 4, 0), 4, 1).astype(np.uint8)
    cells[100:140, 108:148] = paint(head, 40, 40)
    cells[140:232, 88:168] = paint(body, 92, 80)
    cells[200:232, 88:168] = paint(99, 32, 80)
    return cells


def picture(cells): return Image.fromarray(np.kron(cells, np.ones((8, 8, 1), np.uint8)))


def saved_anew(img, quality=70):
    out = io.BytesIO()
    img.save(out, "JPEG", quality=quality)
    return Image.open(out).convert("RGB")


def on_ground(img, at=(0, 0)):
    out = Image.new("RGB", (2048, 2048), GROUND)
    out.paste(img, at)
    return out


class Tries(Sheets):
    """What the seller gives, one after the other: each time another head and another body."""
    def setUp(self):
        super().setUp()
        self.first, self.second = figure(1, 2), figure(3, 4)
        self.given = given = [self.first, self.second, *(figure(n, n + 1) for n in range(5, 21, 2))]

        def download(url, timeout=300):
            out = io.BytesIO()
            picture(given.pop(0)).save(out, "PNG")
            return out.getvalue()
        self.fal.download = download
        self.put("art-src/worlds/join.py", "print('head of the first, body of the second')\n")
        self.good = self.second.copy()
        self.good[98:138, 108:148] = self.first[100:140, 108:148]  # The head stands two cells higher than in its own picture.

    def bought(self, name, *shows, unit="en_knight"):
        out, about = self.run_job(self.sheet(unit, name, [drawing(one) for one in shows]))
        return (out / about["file"]["name"]).relative_to(self.root).as_posix()

    def review(self, path, verdict, why="as I see it"): record.review(self.root / path.rsplit("/", 1)[0] / "asset.json", verdict, "reviewer", why)

    def join(self, img, name="joined", references=None, script="art-src/worlds/join.py", approved=True, unit="en_knight"):
        file = self.home / f"{name}.png"
        img.save(file)
        path = stills.add(self.root, unit, name, file, "own script", "none, joined by code", "the head of the first, all else of the second", "ours", "2026-12-29", 0, self.tries if references is None else references, script=script)
        path = path.relative_to(self.root).as_posix()
        if approved: self.review(path, "approved", self.gone(*(self.tries if references is None else references)))
        return path

    def gone(self, *tries):
        """What an approval says: for each try the fault that is not in the joined picture."""
        faults = ("the hands are closed round the grip", "the head has its own form again", "nothing of it is left here")
        return "; ".join(f"{path.split('/still/')[1].rsplit('/', 1)[0]}: {fault}" for path, fault in zip(tries, faults))

    def moves(self, *along): return self.sheet("en_knight", "moves_a", references=list(along))


class Joined(Tries):
    """The first try has the good head, the second the good body, and both are used up and refused."""
    def setUp(self):
        super().setUp()
        self.tries = [self.bought("stand", "stand"), self.bought("stand_2", "stand")]
        for path, why in zip(self.tries, ("the hands are open", "the head is a ball")): self.review(path, "rejected", why)

    def test_it_goes_along(self):
        good = self.join(picture(self.good))
        self.run_job(self.moves(good))

    def test_what_is_made_from_it_goes_along(self):
        plan = self.still("en_knight", "plan", references=[self.join(picture(self.good))])
        self.run_job(self.moves(plan))

    def test_the_origins_stay_refused(self):
        good = self.join(picture(self.good))
        for path in self.tries:
            with self.subTest(path):
                self.no_sheet("was refused", self.moves(path))
                self.no_sheet("was refused", self.moves(good, path))
                name = "plan_" + path.split("/")[4]
                self.no_sheet("was refused", self.moves(self.still("en_knight", name, references=[good, path])))  # Beside the joined one it is no origin.

    def test_without_an_approval_of_its_own(self):
        self.no_sheet("no approval of its own", self.moves(self.join(picture(self.good), approved=False)))
        path = self.join(picture(self.good), "other")
        paper = self.root / path.replace("other.png", "asset.json")
        about = json.loads(paper.read_text())
        paper.write_text(json.dumps({**about, "review": {**about["review"], "sha256": "0" * 64}}))
        self.no_sheet("no approval of its own", self.moves(path))
        self.review(path, "rejected")
        self.no_sheet("was refused", self.moves(path))

    def test_without_its_script(self):
        self.no_sheet("was refused|once more", self.moves(self.join(picture(self.good), script=None)))
        path = self.join(picture(self.good), "other")
        self.put("art-src/worlds/join.py", "print('something else')\n")
        self.no_sheet("is not the one that is recorded", self.moves(path))
        (self.root / "art-src/worlds/join.py").unlink()
        self.no_sheet("is not the one that is recorded", self.moves(path))

    def test_a_script_is_recorded_only_from_our_folder(self):
        for script in ("art-src/worlds/none.py", "tools/art/jobs/run.sh", "../join.py", "art-src/units/en_knight/still/guide/guide.png"):
            with self.subTest(script), self.assertRaises(stills.Refused): self.join(picture(self.good), "bad", script=script)

    def test_its_origins_are_the_two_tries_of_one_drawing(self):
        guide = "art-src/units/en_knight/still/guide/guide.png"
        self.no_sheet("not the two tries", self.moves(self.join(picture(self.good), "three", [*self.tries, guide])))
        # A refused try that is not named speaks by its look, before anybody counts origins.
        for name, origins in (("one", self.tries[:1]), ("drawn", [self.tries[1], guide]), ("twice", [self.tries[1]] * 2), ("mixed", [self.tries[1], self.bought("leap", "leap")])):
            with self.subTest(name): self.no_sheet("not the two tries|once more", self.moves(self.join(picture(self.good), name, origins)))

    def test_the_approval_names_the_fault_of_each_try(self):
        good = self.join(picture(self.good), approved=False)
        one, two = self.gone(*self.tries).split("; ")
        name = two.split(":")[0]
        for why in ("as I see it", one, two, f"{one}; {name}", f"{one}; {name}: ok", f"{one}; {name}:{one.split(':')[1]}", f"{one}; my_{two}", two.replace(":", f": {one.split(':')[0]}:")):
            with self.subTest(why):
                with self.assertRaisesRegex(Refused, "which fault"): self.review(good, "approved", why)
                paper = self.root / good.replace("joined.png", "asset.json")  # Written past the command, or approved before its tries were refused.
                about = json.loads(paper.read_text())
                paper.write_text(json.dumps({**about, "review": {"verdict": "approved", "by": "reviewer", "why": why, "sha256": about["file"]["sha256"]}}))
                self.no_sheet("which fault", self.moves(good))
        self.review(good, "rejected", "a refusal needs no such list")

    def test_a_patch_is_told_by_the_approval_only(self):
        """What the measure cannot tell: a try with a patch of the other one has something of both. So it says nothing without the approval."""
        patched = self.second.copy()
        patched[108:124, 120:136] = self.first[108:124, 120:136]
        for name, img in (("patched", picture(patched)), ("patched_anew", saved_anew(picture(patched)))):
            with self.subTest(name):
                path = self.join(img, name, approved=False)
                gives, strange = joined.measure(self.root / path, [self.root / one for one in self.tries])
                self.assertTrue(min(gives) >= .02 and strange <= .01, (gives, strange))
                self.no_sheet("no approval of its own", self.moves(path))

    def test_not_while_a_try_is_left(self):
        good = self.join(picture(self.good))
        with mock.patch.dict(sheets.RULES, {"tries": 3}): self.no_sheet("not the two tries", self.moves(good))
        self.run_job(self.moves(good))

    def test_a_copy_is_no_joined_picture(self):
        """Each of them has a script, both origins and an approval, and is only one of the two."""
        for number, cells in enumerate((self.first, self.second)):
            img = picture(cells)
            small = lambda size: img.resize((size, size))
            zoomed = small(2200).crop((76, 152, 2124, 2200))
            copies = {"same": img.point(lambda v: min(255, v + 1)), "anew": saved_anew(img), "bright": img.point(lambda v: min(255, int(v * 1.08))), "there_and_back": small(1024).resize((2048, 2048)), "moved": on_ground(img, (16, -16)), "moved_far": on_ground(img, (160, 0)),
                      "mirrored": img.transpose(Image.Transpose.FLIP_LEFT_RIGHT), "scaled": on_ground(small(1950), (49, 98)), "scaled_little": on_ground(small(2038), (5, 10)), "zoomed": zoomed,
                      "cropped": on_ground(img.crop((0, 0, 2048, 1500))), "cropped_side": on_ground(img.crop((800, 0, 2048, 2048)), (800, 0))}
            for name, copy in copies.items():
                with self.subTest(name, number=number): self.no_sheet("is no joined picture", self.moves(self.join(copy, f"{name}_{number}")))

    def test_other_sizes_and_other_pictures(self):
        self.no_sheet("is no joined picture", self.moves(self.join(picture(self.good).resize((1024, 1024)), "small")))
        self.no_sheet("is no joined picture", self.moves(self.join(picture(figure(11, 12)), "stranger")))
        painted = self.good.copy()
        painted[150:180, 100:130] = (250, 250, 0)  # A part that neither of the two has.
        self.no_sheet("is no joined picture", self.moves(self.join(picture(painted), "painted")))


class Pairs(Tries):
    """Each test buys its own two tries: nothing else was refused, so nothing else can be what stops it."""
    def pair(self, first, second, refused=(True, True)):
        self.tries = [self.bought("one", *first), self.bought("two", *second)]
        for path, no in zip(self.tries, refused):
            if no: self.review(path, "rejected")
        return self.join(picture(self.good))

    def test_the_first_try_was_never_judged(self): self.no_sheet("was not refused", self.moves(self.pair(["leap"], ["leap"], (False, True))))

    def test_the_second_try_was_never_judged(self): self.no_sheet("was not refused", self.moves(self.pair(["leap"], ["leap"], (True, False))))

    def test_the_first_try_was_approved(self):
        good = self.pair(["leap"], ["leap"], (False, True))
        self.review(self.tries[0], "approved")
        self.no_sheet("was not refused", self.moves(good))
        self.review(self.tries[0], "rejected")
        self.run_job(self.moves(good))

    def test_one_drawing_of_each_sheet_has_a_try_left(self): self.no_sheet("not the two tries", self.moves(self.pair(["stand", "leap"], ["stand", "walk"])))

    def test_one_drawing_of_the_second_sheet_has_a_try_left(self): self.no_sheet("not the two tries", self.moves(self.pair(["stand"], ["stand", "walk"])))

    def test_all_drawings_of_two_equal_sheets_are_used_up(self):
        good = self.pair(["leap", "walk"], ["walk", "leap"])
        with mock.patch.dict(sheets.RULES, {"tries": 3}):
            self.bought("three", "leap")
            self.no_sheet("not the two tries", self.moves(good))  # leap is used up, walk is not.
        self.run_job(self.moves(good))


# The tests of the door itself run in their own file.
for _name in [n for n in dir(Sheets) if n.startswith("test_")]: setattr(Tries, _name, None)
del Sheets, Tries
