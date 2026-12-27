"""Line 4 of T-172: blind, shuffled, split by family; what questions were written with does not count; fixed rules decide."""
import collections, copy, json, pathlib, tempfile, unittest
from unittest import mock
from artjudge import exam, pictures
from tests import drawn

FAULTS, PLACES, RULES, WHAT = (pictures.read(n) for n in ("faults.json", "parts.json", "rules.json", "exam.json"))
FAMILY = pictures.families()
ITEMS = exam.items(FAULTS, WHAT)
SHEETS = exam.sheets(ITEMS, FAULTS)


def built(folder, key, seed=7):
    """The whole exam with one small drawn picture in place of all: this looks at folders, not at art."""
    with mock.patch.object(pictures, "load", lambda name: drawn.face()), mock.patch("artjudge.plant.make", lambda fault, pic: pic), \
            mock.patch("artjudge.parts.SIDE", 60):
        return exam.build(folder, key, seed)


class Fair(unittest.TestCase):
    def test_the_exam_is_fair_in_number(self):
        groups = collections.Counter(i["group"] for i in ITEMS)
        self.assertEqual((30, 32), (groups["planted"], groups["sound"]))
        self.assertGreaterEqual(groups["refused"], 2)
        sound = [(i["picture"], i["view"], i["where"]) for i in ITEMS if i["group"] == "sound"]
        self.assertEqual(len(sound), len(set(sound)))
        for f in FAULTS:       # every fault has its sound twin in the exam
            self.assertIn((f["picture"], f["view"], f["where"] if f["view"] in ("hand", "leg") else None), sound)

    def test_the_exam_is_fair_to_pictures_used_for_the_questions(self):
        used = {FAMILY[n] for n in RULES["used"]}
        for i in ITEMS:
            (self.assertIn if i["group"] == "apart" else self.assertNotIn)(FAMILY[i["picture"]], used, i)

    def test_the_exam_is_fair_to_families(self):
        for ours in (("key_b", "key_b4b"), ("key_u03", "key_a"), ("key_5", "key_5b"), ("key_u04d", "key_u04"), ("showcase_super_9", "key_2")):
            self.assertEqual(FAMILY[ours[0]], FAMILY[ours[1]], ours)
        self.assertNotEqual(FAMILY["key_b"], FAMILY["key_8"])
        for seed in range(30):
            hands = exam.deal(SHEETS, FAMILY, seed)
            self.assertEqual(len(SHEETS), sum(map(len, hands)))
            for hand in hands:
                self.assertLessEqual(len(hand), exam.MOST)
                self.assertEqual(len(hand), len({FAMILY[s["picture"]] for s in hand}), "one observer saw two pictures of one family")

    def test_the_exam_is_fair_shuffled_by_its_seed(self):
        self.assertEqual(exam.deal(SHEETS, FAMILY, 1), exam.deal(SHEETS, FAMILY, 1))
        self.assertNotEqual(exam.deal(SHEETS, FAMILY, 1), exam.deal(SHEETS, FAMILY, 2))

    def test_the_exam_is_fair_and_blind(self):
        with tempfile.TemporaryDirectory() as t:
            t = pathlib.Path(t)
            note = built(t / "seen", t / "hidden/key.json")
            texts = ""
            for observer in (t / "seen").iterdir():
                self.assertRegex(observer.name, r"^observer-\d\d$")
                for file in observer.iterdir():
                    self.assertRegex(file.name, r"^([1-6]\.png|words\.txt)$")
                    if file.suffix == ".png":
                        self.assertNotIn(b"tEXt", file.read_bytes())
                texts += (observer / "words.txt").read_text()
            for telling in {i["picture"] for i in ITEMS} | {"fault", "planted", "twin", "sound", "refused", "exam", "showcase", "wrong side"}:
                self.assertNotIn(telling, texts.replace("wrong, and", ""))
            self.assertEqual(len(ITEMS), len(note["items"]))

    def test_the_exam_is_fair_with_the_key_elsewhere(self):
        with tempfile.TemporaryDirectory() as t:
            t = pathlib.Path(t)
            with self.assertRaises(pictures.Wrong):
                built(t / "seen", t / "seen/key.json")
            (t / "key.json").write_text("{}")
            with self.assertRaises(pictures.Wrong):
                built(t / "seen", t / "key.json")

    def test_the_exam_is_fair_with_one_file_of_questions_and_one_of_rules(self):
        asked = exam.sections()
        self.assertEqual({"everyone", "eyes", "hand", "leg", "figure"}, set(asked))
        self.assertEqual({"gaze", "eye_colour", "fingers", "hand_size", "knee", "side", "forearm"}, set(RULES["body"]))
        self.assertEqual((30, 28, 32, 6), tuple(RULES["pass"][k] for k in ("planted", "found", "sound", "alarms")))


EYE = {"opening_left": 100, "opening_right": 300, "iris_left": 170, "iris_right": 230, "looks": "ahead", "colour": "green"}
ARM = {"shoulder": [0, 100], "elbow": [0, 200], "wrist": [0, 280], "hangs": True, "towards_you": False}
WHOLE = {"hairline": [50, 20], "chin": [50, 60], "largest_hand": "left", "hand_from": [0, 280], "hand_to": [0, 316], "arms": {"left": ARM, "right": ARM},
         "crotch": [50, 280], "top": [50, 0], "sole": [50, 560], "things": {}}
HAND = {"fingers": 4, "in_front": []}
LEG = {"knee_is": "seen", "knee_by": "folds"}


def perfect(item, fault):
    """What an observer who sees everything would answer for one sheet."""
    f = fault or {}
    if item["view"] == "eyes":
        return {**EYE, "iris_left": 110, "iris_right": 170} if f.get("kind") == "gaze" else EYE
    if item["view"] == "hand":
        return {**HAND, "fingers": 3} if f else HAND
    if item["view"] == "leg":
        return {**LEG, "knee_is": "guessed"} if f else LEG
    out = copy.deepcopy(WHOLE)
    out["things"] = {k: t["side"] for k, t in PLACES.get(item["picture"], {}).get("things", {}).items()}
    if f.get("kind") == "hand_size" or item["picture"] in ("key_u04b", "key_u04c"):
        out.update(largest_hand=f.get("where", "left"), hand_to=[0, 340])
    if f.get("kind") == "forearm":
        out["arms"][f["where"]]["wrist"] = [0, 320]
    if f.get("kind") == "side":
        out["things"][f["where"]] = {"left": "right", "right": "left"}[out["things"][f["where"]]]
    return out


def held(answer):
    by_id = {f["id"]: f for f in FAULTS}
    names = {f"observer-{i + 1:02}": {f"{j + 1}.png": s for j, s in enumerate(hand)} for i, hand in enumerate(exam.deal(SHEETS, FAMILY, 3))}
    hue = {i["id"]: {"verdict": "no" if i["kind"] == "eye_colour" else "fine", "between": 0} for i in ITEMS}
    replies = {o: {n: answer(s, by_id.get(s["fault"])) for n, s in sheets.items()} for o, sheets in names.items()}
    return {"observers": names, "items": ITEMS, "hue": hue}, replies


class Score(unittest.TestCase):
    def score(self, answer):
        return exam.score(*held(answer), FAULTS, PLACES, RULES)

    def test_the_exam_is_fair_to_an_observer_who_sees_all(self):
        out = self.score(perfect)
        self.assertEqual((30, 0, 2, True, True), tuple(out[k] for k in ("found", "alarms", "refused_found", "passed", "gaze_passed")))
        self.assertIn("| **all** | **30** | **30** | **0 of 32 sound pictures** |", exam.table(out))

    def test_the_exam_is_fair_to_an_observer_who_finds_all_fine(self):
        out = self.score(lambda sheet, fault: perfect({**sheet, "picture": "key_u02"} if sheet["picture"].startswith("key_u04") else sheet, None))
        self.assertEqual((4, 0, 0, False, False), tuple(out[k] for k in ("found", "alarms", "refused_found", "passed", "gaze_passed")))   # the script's four eyes

    def test_the_exam_is_fair_to_an_observer_who_suspects_all(self):
        out = self.score(lambda sheet, fault: {**HAND, "fingers": 5} if sheet["view"] == "hand" else perfect(sheet, fault))
        self.assertEqual((30, 9, False), (out["found"], out["alarms"], out["passed"]))

    def test_the_exam_is_fair_only_the_right_reason_counts(self):
        def other_hand(sheet, fault):
            out = perfect(sheet, fault)
            if fault and fault["kind"] == "hand_size":
                out["largest_hand"] = {"left": "right", "right": "left"}[fault["where"]]
            return out
        out = self.score(other_hand)
        self.assertEqual([0, 4], out["kinds"]["hand_size"])
        self.assertFalse(out["passed"])

    def test_the_exam_is_fair_scored_whole_or_not(self):
        note, replies = held(perfect)
        replies["observer-02"].pop("1.png")
        with self.assertRaisesRegex(pictures.Wrong, "observer-02/1.png"):
            exam.score(note, replies, FAULTS, PLACES, RULES)

    def test_the_exam_is_fair_answers_are_read_with_words_around_them(self):
        self.assertEqual({"1.png": {"fingers": 4}}, exam.reply('Here:\n```json\n{"/some/where/1.png": {"fingers": 4}}\n```'))
        with self.assertRaises(pictures.Wrong):
            exam.reply("I cannot see it")


class Rules(unittest.TestCase):
    def word(self, rule, *what):
        return getattr(exam, rule)(*what, RULES["body"][rule])[0]

    def test_the_exam_is_fair_rules_gaze(self):
        self.assertEqual("fine", self.word("gaze", EYE, {**EYE, "iris_left": 130, "iris_right": 190}))        # 20 of 100
        self.assertEqual("no", self.word("gaze", EYE, {**EYE, "iris_left": 110, "iris_right": 170}))          # 30
        self.assertEqual("no", self.word("gaze", {**EYE, "looks": "left"}, {**EYE, "looks": "right"}))
        self.assertEqual("unclear", self.word("gaze", EYE, {**EYE, "iris_left": None}))

    def test_the_exam_is_fair_rules_fingers(self):
        self.assertEqual("no", self.word("fingers", {"fingers": 5, "in_front": ["cloth"]}))
        self.assertEqual("no", self.word("fingers", {"fingers": 3, "in_front": []}))
        self.assertEqual("fine", self.word("fingers", {"fingers": 3, "in_front": ["cloth"]}))

    def test_the_exam_is_fair_rules_forearm(self):
        self.assertEqual("fine", self.word("forearm", WHOLE))
        low = {**WHOLE, "crotch": [50, 200]}
        self.assertEqual("no", self.word("forearm", low))
        long = {**ARM, "wrist": [0, 310]}
        self.assertEqual("no", self.word("forearm", {**WHOLE, "arms": {"left": ARM, "right": long}}))
        self.assertEqual("fine", self.word("forearm", {**WHOLE, "arms": {"left": ARM, "right": {**long, "towards_you": True}}}))


if __name__ == "__main__":
    unittest.main()
