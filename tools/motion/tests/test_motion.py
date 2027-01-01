"""The motion tools, with a hero, an enemy and effects made here by numbers. No picture of the project is needed, no key, no network."""
import contextlib, glob, hashlib, json, os, re, subprocess, sys, tempfile, unittest
import cv2
import numpy as np
from pathlib import Path

HERE = Path(__file__).resolve().parent.parent
ROOT = HERE.parent.parent
HOME = tempfile.TemporaryDirectory()
os.environ['MOTION_HOME'] = HOME.name
sys.path.insert(0, str(HERE))
import drawings  # noqa: E402
import face  # noqa: E402
import lineup  # noqa: E402
import mend_u02  # noqa: E402
import links  # noqa: E402
import staff  # noqa: E402
import water  # noqa: E402

POSES = 'lift coil wind strike hit press haul rest idle0 idle1 idle2 idle3 wind_far through run hurt leap tuck kneel win lying back fall run_b lunge plant free'.split()
SMEARS = 'sm_over sm_down sm_back'.split()
GIANTS = 'giant giant_hurt giant_knee giant_windup giant_punch giant_struck giant_sink'.split()
LAYERS = 'arts_cut true_layer_back true_layer_fire true_layer_figure true_layer_blade super_layer_back super_layer_figure super_layer_hand'.split()


def blob(h, w, color, seed=0):
    """An oval with a ragged edge, colors already times alpha."""
    y, x = np.mgrid[-1:1:h * 1j, -1:1:w * 1j]
    a = (np.hypot(x, y) + .08 * np.sin(9 * np.arctan2(y, x) + seed) < .85).astype('f4')
    return np.dstack([a * c for c in color] + [a]).astype('f4')


def figure(seed=0):
    """A drawing of 256 x 256: a body, and to its left a weapon from (100, 180) to (30, 180)."""
    a = np.zeros((256, 256, 4), 'u1')
    a[130:232, 105:150] = (200, 180, 150, 255)
    a[170:190, 34:100] = (160 + seed % 9, 140, 110, 255)
    return a


@contextlib.contextmanager
def sheets(all_of_them):
    """Sheets of a test in a folder of their own, for the player here and for one that is started."""
    with tempfile.TemporaryDirectory() as folder:
        for name, sheet in all_of_them.items(): (Path(folder) / f'{name}.json').write_text(json.dumps(sheet))
        was, play.SCORES = play.SCORES, folder
        try: yield folder
        finally: play.SCORES = was


@contextlib.contextmanager
def field(color):
    """The same field, in one color."""
    was, play.plate = play.plate, np.broadcast_to(np.float32(color), play.plate.shape).astype('f4').copy()
    try: yield
    finally: play.plate = was


def make_parts(folder):
    pic = Path(folder) / 'pic'
    pic.mkdir(exist_ok=True)
    y = np.linspace(0, 1, 1800, dtype='f4')[:, None, None]
    np.save(pic / 'plate.npy', np.broadcast_to(np.float32([.45, .35, .6]) * (1 - .3 * y), (1800, 1620, 3)).astype('f4'))
    for i, n in enumerate(GIANTS): np.save(pic / f'{n}.npy', blob(760, 800, (.30, .12, .08), i))
    np.savez(pic / 'poses.npz', **{n: figure(i) for i, n in enumerate(POSES + [f'{n}~{k}' for n in SMEARS for k in range(3)])})
    np.savez(pic / 'stones.npz', **{f's{i}': blob(180, 180, (.4, .35, .3), i) for i in range(4)})
    for i, (n, many) in enumerate(dict(slash_a=13, slash_b=13, burst=13, pillar=13, comet=4, crack=1, aura=2).items()):
        np.save(pic / f'{n}.npy', np.stack([(blob(256, 256, (1, .55, .1), i + k) * 255 * (1 - k / 16)).astype('u1') for k in range(many)]))
    for i, n in enumerate(LAYERS): np.save(pic / f'{n}.npy', (blob(300, 300, (.7, .4, .3), i) * 255).astype('u1'))


make_parts(HOME.name)
import check  # noqa: E402  reads the parts
import play  # noqa: E402
import states  # noqa: E402


class Motion(unittest.TestCase):
    def test_same_twice(self):
        code = ("import hashlib,play as p\n"
                "h=hashlib.sha256()\n"
                "for n,t in (('attack',.8),('skill',1.2),('arts',.3),('arts',4.0),('super',5.8)):h.update(p.frame(p.Score(n),t,t).tobytes())\n"
                "print(h.hexdigest())")
        runs = [subprocess.run([sys.executable, '-c', code], cwd=HERE, capture_output=True, text=True, check=True).stdout for _ in range(2)]
        self.assertEqual(64, len(runs[0].strip()))
        self.assertEqual(*runs)

    def test_the_limits_are_those_of_the_rulings(self):
        """R87: core 12% for .1 s, light over the field 35%, boss covered 30%. R91: 60% by 10 in Lab, 45% by 5 in lightness. Hero .30 s, words never."""
        L = play.RULES
        self.assertEqual((.12, .1, .35, .35, .3), (L['white_share_most'], L['white_seconds_most'], L['light_over_field_most'], L['veil_most'], L['boss_covered_most']))
        self.assertEqual((10, .6, 5, .45), (L['outline_lab_step'], L['outline_lab_least'], L['outline_light_step'], L['outline_light_least']))
        self.assertEqual((.3, .3, 0), (L['hero_seen_least'], L['hero_hidden_seconds_most'], L['words_that_touch_most']))

    def rows(self, name='quiet', length=.5, **more):
        """A sheet played and measured, through the player: only an idle hero and a standing enemy, and what is added."""
        sheet = {'length': length, 'ability': 'Test', 'body': [{'at': 0, 'pose': 'idle'}], **more}
        with sheets({name: sheet}): return check.look(name)

    def broken(self, **more): return check.judge(self.rows(**more))['broken']

    def test_a_quiet_picture_passes_and_the_enemy_is_there(self):
        rows = self.rows()
        self.assertEqual(15, len(rows), 'every second picture')
        self.assertEqual([], check.judge(rows)['broken'])
        self.assertGreater(float((play.STAT['mask'] > .5).mean()), .05, 'the enemy is on the picture')
        self.assertGreater(min(r['hero'] for r in rows), .9)

    def test_the_glow_lies_on_water_in_front_of_him(self):
        enemy, hero, covered = np.float32([1, 1, 0, 0]), np.float32([0, 0, 0, 1]), np.float32([0, 1, 1, 1]); was = play.WET
        try:
            play.WET = True; np.testing.assert_array_equal([1, 0, 0, 1], play.unlit(enemy, hero, covered))
            play.WET = False; np.testing.assert_array_equal([1, 1, 0, 1], play.unlit(enemy, hero, covered), 'the film of the fire stays as it was')
        finally: play.WET = was
        self.assertEqual(0, play.unlit(None, None, covered))

    def test_each_limit_is_broken_by_a_picture(self):
        """One picture for each limit. A measuring that always says "fine" fails here."""
        burst = {'at': 0, 'what': 'burst', 'x': .37, 'y': .35, 'w': 1.1, 'for': 3, 'hot': 3, 'thin': 0}
        hit = {'at': .02, 'numbers': [11111], 'row': 0}
        with field((1, 1, 1)): self.assertIn('white', self.broken())
        self.assertIn('veil', self.broken(flood=[{'at': 0, 'for': 1, 'much': 1}]))
        self.assertIn('veil', self.broken(flood=[{'at': 0, 'for': 1, 'much': .37}]))
        self.assertIn('light', self.broken(white=[{'at': 0, 'for': 1, 'much': .5, 'color': '#ffffff'}]))
        self.assertIn('light', self.broken(effects=[{**burst, 'y': .5, 'w': 3, 'layer': 'back'}]), 'one explosion as large as the field')
        self.assertIn('covered', self.broken(effects=[burst]))
        self.assertIn('hero', self.broken(body=[{'at': 0, 'pose': 'none'}]), 'a sheet without any hero')
        self.assertIn('hero', self.broken(body=[{'at': 0, 'pose': 'idle', 'x': 3}]), 'a hero beside the picture')
        self.assertIn('hero', self.broken(body=[{'at': 0, 'pose': 'idle', 'x': 1.09}]), 'only an edge of him is on the picture')
        self.assertIn('hero', self.broken(body=[{'at': 0, 'pose': 'idle', 'x': play.BOSS, 'y': .2, 'behind': 1}]), 'the enemy stands before him')
        self.assertIn('words', self.broken(hits=[hit, dict(hit)]))

    def test_judged_at_the_very_limit(self):
        """A hair over is broken, on the limit is allowed."""
        rows, L = self.rows(), play.RULES
        for column, limit, worse, rule in (('light', L['light_over_field_most'], .01, 'light'), ('half', L['light_over_field_most'], .01, 'light'), ('veil', L['veil_most'], .01, 'veil'), ('covered', L['boss_covered_most'], .01, 'covered'),
                                           ('lab', L['outline_lab_least'], -.01, 'lab'), ('lightness', L['outline_light_least'], -.01, 'lightness'), ('touch', 0, 1, 'words')):
            for value, found in ((limit, []), (limit + worse, [rule])):
                with self.subTest(column=column, value=value): self.assertEqual(found, check.judge([{**r, column: value} if i == 3 else r for i, r in enumerate(rows)])['broken'])
        for column, value, rule, allowed in (('white', L['white_share_most'] + .01, 'white', 3), ('hero', L['hero_seen_least'] - .01, 'hero', 9)):
            for many, found in ((allowed, []), (allowed + 1, [rule])):
                with self.subTest(column=column, many=many): self.assertEqual(found, check.judge([{**r, column: value} if i < many else r for i, r in enumerate(rows)])['broken'])

    def test_a_flood_in_one_half_is_found(self):
        """Five comets on one spot leave the middle of the whole picture under the limit."""
        rows = self.rows(effects=[{'at': 0, 'what': 'comet', 'x': .8, 'y': .5, 'x1': .8, 'y1': .5, 'w': 1.2, 'layer': 'over', 'for': 3}] * 5)
        self.assertLess(max(r['light'] for r in rows), play.RULES['light_over_field_most'])
        self.assertIn('light', check.judge(rows)['broken'])

    def test_each_half_is_looked_at(self):
        for name, x, y in (('left', .1, .4), ('right', .9, .4), ('top', .5, .75), ('bottom', .5, 0)):
            r = self.rows(length=.2, effects=[{'at': 0, 'what': 'burst', 'x': x, 'y': y, 'w': .7, 'for': 3, 'hot': 3, 'layer': 'back'}])[2]
            with self.subTest(half=name): self.assertGreater(r['half'], r['light'] * 1.3)

    def test_what_is_just_allowed(self):
        self.assertNotIn('veil', self.broken(flood=[{'at': 0, 'for': 1, 'much': .34}]))
        gone = [{'at': 0, 'pose': 'idle'}, {'at': .1, 'pose': 'none'}, {'at': .36, 'pose': 'idle'}]
        self.assertNotIn('hero', self.broken(length=.6, body=gone))
        gone[2]['at'] = .5
        self.assertIn('hero', self.broken(length=.6, body=gone))

    def test_an_even_veil_is_measured_as_strong_as_it_is(self):
        rows = self.rows(white=[{'at': 0, 'for': 1, 'much': .4, 'color': '#ffffff'}])
        self.assertAlmostEqual(.4, rows[5]['veil'], 2)
        self.assertAlmostEqual(.4, rows[5]['light'], delta=.08)

    def test_the_outline_has_two_rulers(self):
        """An enemy a little lighter than what is behind him: 8 is not enough and 12 is, by color; 4 is not enough and 6 is, by lightness."""
        mask = np.zeros((400, 400), 'f4')
        mask[100:300, 100:300] = 1

        def seen(step, by):
            lab = np.full((400, 400, 3), (50, 0, 0), 'f4')
            lab[100:300, 100:300, by] += step
            return check.outline((cv2.cvtColor(lab, cv2.COLOR_LAB2RGB) * 255).round().astype('u1'), mask)
        self.assertEqual((0., 0.), check.outline(np.full((400, 400, 3), 60, 'u1'), mask), 'the enemy has the color of what is behind him')
        self.assertLess(seen(8, 2)[0], .05)
        self.assertGreater(seen(12.5, 2)[0], .9)
        self.assertLess(seen(4, 0)[1], .05)
        self.assertGreater(seen(6, 0)[1], .9)
        self.assertEqual((0., 0.), check.outline(np.zeros((400, 400, 3), 'u1'), np.zeros((400, 400), 'f4')), 'no enemy is no good enemy')

    def test_the_enemy_drowns_in_a_field_of_his_color(self):
        rims = {n: dict(g, halo=g['halo'] * 0, rim=g['rim'] * 0) for n, g in play.G.items()}
        old, play.G = play.G, rims
        try:
            with field((.30, .12, .08)): found = self.broken()
        finally: play.G = old
        self.assertIn('lab', found)
        self.assertIn('lightness', found)

    def test_the_tool_says_no(self):
        """The exit code: 0 for a good sheet, 1 for a broken one."""
        good = {'length': .1, 'ability': 'Test', 'body': [{'at': 0, 'pose': 'idle'}]}
        with sheets({'good': good, 'bad': {**good, 'flood': [{'at': 0, 'for': 1, 'much': 1}]}}) as folder:
            def run(*names): return subprocess.run([sys.executable, 'check.py', f'{HOME.name}/out.json', *names], cwd=HERE, env={**os.environ, 'MOTION_SCORES': folder}, capture_output=True, text=True)
            self.assertEqual(0, run('good').returncode)
            bad = run('good', 'bad')
            self.assertEqual(1, bad.returncode)
            self.assertIn('bad BROKEN: ', bad.stdout)

    def test_size_of_the_film(self):
        """R75: one pixel of the art is 2 x 2 pixels of the screen, at rest, in the first moment of a drawing, trembling, in the air and in every drawing."""
        self.assertEqual(2, play.PIXEL)
        rng, was = np.random.default_rng(3), play.RAW
        spots = np.zeros((256, 256, 4), 'u1')
        spots[128:232, 100:160] = np.dstack([rng.integers(20, 255, (104, 60, 3)), np.full((104, 60, 1), 255)])
        play.RAW = {n: spots for n in was}
        play._p.clear()
        try:
            for pose, more, t in (('idle', {}, 2), ('hit', {'x': .5137}, 0), ('hit', {'x': .5137}, .03), ('coil', {'look': 'tense'}, .2), ('leap', {'y': .2713}, .5), ('fall', {}, 1)):
                with self.subTest(pose=pose, t=t), sheets({'x': {'length': 3, 'ability': 'Test', 'body': [{'at': 0, 'pose': pose, 'stiff': 1, **more}]}}):
                    pic = play.Pic((1, .5 * play.W, .5 * play.H, 0, 0, 0))
                    play.draw_body(pic, play.Score('x'), t, t, 0)
                    rows, cols = [np.where((pic.f.max(-1) > .02).any(k))[0] for k in (1, 0)]
                    body = pic.f[rows[0]:rows[-1] + 1, cols[0]:cols[-1] + 1]
                    self.assertEqual((0, 0), (body.shape[0] % 2, body.shape[1] % 2))
                    for block in (body[::2, ::2], body[1::2, ::2], body[::2, 1::2]): self.assertLess(float(np.abs(block - body[1::2, 1::2]).max()), 1e-3)
                    if t >= .5: self.assertEqual((208, 120), body.shape[:2], '104 rows are 208 pixels')
        finally:
            play.RAW = was
            play._p.clear()

    def test_a_super_showcase_shows_at_once_who_it_is(self):
        """In the first tenth of a second the whole painting stands there under its red veil; only then the look runs along her."""
        was = {n: play.SC[n] for n in play.SC}
        y, x = np.mgrid[0:1500, 0:1500]
        face = ((np.hypot(x - 800, y - 320) < 130) * 255).astype('u1')
        play.SC.update(super_layer_back=np.dstack([np.zeros((1500, 1500, 3), 'u1'), np.full((1500, 1500), 255, 'u1')]), super_layer_figure=np.dstack([face] * 4), super_layer_hand=np.zeros((1500, 1500, 4), 'u1'))
        try:
            for a, there in ((.05, True), (.10, True), (.2, False), (.6, True)):
                pic = play.Pic((1, .5 * play.W, .5 * play.H, 0, 0, 0))
                play.show_super(pic, {'kind': 'super', 'name': 'x'}, a, a)
                spot, beside = pic.f[180:260, 560:620].mean(), pic.f[180:260, 250:310].mean()   # where her face is, and beside it
                with self.subTest(at=a): self.assertEqual(there, bool(spot > beside + .2), (spot, beside))
        finally: play.SC.update(was)

    def test_the_sheets_are_those_of_their_writer(self):
        """score_u01.py and score_u02.py write exactly the sheets that lie here, so nobody mends one of them by hand."""
        for unit in ('u01', 'u02'):
            with self.subTest(unit=unit), tempfile.TemporaryDirectory() as folder:
                for f in (f'score_{unit}.py', 'links.py', f'weapon_{unit}.json'): (Path(folder) / f).write_bytes((HERE / f).read_bytes())
                (Path(folder) / f'scores/{unit}').mkdir(parents=True)
                subprocess.run([sys.executable, '-I', f'{folder}/score_{unit}.py'], check=True)
                made = {p.name: p.read_text() for p in Path(folder, f'scores/{unit}').iterdir()}
                self.assertEqual(8, len(made))
                self.assertEqual(made, {p.name: p.read_text() for p in (HERE / f'scores/{unit}').iterdir()})

    def test_a_large_effect_is_never_white(self):
        """The effect pictures here are pure white; what arrives on the picture is a deep yellow, a thin one a pale yellow."""
        was = {n: play.FX[n] for n in ('burst', 'slash_a')}
        for n in was: play.FX[n] = np.full((13, 256, 256, 4), 255, 'u1')
        try:
            with sheets({n: {'length': 1, 'ability': 'Test', 'body': [{'at': 0, 'pose': 'none'}], 'effects': [{'at': 0, 'what': n, 'x': .8, 'y': .8, 'w': .3, 'for': 3, 'layer': 'back'}]} for n in was}):
                big, thin = [play.frame(play.Score(n), .2, .2)[int(play.GY - .8 * play.W) - 30:int(play.GY - .8 * play.W) + 30, 830:890].reshape(-1, 3).max(0) for n in was]
        finally: play.FX.update(was)
        self.assertGreater(big[0], 200, 'it is on the picture')
        self.assertLess(big[2], 90)
        self.assertLess(big[1], 200)
        self.assertLess(thin[2], 190)

    def test_an_unknown_word_is_refused(self):
        good = {'length': .1, 'ability': 'Test', 'body': [{'at': 0, 'pose': 'idle'}]}
        for more in ({'effects': [{'at': 0, 'what': 'blitz'}]}, {'effects': [{'at': 0, 'what': 'burst', 'layer': 'top'}]}, {'body': [{'at': 0, 'pose': 'dance'}]}, {'giant': [{'at': 0, 'pose': 'dance'}]}, {'weapon': [{'at': 0, 'state': 3}]}, {'showcase': {'kind': 'skill', 'name': 'x'}}):
            with self.subTest(more=more), sheets({'x': {**good, **more}}), self.assertRaises(ValueError): play.Score('x')

    def test_every_known_effect_draws_something(self):
        for n in play.EFFECTS:
            with self.subTest(effect=n):
                e = {'at': 0, 'what': n, 'x': .7, 'y': .4, 'x1': .5, 'y1': .3, 'w': .6, 'for': 1}
                pic = play.Pic((1, .5 * play.W, .5 * play.H, 0, 0, 0))
                play.effect(pic, e, .12, .12)
                self.assertGreater(float(pic.f.max() + pic.add.max() + pic.lin.max()), .01)

    def test_a_film_with_a_failed_part_is_no_film(self):
        good = {'length': .1, 'ability': 'Test', 'body': [{'at': 0, 'pose': 'idle'}]}
        with sheets({'bad': {**good, 'effects': [{'at': 0, 'what': 'blitz'}]}}) as folder:
            r = subprocess.run(['bash', str(HERE / 'film.sh'), 'x', '30', 'bad'], env={**os.environ, 'MOTION_SCORES': folder}, capture_output=True, text=True)
        self.assertNotEqual(0, r.returncode)
        self.assertIn('a part failed', r.stderr)

    def test_hits_lie_on_the_ticks_of_the_table(self):
        """Counted from the start of the action, each hit of a sheet lies within a tick of the table for R92, and the shares make a whole."""
        rows = re.findall(r'^\| (basic|skill|arts|true_arts|super_arts) \|.*\| (\d+)[^|]*\| ([\d (),]+) \|$', (ROOT / 'docs/MOTION.md').read_text(), re.M)
        self.assertEqual(5, len(rows))
        for name, end, hits in rows:
            s = json.loads((HERE / f'scores/u01/{dict(basic="attack", true_arts="true", super_arts="super").get(name, name)}.json').read_text())
            want = [(int(t), int(share)) for t, share in re.findall(r'(\d+) \((\d+)\)', hits)]
            with self.subTest(ability=name):
                self.assertEqual(10000, sum(share for _, share in want))
                self.assertLess(want[-1][0], int(end))
                self.assertEqual(len(want), len(s['hits']))
                for h, (tick, _) in zip(s['hits'], want): self.assertLessEqual(abs((h['at'] - s.get('start', 0)) * 30 - tick), 1, h['at'])

    def test_score_sheets_fit(self):
        """Everything a sheet names is there, inside its length, and the sum is right."""
        drawn = {p.stem[7:]: json.loads(p.read_text())['drawings'] for p in HERE.glob('weapon_u*.json')}
        for file in glob.glob(str(HERE / 'scores/*/*.json')):
            s = json.loads(Path(file).read_text())
            with self.subTest(file=Path(file).name):
                times = [b['at'] for b in s['body']]
                self.assertEqual(sorted(times), times)
                self.assertLess(times[-1], s['length'])
                self.assertLessEqual({b['pose'] for b in s['body']} - {'idle', 'none'}, set(POSES + SMEARS) | set(drawn.get(Path(file).parent.name, [])))
                self.assertLessEqual({g['pose'] for g in s.get('giant', [])}, {'stand'} | {g[6:] for g in GIANTS[1:]})
                self.assertLessEqual({w['state'] for w in s.get('weapon', [])}, {0, 1, 2})
                self.assertTrue(all(0 <= h['at'] < s['length'] for h in s.get('hits', [])))
                if 'total' in s: self.assertEqual(sum(sum(h.get('numbers', [])) for h in s['hits']), s['total']['sum'])

    def test_states_of_the_weapon(self):
        """Breaking and freed change the weapon and leave the body as it is; a smear is a fan and takes the straight weapon away."""
        plain = figure()
        c = {'from': 'hit', 'guard': [100, 180], 'tip': [30, 180], 'drawings': {'hit': {'guard': [100, 180], 'tip': [30, 180], 'smears': {'sm': 75}}}}
        out = states.make({'hit': plain}, c)
        self.assertEqual({'hit', 'hit~10', 'hit~11', 'hit~20', 'hit~21', 'hit~22', 'sm~0', 'sm~1', 'sm~2'}, set(out))
        for name, a in out.items():
            self.assertTrue(np.array_equal(plain[:, 105:], a[:, 105:]), f'{name}: the body')
            self.assertLessEqual(set(np.unique(a[..., 3])), {0, 255}, f'{name}: hard edges')
            if name != 'hit': self.assertFalse(np.array_equal(plain, a), name)
        self.assertGreater(int((out['sm~2'][:165, :100, 3] > 0).sum()), 500, 'the fan comes from above')

    def test_a_job_for_drawings(self):
        for h, name, poses in [(h, *one) for h in (json.loads(p.read_text()) for p in sorted(HERE.glob('drawings_u*.json'))) for one in h['sheets'].items()]:
            job = drawings.job(h, name, 'size.png')
            self.assertIn({4: 'FOUR', 2: 'TWO', 1: 'ONE'}[len(poses)], job['prompt'])
            self.assertEqual('size.png', job['references'][-1])  # a plan of the poses may stand before it
            self.assertEqual(('2K', '1:1', 'still'), (job['resolution'], job['shape'], job['kind']))
            for words in ('No light and no effects', 'no smear', 'Size is the most important thing', 'hard edges'): self.assertIn(words, job['prompt'])
            self.assertNotRegex(json.dumps(job), r'4K|https?:')
            for p in poses:
                parts = [p] if isinstance(p, str) else [p['shows'], p['weapon'], p['stands']]
                for text in parts: self.assertIn(text, job['prompt']); self.assertGreaterEqual(len(text.split()), 3)
            if any(isinstance(p, dict) for p in poses):
                self.assertEqual([p['name'] for p in poses], [d['name'] for d in job['drawings']])
                self.assertIn('pixel art', job['prompt'])
                self.assertNotRegex(job['prompt'].lower(), r'showcase|portrait|banner|key art')

    def test_a_plan_of_the_poses_goes_along_as_picture_2(self):
        h = json.loads((HERE / 'drawings_u02.json').read_text())
        h['plans'] = {'motion_a': 'plan.png'}
        one = drawings.job(h, 'motion_a')
        self.assertEqual(h['references'] + ['plan.png'], one['references'])
        self.assertIn('Picture 2 is a rough plan', one['prompt'])
        two = drawings.job(h, 'motion_a', 'good.png')
        self.assertEqual(h['references'] + ['plan.png', 'good.png'], two['references'])
        self.assertIn('Picture 3 shows other drawings', two['prompt'])
        self.assertNotIn('plan', drawings.job({**h, 'plans': {}}, 'motion_a', 'good.png')['prompt'])

    def test_mending_brings_no_new_color_and_stays_in_its_place(self):
        rng = np.random.default_rng(3)
        a = np.dstack([np.kron(rng.integers(20, 250, (32, 32, 3)), np.ones((8, 8, 1))), np.full((256, 256), 255)]).astype('u1')
        a[:, 200:] = 0
        colors = {tuple(c) for c in a[a[..., 3] > 0]} | {(*c, 255) for c in mend_u02.STILL}  # from her still, for the bare back in calm
        self.assertEqual({'float', 'thrust', 'hip', 'lying', 'calm'}, set(mend_u02.MENDED), 'no fault is left as it was bought')
        for name in mend_u02.MENDED:
            with self.subTest(drawing=name):
                was, d = a.copy(), mend_u02.Drawing(a); mend_u02.MENDED[name](d); now = d.a
                self.assertTrue((a == was).all(), 'the drawing that came in is untouched')
                self.assertLessEqual({tuple(c) for c in now[now[..., 3] > 0]}, colors)
                self.assertTrue(set(np.unique(now[..., 3])) <= {0, 255})
                self.assertGreater(int((now != a).any(-1).sum()), 0)
                x, y, x1, y1 = {'float': (121, 118, 256, 227), 'thrust': (141, 148, 256, 186), 'hip': (104, 179, 142, 201), 'lying': (90, 198, 166, 234), 'calm': (105, 123, 172, 227)}[name]
                rest = np.ones((256, 256), bool); rest[y:y1, x:x1] = False
                self.assertTrue((now[rest] == a[rest]).all(), 'nothing outside its box')
        self.assertTrue((mend_u02.mend('press', a, None, a) == a).all())

    def test_the_first_sheet_gets_her_own_head(self):
        """A plain large head on a body: it goes, the head of `command` comes, pixel for pixel, and the body below stays."""
        good = np.zeros((256, 256, 4), 'u1'); good[130:170, 98:142] = (96, 58, 144, 255); good[140:165, 104:122] = (255, 207, 168, 255); good[170:232, 105:135] = (60, 50, 90, 255); good[170:177, 117:121] = (164, 132, 222, 255); good[100:140, 145:150] = (225, 178, 101, 255)
        taken = mend_u02.head_of(good); there = taken[..., 3] > 0
        self.assertEqual(40 * 44 + 7 * 4, int(there.sum()), 'the head and a strand of hair; no body, no lantern beside it')
        self.assertEqual({'raise', 'hip', 'thrust', 'float'}, set(mend_u02.HEADS))
        for name, ((dx, dy), end, (x0, x1)) in mend_u02.HEADS.items():
            with self.subTest(drawing=name):
                a = np.zeros((256, 256, 4), 'u1'); middle = (x0 + x1) // 2; a[end - 43:end + 1, middle - 14:middle + 14] = (10, 200, 10, 255); a[end + 1:232, middle - 10:middle + 12] = (60, 50, 90, 255)
                now = mend_u02.head(name, a, good); new = np.roll(there, (dy, dx), (0, 1))
                self.assertTrue((now[new] == np.roll(taken, (dy, dx), (0, 1))[new]).all())
                self.assertFalse((now[..., :3] == (10, 200, 10)).all(-1).any(), 'nothing is left of the other head')
                below = ~new & (np.arange(256)[:, None] > end); self.assertTrue((now[below] == a[below]).all(), 'the body stays')

    def test_the_drawings_of_maren_are_the_mended_ones(self):
        """What lies in the project is what its paper names, also in a copy without the large files; with them, the head is that of `command`."""
        home = ROOT / 'art-src/units/u02/motion'; paper = json.loads((home / 'asset.json').read_text())['drawings']
        self.assertEqual({f.stem for f in home.glob('*.png')}, set(paper))
        for name, about in paper.items():
            raw = (home / f'{name}.png').read_bytes(); pointer = re.match(rb'version https://git-lfs.*?sha256:(\w+)', raw, re.S)
            self.assertEqual(about['file_sha256'], pointer[1].decode() if pointer else hashlib.sha256(raw).hexdigest(), name)
        for name in (*mend_u02.MENDED, *mend_u02.HEADS): self.assertIn('mended', paper[name], name)
        if not pointer:
            read = lambda n: np.array(staff.Image.open(home / f'{n}.png').convert('RGBA')); head = mend_u02.head_of(read('command'))
            for name, ((dx, dy), _, _) in mend_u02.HEADS.items():
                new = np.roll(head, (dy, dx), (0, 1)); self.assertTrue((read(name)[new[..., 3] > 0] == new[new[..., 3] > 0]).all(), name)

    def test_every_hand_of_maren_is_where_the_staff_is_held(self):
        """A hand moved in weapon_u02.json takes the staff out of her fist: its lantern no longer fits `tip`, and there is no skin at that place."""
        a = np.zeros((256, 256, 4), 'u1'); a[84:232, 93:99] = (110, 78, 60, 255); a[84:232, 93] = (30, 22, 30, 255); a[78:84, 66:99] = (110, 78, 60, 255); a[88:136, 56:84] = (90, 170, 230, 255); parts = staff.cut(a)
        for name, o in json.loads((HERE / 'weapon_u02.json').read_text())['drawings'].items():
            with self.subTest(drawing=name):
                self.assertEqual(list(staff.staff(parts, o)[1]), o['tip'])
                file = ROOT / f'art-src/units/u02/motion/{name}.png'
                if name.startswith('idle') or file.read_bytes().startswith(b'version https://git-lfs'): continue
                skin = staff.skin(np.array(staff.Image.open(file).convert('RGBA')))
                for x, y in staff.hands(o): self.assertGreater(int((skin & (np.hypot(*(np.mgrid[:256, :256] - np.float64([y, x])[:, None, None])) < 7)).sum()), 15, (x, y))

    def test_everything_a_list_of_maren_names_is_there(self):
        """Plans, pictures that go along and the sources of the film. And the painted water is the try that was chosen, never the refused one."""
        sheets, shapes, src = [json.loads((HERE / f).read_text()) for f in ('drawings_u02.json', 'shapes_water.json', 'sources_u02.json')]
        self.assertEqual(set(sheets['sheets']), set(sheets['plans']))
        names = [*sheets['references'], *sheets['plans'].values(), *src['field'].values(), *src['poses'].values(), *src['painted'].values(), *(src[k] for k in ('enemy', 'enemy_hurt', 'enemy_fight', 'staff', 'effects'))]
        for name in names: self.assertTrue((ROOT / name).exists(), name)
        self.assertEqual(set(json.loads((HERE / 'weapon_u02.json').read_text())['drawings']), set(src['poses']))
        self.assertEqual({'water_pillar': 'level-0-1', 'water_burst': 'level-0-1'}, {k: v['refused'] for k, v in shapes['shapes'].items() if 'refused' in v})
        for name, one in shapes['shapes'].items():
            chosen = re.match(r'level-0-\d', one['chosen'])[0]
            self.assertNotEqual(one.get('refused'), chosen, name); self.assertEqual(f'art-src/units/effects/still/{name}/{chosen}/generated.png', src['painted'][one['takes']])

    def test_water_has_light_caps_of_its_own(self):
        """The lightest a large and a thin effect may be: for her those of water in rules.json, for Kaeda those of the fire."""
        for unit, end in (('u01', ''), ('u02', '_water')):
            out = subprocess.run([sys.executable, '-c', 'import play as p,json;print(json.dumps([[round(float(v)*255) for v in c] for c in (p.CAP_BIG,p.CAP_THIN)]))'], cwd=HERE, env={**os.environ, 'MOTION_UNIT': unit}, capture_output=True, text=True, check=True).stdout
            self.assertEqual([[int(play.RULES[k + end][i:i + 2], 16) for i in (1, 3, 5)] for k in ('large_effect_lightest', 'thin_effect_lightest')], json.loads(out), unit)

    def test_the_sea_at_the_horizon_is_not_cut_off(self):
        """Nothing in its upper rows, and no crest that ends in an upright cut. A painted wave breaks to the left and goes on to the right edge of its picture."""
        v, u = np.mgrid[0:1:192j, 0:1:340j].astype('f4'); m = np.clip((v - .95 * (1 - np.clip(u / .55, 0, 1)) - .01) * 90, 0, 1); painted = np.dstack([m * .2, m * .5, m * .8, m]).astype('f4')
        for wave, turn in ((painted, False), (water.slash_a(1), True)):
            there = water.great_wave(wave, turn=turn)[..., 3] > .02
            self.assertEqual(0, int(there[:8].sum()), 'the top is clear')
            self.assertGreater(int(there[:200].any(0).sum()), 300, 'and the crests stand high')
            if not turn:
                top = np.argmax(there, 0).astype(int); self.assertLess(int(np.diff(top).max()), 45, 'the back of a crest runs down into the swell')

    def test_a_job_for_a_shape_of_an_element(self):
        h = json.loads((HERE / 'shapes_water.json').read_text())
        for name in h['shapes']:
            job = drawings.shape(h, name)
            self.assertEqual(('effects', '1K', 'still', name), (job['unit'], job['resolution'], job['kind'], job['drawings'][0]['name']))
            self.assertIn(job['drawings'][0]['shows'], job['prompt'])
            self.assertIn('black background', job['prompt'])
            self.assertEqual(1 if name[-2:] in ('_2', '_3') else 0, len(job['references']))

    def test_water_has_a_body_a_rim_and_foam(self):
        """It is no blue fire: dark inside, a pale line at the edge, white foam; and it goes by coming apart, not by getting darker."""
        for name, (make, many) in water.MADE.items():
            first = make(0)
            there = first[..., 3] > .9
            light = first[..., :3] @ np.float32([.35, .45, .2])
            self.assertGreater(float((light[there] < .35).mean()), .12, f'{name}: a dark body')
            self.assertGreater(float((light[there] > .75).mean()), .04, f'{name}: rim and foam')
            self.assertTrue((first[..., 2][there] + .02 >= first[..., 0][there]).all(), f'{name}: nothing warm')
            self.assertTrue((first[..., :3] <= first[..., 3:] + 1e-4).all(), f'{name}: colors are multiplied with their alpha')
            if many == 13:
                whole = [float((make(i)[..., 3] > .5).mean()) for i in (3, 7, 12)]
                self.assertGreater(whole[0], whole[1]); self.assertGreater(whole[1], whole[2]); self.assertGreater(whole[2], 0)

    def test_painted_water_comes_apart_in_thirteen_drawings(self):
        a = np.zeros((90, 120, 3), 'f4'); a[20:70, 20:100] = (.02, .10, .34); a[40:50, 20:100] = (.9, 1, 1)
        out = water.sequence('pillar', [a, a * .9, a * .8])
        self.assertEqual((13, 90, 120, 4), out.shape)
        self.assertGreater(out[0, 30, 60, 3], .9, 'the darkest blue is still water')
        self.assertEqual(0, out[0, 5, 5, 3])
        self.assertLess(float(out[12, ..., 3].sum()), float(out[0, ..., 3].sum()) * .5)

    def test_one_painted_column_gives_all_thirteen_drawings(self):
        rng = np.random.default_rng(4); p = np.zeros((296, 220, 3), 'f4'); p[20:280, 50:170] = cv2.resize(rng.random((26, 12, 3)).astype('f4'), (120, 260)) * .5 + (.1, .3, .5)
        q = water.sequence('pillar', [p]); self.assertEqual((13, 296, 220, 4), q.shape)
        whole = [float((f[..., 3] > .5).mean()) for f in q]
        self.assertLess(whole[0], .9 * whole[3], 'it shoots up')
        self.assertTrue(all(a >= b - .01 for a, b in zip(whole[3:], whole[4:])), whole); self.assertLess(whole[-1], .25 * whole[3])
        self.assertGreater(min(float(f[270:280, 60:160, 3].mean()) for f in q[:5]), .8, 'and stands on its base')
        self.assertLess(float(np.abs(q[3][100:200, 80:140, :3] - p[100:200, 80:140]).mean()), .05, 'in the colors of the painter')

    def test_one_painted_shape_gives_all_thirteen_drawings(self):
        rng = np.random.default_rng(5); p = np.zeros((120, 160, 3), 'f4'); p[20:100, 30:130] = cv2.resize(rng.random((10, 12, 3)).astype('f4'), (100, 80)) * .5 + (.1, .3, .5)
        for name in ('burst', 'slash_a', 'slash_b'):
            q = water.sequence(name, [p]); whole = [float((f[..., 3] > .5).mean()) for f in q]
            self.assertEqual((13, 120, 160, 4), q.shape); self.assertTrue((q[..., :3] <= q[..., 3:] + 1e-3).all(), name)
            self.assertTrue(all(a >= b - .02 for a, b in zip(whole[3:], whole[4:])), (name, whole)); self.assertLess(whole[-1], .3 * whole[3]); self.assertGreater(whole[-1], 0)
        self.assertLess(float((water.sequence('burst', [p])[0, ..., 3] > .5).mean()), .7 * whole[3], 'a splash grows out of its middle')
        q = water.pool(p); self.assertEqual((120, 160, 4), q.shape, 'as large as it was painted'); self.assertTrue((q[..., :3] <= q[..., 3:] + 1e-3).all())

    def test_drops_are_flecks_of_the_painting(self):
        p = np.zeros((300, 300, 3), 'f4'); p[100:200, 100:200] = (.1, .4, .8); p[20:28, 20:30] = p[250:259, 40:47] = (.8, .9, 1); p[5:7, 100:180] = 1
        q = water.flecks(p)
        self.assertEqual(2, len(q), 'not the shape itself, and no thread')
        for f in q: self.assertEqual((180, 180, 4), f.shape); self.assertEqual(0, f[0].max() + f[-1].max() + f[:, 0].max() + f[:, -1].max()); self.assertGreater(float(f[90, 90, 3]), .9)

    def scores_of_maren(self, waiting):
        with tempfile.TemporaryDirectory() as folder:
            subprocess.run([sys.executable, 'score_u02.py'], cwd=HERE, env={**os.environ, 'MOTION_SCORES': folder, 'MOTION_WAITING': waiting}, check=True)
            return {f.stem: json.loads(f.read_text()) for f in Path(folder).glob('*.json')}

    def test_only_painted_water_or_none(self):
        """What reads as an icon by numbers stays out until its picture is there; then it comes back by one word (score_u02.py, WAITING)."""
        now, later = self.scores_of_maren('burst,wave'), self.scores_of_maren('')
        what = lambda d: [e['what'] for sheet in d.values() for e in sheet['effects']]
        self.assertEqual(set(), {'burst', 'comet', 'slash_b', 'wave'} & set(what(now)))
        self.assertGreaterEqual(what(later).count('burst'), 13); self.assertEqual(1, what(later).count('slash_b')); self.assertNotIn('wave', what(later))
        for name, d in later.items(): self.assertEqual(json.loads((HERE / f'scores/u02/{name}.json').read_text()), d, f'{name} is written by the script')
        for d in (now, later): self.assertEqual({0}, {e['thin'] for name in ('attack', 'arts') for e in d[name]['effects'] if e['what'] == 'cone' and e['layer'] == 'mid'}, 'a jet covers him, it is no film')

    def test_the_last_beat_of_super_is_the_largest(self):
        for waiting in ('burst,wave', ''):
            d = self.scores_of_maren(waiting); s = d['super']; big = [h['at'] for h in s['hits'] if h.get('big')]
            last = [e for e in s['effects'] if e['what'] in ('pillar', 'slash_b') and abs(e['at'] - big[0]) < .15]; before = [e for e in s['effects'] if e['what'] == 'pillar' and .7 < e['at'] < big[0] - .15]
            self.assertGreater(max(e['w'] for e in last), 1.5 * max(e['w'] for e in before)); self.assertGreaterEqual(max(e['x'] + e['w'] / 2 for e in last) - min(e['x'] - e['w'] / 2 for e in last), 1, 'as wide as the field')

    def test_light_of_water_is_cold_and_as_strong(self):
        self.assertEqual((.2, .5, .9), links.cold((.2, .5, .9)))
        r, g, b = links.cold((1, .42, .08))
        self.assertLess(r, g); self.assertLess(g, b); self.assertEqual(1, b)

    def test_the_staff_is_turned_in_whole_pixels(self):
        a = np.zeros((256, 256, 4), 'u1')  # a staff with a lantern in the places it has in her still, a hand, an arm and a body
        a[84:232, 93:99] = (110, 78, 60, 255); a[84:232, 96] = (90, 60, 48, 255); a[84:232, [93, 98]] = (30, 22, 30, 255)
        a[78:84, 66:99] = (110, 78, 60, 255); a[80:88, 69:72] = (220, 170, 70, 255); a[88:136, 56:84] = (90, 170, 230, 255); a[88:92, 56:84] = (200, 150, 60, 255)
        a[166:176, 92:104] = (245, 190, 150, 255); a[166:178, 104:125] = (90, 55, 145, 255); a[128:232, 122:172] = (90, 55, 145, 255)
        parts = staff.cut(a)
        again, tip = staff.lay(parts[2], parts, {'guard': [95.5, 171], 'turn': 0, 'swing': 0})
        self.assertLess(int((again != a).any(-1).sum()), 40, 'put back as it was, it is the still again')
        self.assertEqual((69.5, 110.0), tip)
        colors = {tuple(c) for c in a[a[..., 3] > 0]}
        level, (x, y) = staff.lay(parts[2], parts, {'guard': [95.5, 171], 'turn': 90, 'swing': 0, 'grip': 40})
        self.assertLessEqual({tuple(c) for c in level[level[..., 3] > 0]}, colors)
        self.assertLess(x, 60); self.assertGreater(y, 171, 'the lantern hangs down')

    def test_the_staff_of_the_seller_goes_and_the_right_one_comes(self):
        a = np.zeros((256, 256, 4), 'u1'); a[128:232, 122:172] = (90, 55, 145, 255)  # a body, in front of it a level shaft in a fist, at its left end a lantern
        clean = a.copy(); a[178:184, 60:200] = (110, 78, 60, 255); a[184:214, 50:70] = (90, 170, 230, 255); a[150:154, 20:24] = (110, 78, 60, 255)
        a[174:188, 130:142] = (245, 190, 150, 255)
        old = {'wood': [[[200, 184], [200, 178], [60, 178], [60, 184]]], 'lantern': [[[50, 184], [70, 184], [70, 214], [50, 214]]]}
        body, gone = staff.without(a, {'guard': [136, 181], 'old': old})
        self.assertTrue((body[:, :122, 3] == 0).all() and (body[:, 172:, 3] == 0).all(), 'no shaft, no lantern, no loose speck beside her')
        outside = np.ones((256, 256), bool); outside[172:190, 126:146] = False
        self.assertTrue((body[outside] == clean[outside]).all(), 'the body goes on where the shaft was')
        self.assertTrue((body[180, 136, :3] == (245, 190, 150)).all(), 'the fist stays')
        still = np.zeros((256, 256, 4), 'u1'); still[84:232, 93:99] = (110, 78, 60, 255); still[84:232, 93] = (30, 22, 30, 255); still[78:84, 66:99] = (110, 78, 60, 255); still[88:136, 56:84] = (90, 170, 230, 255)
        parts = staff.cut(still); o = {'guard': [136, 181], 'turn': 90, 'swing': 0, 'old': old}
        _, down = staff.lay(a, parts, o); _, up = staff.lay(a, parts, {**o, 'level': {'up': 15, 'far': 32}})
        self.assertAlmostEqual(down[0], up[0], delta=60)
        self.assertGreater(down[1], up[1] + 25, 'held level the bend rises, and the lantern hangs beside the shaft and not far below it')

    def test_a_level_staff_carries_its_lantern(self):
        a = np.zeros((256, 256, 4), 'u1')  # her staff drawn by hand, for a copy of the project without its large files
        a[84:232, 93:99] = (110, 78, 60, 255); a[84:232, 95:97] = (73, 51, 47, 255); a[84:232, [93, 98]] = (30, 22, 30, 255); a[78:84, 66:99] = (110, 78, 60, 255)
        a[80:88, 69:72] = (220, 170, 70, 255); a[88:136, 56:84] = (90, 170, 230, 255); a[88:92, 56:84] = (200, 150, 60, 255); a[166:176, 92:104] = (245, 190, 150, 255)
        staffs = {'drawn': a}; still = HERE.parents[1] / 'art-src/units/u02/still/pixels/pixels.png'
        if not still.read_bytes().startswith(b'version https://git-lfs'): staffs['her still'] = staff.Image.open(still).convert('RGBA')
        held = {n: o for n, o in json.loads((HERE / 'weapon_u02.json').read_text())['drawings'].items() if 'level' in o}
        self.assertGreater(len(held), 5)
        for which, parts in ((n, staff.cut(v)) for n, v in staffs.items()):
            for name, o in held.items():
                with self.subTest(staff=which, drawing=name):
                    w, _ = staff.staff(parts, {**o, 'bare': True}); both, tip = staff.staff(parts, o)
                    self.assertEqual(1, staff.nd.label(w[..., 3] > 0, np.ones((3, 3)))[1], 'the wood is one piece from its end to its tip')
                    self.assertEqual(1, staff.nd.label(both[..., 3] > 0, np.ones((3, 3)))[1], 'and the lantern touches it')
                    lamp = np.hypot(*(np.mgrid[:256, :256] - np.float64([tip[1], tip[0]])[:, None, None])) < 14
                    self.assertLess(int((lamp & (w[..., 3] > 0)).sum()), 25, 'no wood behind the glass')
                    self.assertTrue(8 <= tip[0] <= 248 and 8 <= tip[1] <= 232, tip)

    def test_every_jet_of_maren_leaves_the_glass_of_her_lantern(self):
        tips = links.tips('u02'); k = links.PIXEL / links.W; jets = 0
        for name in ('attack', 'arts'):
            d = json.loads((HERE / f'scores/u02/{name}.json').read_text())
            self.assertNotIn('comet', [e['what'] for e in d['effects']], 'its tail would lie behind her')
            for e in (e for e in d['effects'] if e['what'] == 'cone'):
                jets += 1
                for t in np.linspace(e['at'] + .02, e['at'] + .95 * e['for'], 9):
                    line, x, _ = links.spot(d, t); dx, dy = tips[line['pose']]['tip']
                    with self.subTest(sheet=name, at=round(float(t), 2)):
                        self.assertAlmostEqual(x + dx * k, e['x'], delta=.02); self.assertAlmostEqual(dy * k - 18 / links.W, e['y'], delta=.02)
        self.assertGreaterEqual(jets, 6)

    def test_a_face_is_found_again_in_its_size(self):
        a = np.random.default_rng(5).integers(0, 255, (16, 16, 3)).astype('u1'); a = cv2.resize(a, (114, 114), interpolation=cv2.INTER_CUBIC).astype('f4')
        for size, near in ((.92, .015), (.93, .006), (1.06, .015)):  # .93 lies between two of the large steps: only the small ones find it
            field = np.full((400, 400, 3), 90, 'f4'); q = cv2.resize(a, None, fx=size, fy=size, interpolation=cv2.INTER_AREA); field[100:100 + len(q), 150:150 + len(q)] = q
            like, found, turn = face.fit(a, field)
            self.assertGreater(like, .95); self.assertAlmostEqual(size, found, delta=near); self.assertLessEqual(abs(turn), 1)

    def test_the_sheets_of_maren_strike_when_the_sim_does(self):
        """R92: the hits stand in config/skills.json, 30 ticks a second, and she never leaves the picture."""
        skills = {s['id']: s for s in json.loads((ROOT / 'config/skills.json').read_text())['skills']}
        for name, key in dict(attack='basic', skill='skill', arts='arts', true='true', super='super').items():
            sheet = json.loads((HERE / f'scores/u02/{name}.json').read_text())
            ticks = [h['atTick'] for h in skills[f'u02_{key}']['hits']]
            self.assertEqual(ticks, [round((h['at'] - sheet.get('start', 0)) * 30) for h in sheet['hits']], name)
            self.assertNotIn('none', {b['pose'] for b in sheet['body']})

    def test_hair_is_measured_in_the_color_of_the_hero(self):
        """The same block of hair in red and in violet has the same size, and the dark violet cape beside it is no hair."""
        for color, ink in {'red': (190, 50, 30), 'violet': (165, 125, 220)}.items():
            a = np.zeros((256, 256, 4), int)
            a[130:160, 100:140] = (*ink, 255)
            a[160:230, 90:180] = (90, 55, 140, 255)
            self.assertEqual((42, 32), lineup.hair(a, color), color)
            self.assertEqual((0, 0), lineup.hair(a, 'red' if color == 'violet' else 'violet'), color)

    def test_the_table_is_whole_and_clean(self):
        text = (ROOT / 'docs/ABILITIES.md').read_text()
        self.assertEqual(79, len(re.findall(r'^\| hero_\d\d \| (?:attack|skill|arts|true|super) \| [\d.]+ \|', text, re.M)))
        files = subprocess.run(['git', 'ls-files', '-co', '--exclude-standard', '--', 'tools/motion', 'docs/ABILITIES.md', 'docs/MOTION.md'], cwd=ROOT, capture_output=True, text=True, check=True).stdout.split()
        self.assertGreater(len(files), 10)
        self.assertEqual([], [f for f in files if re.search(r'\.(png|jpe?g|mp4|mkv|gif|webp|npy|npz|wav)$', f)], 'no picture and no recording lies here')


if __name__ == '__main__': unittest.main()
