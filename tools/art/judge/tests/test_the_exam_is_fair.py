"""Line 4 of T-172: blind, shuffled, split by family; what questions were written with does not count; fixed rules decide."""
import collections, copy, hashlib, json, os, pathlib, random, subprocess, sys, tempfile, unittest
from unittest import mock
from artjudge import exam, parts, pictures
from tests import drawn

FAULTS, PLACES, RULES, WHAT = (pictures.read(n) for n in ("faults.json", "parts.json", "rules.json", "exam.json"))
FAMILY = pictures.families()
ITEMS = exam.items(FAULTS, WHAT)
SHEETS = exam.sheets(ITEMS, FAULTS)


def built(folder, key, seed=7):
    """The whole exam with one small drawn picture in place of all: this looks at folders, not at art."""
    with mock.patch.object(pictures, "load", lambda name: drawn.face()), mock.patch("artjudge.plant.make", lambda fault, pic: pic), \
            mock.patch("artjudge.parts.SIDE", 60):
        return exam.build(folder, key, seed, used=[])


class Fair(unittest.TestCase):
    def test_the_exam_is_fair_in_number(self):
        groups = collections.Counter(i["group"] for i in ITEMS)
        self.assertEqual((30, 32), (groups["planted"], groups["sound"]))
        self.assertGreaterEqual(groups["refused"], 2)
        sound = [(i["picture"], i["view"], i["where"]) for i in ITEMS if i["group"] == "sound"]
        self.assertEqual(len(sound), len(set(sound)))
        for f in FAULTS:       # every fault has its sound twin in the exam
            self.assertIn((f["picture"], f["view"], f["where"] if f["view"] in ("hand", "leg", "arm") else None), sound)

    def test_the_exam_is_fair_to_pictures_used_for_the_questions(self):
        used = {FAMILY[n] for n in RULES["used"]}
        for i in ITEMS:
            if i["group"] != "apart":
                self.assertNotIn(FAMILY[i["picture"]], used, i)
            if i["view"] == "eyes":
                self.assertNotIn(i["picture"], RULES["measured"], "the limit of the gaze was taken from this face")

    def test_the_exam_is_fair_with_new_faults(self):
        """What was planted or shown in an exam that was held does not come back as the same fault."""
        for held in sorted((pictures.HERE / "exams").iterdir()):
            theirs = json.loads((held / "faults.json").read_text(encoding="utf-8"))
            if theirs == FAULTS:       # this very set was held; the test below sees that it is not held again
                continue
            old = {(f["picture"], f["kind"], f["where"]) for f in theirs}
            again = {(f["picture"], f["kind"], f["where"]) for f in FAULTS} & old
            self.assertEqual(set(), again)

    def test_the_exam_is_fair_used_up_faults_are_not_asked_again(self):
        with tempfile.TemporaryDirectory() as t:
            t = pathlib.Path(t)
            with self.assertRaisesRegex(pictures.Wrong, "used up"):
                exam.build(t / "seen", t / "key.json", 1, used=[pathlib.Path("exams/9")])
            mine = json.loads((pictures.HERE / "exams/2/faults.json").read_text(encoding="utf-8"))
            if mine == FAULTS:
                with self.assertRaisesRegex(pictures.Wrong, "used up in 2"):
                    exam.build(t / "seen", t / "key.json", 1)

    def test_the_exam_is_fair_an_arm_has_two_observers(self):
        for i in ITEMS:
            if i["view"] == "arm":
                self.assertEqual(2, sum(i["id"] in s["items"] for s in SHEETS))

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

    def test_the_exam_is_fair_every_shuffle_is_on(self):
        """The sheets of each group, the order of the observers, and the order inside each hand: 4 + 1 + one for each hand."""
        done = []

        class Dice(random.Random):
            def shuffle(self, x):
                done.append(len(x))
                super().shuffle(x)
        with mock.patch.object(exam.random, "Random", Dice):
            hands = exam.deal(SHEETS, FAMILY, 5)
        by_view = [sum(s["view"] in v for s in SHEETS) for v in (("eyes",), ("hand", "leg"), ("arm",), ("figure",))]
        self.assertEqual([*by_view, len(hands), *map(len, hands)], done)

        many = collections.Counter((s["view"] in ("hand", "leg") or s["view"], FAMILY[s["picture"]]) for s in SHEETS)
        size = lambda s: -many[s["view"] in ("hand", "leg") or s["view"], FAMILY[s["picture"]]]
        order = {"eyes": 0, "hand": 1, "leg": 1, "arm": 2, "figure": 3}
        seats, inside = 0, 0
        for seed in range(20):
            hands = exam.deal(SHEETS, FAMILY, seed)
            kinds = [order[h[0]["view"]] for h in hands]
            seats += kinds != sorted(kinds)
            inside += any([size(s) for s in h] != sorted(map(size, h)) for h in hands)
        self.assertEqual((20, 20), (seats, inside), "eyes first, or the largest family first, tells what a sheet is")

    def test_the_exam_is_fair_the_rules_reach_the_script(self):
        seen = []

        def eyes(pic, left, right, card=None, limits=None):
            seen.append(limits)
            return {"left": 1, "right": 1, "between": 0, "verdict": "fine"}
        with tempfile.TemporaryDirectory() as t, mock.patch("artjudge.script.eyes", eyes):
            built(pathlib.Path(t) / "seen", pathlib.Path(t) / "key.json")
        rule = RULES["body"]["eye_colour"]
        self.assertEqual({"between_eyes": rule["no_over"], "card_look": rule["card_look"], "card_no": rule["card_no"], "look_under": rule["look_under"]}, seen[0])
        self.assertEqual(sum(i["view"] == "eyes" for i in ITEMS), len(seen))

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
        self.assertEqual({"everyone", "eyes", "hand", "leg", "arm", "figure"}, set(asked))
        self.assertEqual({"gaze", "eye_colour", "fingers", "hand_size", "knee", "side", "arm"}, set(RULES["body"]))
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
    if item["view"] == "arm":
        joints = PLACES[item["picture"]]["arm"][item["where"]]
        (left, top, _, _), more = parts.arm_frame(joints)
        a, b, c = ([(x - left) * more, (y - top) * more] for x, y in joints)
        if f:
            c = [c[i] + .4 * (c[i] - b[i]) for i in (0, 1)]
        return {"shoulder": a, "elbow": b, "wrist": c}
    out = copy.deepcopy(WHOLE)
    out["things"] = {k: t["side"] for k, t in PLACES.get(item["picture"], {}).get("things", {}).items()}
    if f.get("kind") == "hand_size" or item["picture"] in ("key_u04b", "key_u04c"):
        out.update(largest_hand=f.get("where", "left"), hand_to=[0, 340])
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
        out = self.score(lambda sheet, fault: {"hand": {**HAND, "fingers": 5}, "leg": {**LEG, "knee_is": "guessed"}}.get(sheet["view"]) or perfect(sheet, fault))
        parted = sum(i["group"] == "sound" and i["view"] in ("hand", "leg") for i in ITEMS)
        self.assertEqual((30, parted, False), (out["found"], out["alarms"], out["passed"]))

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

    def test_the_exam_is_fair_answers_of_another_seat_are_refused(self):
        one = '{"/x/observer-03/1.png": {"fingers": 4}}'
        self.assertEqual({"1.png": {"fingers": 4}}, exam.reply(one, "observer-03"))
        for text in (one, '{"observer-03/1.png": {}}'):
            with self.assertRaisesRegex(pictures.Wrong, "observer-03"):
                exam.reply(text, "observer-04")

    def test_the_exam_is_fair_answers_of_another_seat_are_refused_at_the_command(self):
        """As a person types it: score --key --answers. The seat is the name of the file."""
        with tempfile.TemporaryDirectory() as folder:
            home = pathlib.Path(folder)
            key = json.loads((pictures.HERE / "exams/2/key.json").read_text(encoding="utf-8"))
            answers = json.loads((pictures.HERE / "exams/2/answers.json").read_text(encoding="utf-8"))
            (home / "answers").mkdir()
            (home / "key.json").write_text(json.dumps(key), encoding="utf-8")
            for seat, said in answers.items():
                (home / "answers" / f"{seat}.txt").write_text(json.dumps(said), encoding="utf-8")
            ask = lambda: subprocess.run([sys.executable, "-m", "artjudge", "score", "--key", str(home / "key.json"), "--answers", str(home / "answers")],
                                         cwd=pictures.HERE, env={**os.environ, "PYTHONPATH": str(pictures.HERE)}, capture_output=True, text=True)
            ran = ask()
            self.assertEqual((0, True), (ran.returncode, "**25**" in ran.stdout), ran.stderr)
            one, other = sorted(answers)[:2]
            (home / "answers" / f"{one}.txt").write_text(json.dumps({f"/x/{other}/{n}": a for n, a in answers[one].items()}), encoding="utf-8")
            ran = ask()
            self.assertEqual((2, "", True), (ran.returncode, ran.stdout, f"the answer of {one} is about a picture of {other}" in ran.stderr), ran.stderr)

    def test_the_exam_is_fair_a_name_that_comes_twice_is_refused(self):
        for text in ('{"1.png": {"fingers": 5}, "1.png": {"fingers": 4}}', '{"1.png": {"fingers": 5}, "/x/1.png": {"fingers": 4}}',
                     '{"1.png": {"fingers": 5, "fingers": 4}}'):
            with self.assertRaisesRegex(pictures.Wrong, "twice"):
                exam.reply(text, "observer-01")


def fingerprint(folder):
    parts_of = [f"{f.name} {hashlib.sha256(f.read_bytes()).hexdigest()}" for f in sorted(pathlib.Path(folder).iterdir())]
    return hashlib.sha256("\n".join(parts_of).encode()).hexdigest()


class Held(unittest.TestCase):
    def test_the_exam_is_fair_the_first_one_can_be_scored_again(self):
        """27 December 2026: 24 of 30, 2 false alarms. Nothing changed later may make that better."""
        out = exam.kept(pictures.HERE / "exams/1")
        self.assertEqual((24, 30, 2, 32, 2, False, False), tuple(out[k] for k in ("found", "planted", "alarms", "sound", "refused_found", "passed", "gaze_passed")))
        self.assertEqual({"gaze": [4, 6], "eye_colour": [4, 4], "finger": [7, 7], "hand_size": [4, 4], "knee": [2, 3], "side": [3, 3], "forearm": [0, 3]}, out["kinds"])

    def test_the_exam_is_fair_the_second_one_can_be_scored_again(self):
        """27 December 2026: 25 of 30, 4 false alarms, by the rules it was held with."""
        out = exam.kept(pictures.HERE / "exams/2")
        self.assertEqual((25, 30, 4, 32, 2, False, False), tuple(out[k] for k in ("found", "planted", "alarms", "sound", "refused_found", "passed", "gaze_passed")))
        self.assertEqual({"gaze": [3, 6], "eye_colour": [4, 4], "finger": [6, 6], "hand_size": [3, 4], "knee": [3, 3], "side": [3, 3], "forearm": [3, 4]}, out["kinds"])
        self.assertEqual(["g01", "g04", "g06", "g20", "g27"], [r["id"] for r in out["rows"] if r["group"] == "planted" and not r["found"]])
        self.assertEqual(["s08", "s09", "s10", "s24"], [r["id"] for r in out["rows"] if r["group"] == "sound" and r["no"]])
        self.assertNotIn("look_under", json.loads((pictures.HERE / "exams/2/rules.json").read_text(encoding="utf-8"))["body"]["eye_colour"])

    def test_the_exam_is_fair_both_are_as_they_were_held(self):
        """A fingerprint over every file. One answer that is changed later is noticed."""
        self.assertEqual({"1": "ca68e20a04bbc4c3f23f93717903a4a09d3229fe9297f42960aaaf1713a07ffe", "2": "ed0355560ae9efc01daccc4e11e9f4ef2721ec2bb43dc27a1e8ca178c3c372ff"},
                         {n: fingerprint(pictures.HERE / "exams" / n) for n in "12"})
        with tempfile.TemporaryDirectory() as t:
            for file in (pictures.HERE / "exams/2").iterdir():
                (pathlib.Path(t) / file.name).write_bytes(file.read_bytes())
            before, answers = fingerprint(t), pathlib.Path(t) / "answers.json"
            answers.write_text(answers.read_text().replace('"knee_is":"guessed"', '"knee_is":"seen"', 1))
            self.assertNotEqual(before, fingerprint(t))

    def test_the_exam_is_fair_the_sound_sheets_of_each_kind_are_told(self):
        asked = {n: exam.kept(pictures.HERE / "exams" / n)["sound_by_kind"] for n in "12"}
        self.assertEqual({"gaze": 10, "eye_colour": 10, "finger": 9, "hand_size": 9, "knee": 4, "side": 9, "forearm": 9}, asked["1"])
        self.assertEqual({"gaze": 10, "eye_colour": 10, "finger": 6, "hand_size": 6, "knee": 4, "side": 6, "forearm": 6}, asked["2"])

    def test_the_exam_is_fair_kept_exams_open_from_any_folder(self):
        def run(*what):
            with tempfile.TemporaryDirectory() as t:
                return subprocess.run([sys.executable, "-m", "artjudge", "score", *what], cwd=t, capture_output=True, text=True,
                                      env={**os.environ, "PYTHONPATH": str(pictures.HERE)})
        out = run("--kept", "exams/2")
        self.assertEqual(0, out.returncode, out.stderr)
        self.assertIn("**25** | **30**", out.stdout)
        for what in (("--kept", "exams/99"), ("--key", "no.json", "--answers", "nowhere")):
            out = run(*what)
            self.assertEqual(2, out.returncode)
            self.assertRegex(out.stderr, r"^judge: there is no .*\n$")

    def test_the_exam_is_fair_an_exam_is_kept_whole(self):
        note, replies = held(perfect)
        with tempfile.TemporaryDirectory() as t:
            exam.keep(pathlib.Path(t) / "9", {"seed": 3, **note}, replies)
            self.assertEqual(30, exam.kept(pathlib.Path(t) / "9")["found"])


class Rules(unittest.TestCase):
    def word(self, rule, *what):
        first = json.loads((pictures.HERE / "exams/1/rules.json").read_text(encoding="utf-8"))
        return getattr(exam, rule)(*what, (first if rule == "forearm" else RULES)["body"][rule])[0]

    def test_the_exam_is_fair_rules_gaze(self):
        self.assertEqual("fine", self.word("gaze", EYE, {**EYE, "iris_left": 140, "iris_right": 200}))        # 15 of 100
        self.assertEqual("no", self.word("gaze", EYE, {**EYE, "iris_left": 134, "iris_right": 194}))          # 18
        far = {"opening_left": 100, "opening_right": 220, "iris_left": 170, "iris_right": 218}                # 78, and a narrow eye
        self.assertEqual("fine", self.word("gaze", far, EYE))
        self.assertEqual("no", self.word("gaze", far, {**EYE, "iris_left": 130, "iris_right": 190}))
        self.assertEqual("unclear", self.word("gaze", EYE, {**EYE, "iris_left": None}))

    def test_the_exam_is_fair_rules_an_iris_outside_the_eye_is_no_reading(self):
        """412 of 100 in both eyes is a wrong scale, not two eyes that look at one point."""
        rule = pictures.read("rules.json")["body"]["gaze"]
        eye = lambda left, right: {"opening_left": 100, "opening_right": 200, "iris_left": left, "iris_right": right}
        for one in (eye(500, 524), eye(-90, -40), eye(195, 215)):
            self.assertEqual("unclear", exam.gaze(one, one, rule)[0], one)
            self.assertEqual("unclear", exam.gaze(eye(130, 170), one, rule)[0], one)
        for one in (eye(80, 120), eye(180, 220), eye(130, 170)):  # The rim itself still counts.
            self.assertEqual("fine", exam.gaze(one, one, rule)[0], one)

    def test_the_exam_is_fair_rules_fingers(self):
        self.assertEqual("no", self.word("fingers", {"fingers": 5, "in_front": ["cloth"]}))
        self.assertEqual("no", self.word("fingers", {"fingers": 3, "in_front": []}))
        # Was "fine". What covers a finger is free text that no rule can check, so the person looks.
        self.assertEqual("unclear", self.word("fingers", {"fingers": 3, "in_front": ["cloth"]}))
        self.assertEqual("fine", self.word("fingers", {"fingers": 4, "in_front": ["cloth"]}))

    def test_the_exam_is_fair_rules_only_known_words_and_numbers_count(self):
        """What an observer did not see, or wrote in words of their own, is never "fine"."""
        odd = (None, "", " ", "none", "not seen", "4", float("nan"), float("inf"), True, [], {})
        things = {"bell": {"name": "the bell", "side": "left"}}
        point = (*odd, [None, None], [1], [1, 2, 3], [float("nan"), 3], ["1", "2"])
        for bad in odd:
            self.assertEqual("unclear", self.word("fingers", {**HAND, "fingers": bad}), bad)
            self.assertEqual("unclear", self.word("knee", {**LEG, "knee_is": bad}), bad)
            self.assertEqual("unclear", exam.side({"things": {"bell": bad}}, things)[0], bad)
            self.assertEqual("unclear", self.word("hand_size", {**WHOLE, "largest_hand": bad}), bad)
            for k in ("opening_left", "opening_right", "iris_left", "iris_right"):
                self.assertEqual("unclear", self.word("gaze", EYE, {**EYE, k: bad}), (k, bad))
        for bad in (-1, 3.5):
            self.assertEqual("unclear", self.word("fingers", {**HAND, "fingers": bad}))
        for bad in (None, "", "cloth", {}, ["none"], ["None."], [""], [None], ["nothing"], ["cloth", "null"]):
            for seen in (3, 4):
                self.assertEqual("unclear", self.word("fingers", {"fingers": seen, "in_front": bad}), (seen, bad))
        for bad in ("Guessed", "Seen", "seen?", "guessed or seen"):
            self.assertEqual("unclear", self.word("knee", {**LEG, "knee_is": bad}))
        for bad in (None, "", "none"):
            self.assertEqual("unclear", self.word("knee", {**LEG, "knee_by": bad}), "seen, but by nothing")
        for bad in point:
            for k in ("hairline", "chin", "hand_from", "hand_to"):
                self.assertEqual("unclear", self.word("hand_size", {**WHOLE, k: bad}), (k, bad))
            for k in ("shoulder", "elbow", "wrist"):
                good = {"shoulder": [0, 0], "elbow": [0, 200], "wrist": [0, 360]}
                self.assertEqual("unclear", exam.arm([good, {**good, k: bad}], [[0, 0], [0, 100], [0, 180]], ([0, 0, 0, 0], 2), RULES["body"]["arm"])[0], (k, bad))
        for bad in (None, "", [], "left"):
            self.assertEqual("unclear", exam.side({"things": bad}, things)[0])
        for bad in ({}, None, {"verdict": "Fine"}, {"verdict": None}):
            said = exam.judge({"view": "eyes", "picture": "x", "where": None}, {"left": EYE, "right": EYE}, bad, {}, RULES)
            self.assertEqual("unclear", said["eye_colour"][0])
        self.assertEqual("unclear", self.word("gaze", EYE, {**EYE, "iris_left": 230, "iris_right": 170}), "the ends of the iris changed places")

    def test_the_exam_is_fair_rules_arm(self):
        joints, frame = [[0, 0], [0, 100], [0, 180]], ([0, 0, 0, 0], 2)
        read = lambda wrist: {"shoulder": [0, 0], "elbow": [0, 200], "wrist": wrist}
        rule = RULES["body"]["arm"]
        self.assertEqual("fine", exam.arm([read([0, 360]), read([0, 400])], joints, frame, rule)[0])        # 1.00 and 1.11
        self.assertEqual("no", exam.arm([read([0, 410]), read([0, 420])], joints, frame, rule)[0])          # 1.14 and 1.17
        self.assertEqual("unclear", exam.arm([read([0, 360]), read([0, 440])], joints, frame, rule)[0])     # too far apart
        self.assertEqual("unclear", exam.arm([read([0, 360]), read(None)], joints, frame, rule)[0])

    def test_the_exam_is_fair_rules_forearm(self):
        self.assertEqual("fine", self.word("forearm", WHOLE))
        low = {**WHOLE, "crotch": [50, 200]}
        self.assertEqual("no", self.word("forearm", low))
        long = {**ARM, "wrist": [0, 310]}
        self.assertEqual("no", self.word("forearm", {**WHOLE, "arms": {"left": ARM, "right": long}}))
        self.assertEqual("fine", self.word("forearm", {**WHOLE, "arms": {"left": ARM, "right": {**long, "towards_you": True}}}))


if __name__ == "__main__":
    unittest.main()
