# The other two drawings of how each hero stands, half and wholly breathed out, as in a fight, for the strip of the team (T-245). Nothing is drawn here: they are cut out of the atlas of his fight and laid
# over stand_<unit>.png, pixel on pixel.
#   python3 idle.py      needs git lfs pull; writes stand_<unit>_1.png and _2.png and a line for each into ../pictures.json. Run it after team.mjs, which writes that list anew
# Kaeda (u01) stands here as in the last of her four; the first of them has another face and bent knees, so she takes the two between: her coat and her hair blow.
# Who has no such drawing (a shadow, and the second one of u07) sinks by one of his pixels, which are two of the glass: one row goes out of his middle, and his feet stay.
import glob, json, os, sys
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__)); ASSETS = HERE + '/../../..'; OUT = HERE + '/../Resources/Looks/Plain/Pictures/'
W, H = 240, 208 # of his own pixels; the files are twice as large
def small(f): return Image.open(f).convert('RGBA').resize((W, H), Image.NEAREST)
def distinct(frames):
    out = []
    for f in frames:
        if all(f.tobytes() != o.tobytes() for o in out): out.append(f)
    return out
def laid(atlas, s, px, py):
    x, y, w, h = s['rect']; c = Image.new('RGBA', (W * 2, H * 2)); c.paste(atlas.crop((x, y, x + w, y + h)), (s['offset'][0] - px + W, s['offset'][1] - py + H + H // 2)); return c
def drawings(u):
    f = f'{ASSETS}/Art/Units/{u}/animation.json'
    if os.path.exists(f):
        d = json.load(open(f)); px, py = d['pivot']; a = Image.open(f.replace('animation.json', 'atlas_0.png')).convert('RGBA')
        return distinct([laid(a, s, px, py) for s in d['actions']['idle']['sprites']])
    d = f'{ASSETS}/Art/Units/{u}/Resources/Motion/{u}/'
    if not os.path.exists(d + 'motion.json'): return []
    m, p = json.load(open(d + 'motion.json')), json.load(open(d + 'motion_parts.json')); names = list(p['atlases']); a = {n: Image.open(d + n).convert('RGBA') for n in names}
    each = [p['drawings'][n][0] for n in m['drawings']['idle']['pictures']]; px, py = each[0]['size'][0] // 2, each[0]['offset'][1] + each[0]['rect'][3]
    return distinct([laid(a[names[s['atlas']]], s, px, py) for s in each])
def over(stand, first):
    """Where the first drawing lies on the one that stands there: none of them is moved by this but by whole pixels."""
    a = np.asarray(stand).astype(int); b = np.asarray(first).astype(int); best = None
    bx, by = stand.getbbox()[:2]; fx, fy = first.getbbox()[:2]
    for dx in range(bx - fx - 6, bx - fx + 7):
        for dy in range(by - fy - 6, by - fy + 7):
            c = np.zeros_like(a); x0, y0 = max(0, dx), max(0, dy); part = b[max(0, -dy):max(0, -dy) + H - y0, max(0, -dx):max(0, -dx) + W - x0]; c[y0:y0 + part.shape[0], x0:x0 + part.shape[1]] = part
            n = int(((np.abs(a - c).max(-1) > 8) & ((a[..., 3] > 0) | (c[..., 3] > 0))).sum())
            if best is None or n < best[0]: best = (n, dx, dy)
    return best
def sunk(c, n):
    x0, y0, x1, y1 = c.getbbox(); cut = (y0 + y1) // 2 - 12 * (n - 1); out = c.copy(); out.paste((0, 0, 0, 0), (0, 0, W, cut + 1)); out.paste(c.crop((0, 0, W, cut)), (0, 1)); return out
if __name__ == '__main__':
    f = HERE + '/../pictures.json'; text = open(f).read(); book = {p['name']: p for p in json.loads(text)['pictures']}
    for g in sorted(glob.glob(OUT + 'stand_*.png')):
        u = os.path.basename(g)[6:-4]
        if '_' in u: continue
        stand = small(g); each = drawings(u); off = 0; save = lambda c, name: c.resize((W * 2, H * 2), Image.NEAREST).save(OUT + name + '.png', optimize=True)
        if each: off, dx, dy = over(stand, each[0])
        last = stand
        for n in (1, 2):
            if n < len(each): out = Image.new('RGBA', (W, H)); out.paste(each[n], (dx, dy))
            else: out = sunk(last, n)
            name = f'stand_{u}_{n}'; save(out, name); last = out
            if name not in book:
                old = book['stand_' + u]; line = '  ' + json.dumps({'name': name, 'size': old['size'], 'safe': old['safe'], 'what': 'the same, ' + ('half' if n == 1 else 'wholly') + ' breathed out, his feet where they were. The app goes from one to the next'}, ensure_ascii=False)
                i = text.index('\n', text.index('{"name": "stand_' + u + ('"' if n == 1 else '_1"'))); text = text[:i] + '\n' + line + ',' + text[i:]
        print(u, len(each), 'drawings, pixels of the first that differ from the standing one:', off)
    json.loads(text); open(f, 'w').write(text)
