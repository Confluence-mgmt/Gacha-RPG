"""The motion tools, with a hero, an enemy and effects made here by numbers. No picture of the project is needed, no key, no network."""
import glob, hashlib, json, os, re, subprocess, sys, tempfile, unittest
import numpy as np
from pathlib import Path

HERE = Path(__file__).resolve().parent.parent
ROOT = HERE.parent.parent
HOME = tempfile.TemporaryDirectory()
os.environ['MOTION_HOME'] = HOME.name
sys.path.insert(0, str(HERE))
import drawings  # noqa: E402

POSES = 'lift coil wind strike hit press haul rest idle0 idle1 idle2 idle3 wind_far through run hurt leap tuck kneel win lying back fall'.split()
LAYERS = 'arts_cut true_layer_back true_layer_fire true_layer_figure true_layer_blade super_layer_back super_layer_figure super_layer_hand'.split()


def blob(h, w, color, seed=0):
    """An oval with a ragged edge, colors already times alpha."""
    y, x = np.mgrid[-1:1:h * 1j, -1:1:w * 1j]
    a = (np.hypot(x, y) + .08 * np.sin(9 * np.arctan2(y, x) + seed) < .85).astype('f4')
    return np.dstack([a * c for c in color] + [a]).astype('f4')


def make_parts(folder):
    pic = Path(folder) / 'pic'
    pic.mkdir(exist_ok=True)
    y = np.linspace(0, 1, 1800, dtype='f4')[:, None, None]
    np.save(pic / 'plate.npy', np.broadcast_to(np.float32([.45, .35, .6]) * (1 - .3 * y), (1800, 1620, 3)).astype('f4'))
    for i, n in enumerate(('giant', 'giant_hurt', 'giant_knee')): np.save(pic / f'{n}.npy', blob(760, 800, (.30, .12, .08), i))
    np.savez(pic / 'poses.npz', **{n: blob(1024, 1024, (.8, .7, .6), i) for i, n in enumerate(POSES)})
    np.savez(pic / 'stones.npz', **{f's{i}': blob(180, 180, (.4, .35, .3), i) for i in range(4)})
    for i, (n, many) in enumerate(dict(slash_a=13, slash_b=13, burst=13, pillar=13, comet=4, crack=1, aura=2).items()):
        np.save(pic / f'{n}.npy', np.stack([(blob(256, 256, (1, .55, .1), i + k) * 255 * (1 - k / 16)).astype('u1') for k in range(many)]))
    for i, n in enumerate(LAYERS): np.save(pic / f'{n}.npy', (blob(300, 300, (.7, .4, .3), i) * 255).astype('u1'))


make_parts(HOME.name)
import check  # noqa: E402  reads the parts
import play  # noqa: E402


class Motion(unittest.TestCase):
    def test_same_twice(self):
        code = ("import hashlib,play as p\n"
                "h=hashlib.sha256()\n"
                "for n,t in (('attack',.8),('skill',1.2),('arts',.3),('arts',4.0),('super',5.8)):h.update(p.frame(p.Score(n),t,t).tobytes())\n"
                "print(h.hexdigest())")
        runs = [subprocess.run([sys.executable, '-c', code], cwd=HERE, capture_output=True, text=True, check=True).stdout for _ in range(2)]
        self.assertEqual(64, len(runs[0].strip()))
        self.assertEqual(*runs)

    def test_limits_are_measured(self):
        """A quiet film passes, and each limit is noticed when it is broken."""
        quiet = check.look('win')
        self.assertEqual(int(play.Score('win').len * 60 + 1) // 2, len(quiet), 'every second picture')
        self.assertTrue(check.judge(quiet)['ok'], check.judge(quiet))

        def broken(column, value, many): return [[*r[:column], value, *r[column + 1:]] if i < many else r for i, r in enumerate(quiet)]
        L = check.L
        self.assertTrue(check.judge(broken(1, L['white_share_most'] + .01, 3))['ok'], 'a tenth of a second of white is allowed')
        for column, value, many in ((1, L['white_share_most'] + .01, 4), (2, L['boss_covered_most'] + .01, 1), (3, L['outline_lab_least'] - .01, 1), (4, L['outline_light_least'] - .01, 1)):
            self.assertFalse(check.judge(broken(column, value, many))['ok'], f'column {column}')

    def test_what_is_measured_is_what_is_seen(self):
        f = np.zeros((400, 400, 3), 'u1')
        f[:200] = 255
        self.assertAlmostEqual(.5, check.white(f))
        mask = np.zeros((400, 400), 'f4')
        mask[100:300, 100:300] = 1
        seen = np.full((400, 400, 3), 60, 'u1')
        self.assertEqual((0., 0.), check.outline(seen, mask), 'the enemy has the color of what is behind him')
        seen[100:300, 100:300] = 160
        self.assertGreater(min(check.outline(seen, mask)), .95)

    def test_a_white_screen_is_noticed_in_a_film(self):
        was = play.frame
        play.frame = lambda sc, t, T: np.maximum(was(sc, t, T), 250 if .5 <= t < .8 else 0).astype('u1')
        try: found = check.judge(check.look('win'))
        finally: play.frame = was
        self.assertFalse(found['ok'])
        self.assertGreater(found['too_white'], .1)

    def test_score_sheets_fit(self):
        """Everything a sheet names is there, inside its length, and the sum is right."""
        for file in glob.glob(str(HERE / 'scores/*/*.json')):
            s = json.loads(Path(file).read_text())
            with self.subTest(file=Path(file).name):
                times = [b['at'] for b in s['body']]
                self.assertEqual(sorted(times), times)
                self.assertLess(times[-1], s['length'])
                self.assertLessEqual({b['pose'] for b in s['body']} - {'idle', 'none'}, set(POSES))
                self.assertTrue(all(0 <= h['at'] < s['length'] for h in s.get('hits', [])))
                if 'total' in s: self.assertEqual(sum(sum(h.get('numbers', [])) for h in s['hits']), s['total']['sum'])

    def test_a_job_for_drawings(self):
        h = json.loads((HERE / 'drawings_u01.json').read_text())
        for name, poses in h['sheets'].items():
            job = drawings.job(h, name, 'size.png')
            self.assertIn('FOUR' if len(poses) == 4 else 'TWO', job['prompt'])
            self.assertEqual('size.png', job['references'][1])
            self.assertTrue(all(p in job['prompt'] for p in poses))

    def test_the_table_is_whole_and_clean(self):
        text = (ROOT / 'docs/ABILITIES.md').read_text()
        self.assertEqual(79, len(re.findall(r'^\| hero_\d\d \| (?:attack|skill|arts|true|super) \| [\d.]+ \|', text, re.M)))
        files = subprocess.run(['git', 'ls-files', '-co', '--exclude-standard', '--', 'tools/motion', 'docs/ABILITIES.md', 'docs/MOTION.md'], cwd=ROOT, capture_output=True, text=True, check=True).stdout.split()
        self.assertGreater(len(files), 10)
        self.assertEqual([], [f for f in files if re.search(r'\.(png|jpe?g|mp4|mkv|gif|webp|npy|npz|wav)$', f)], 'no picture and no recording lies here')


if __name__ == '__main__': unittest.main()
