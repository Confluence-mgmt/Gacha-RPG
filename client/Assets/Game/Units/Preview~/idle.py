# The other drawing of how each hero stands: breathed out, as in a fight, for the strip of the team (T-245). Nothing is drawn here: it is cut out of the atlas of his fight and laid over stand_<unit>.png, pixel on pixel.
#   python3 idle.py      needs git lfs pull; writes stand_<unit>_1.png and a line for it into ../pictures.json
# One and not two, as some have in the fight: each takes .8 MB on a phone. Who stands here otherwise than in the fight (u01: there her face changes from drawing to drawing) sinks like a shadow.
# Who has no such drawing (a shadow) sinks by one of his pixels, which are two of the glass: one row goes out of his middle, and his feet stay.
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
if __name__ == '__main__':
    f = HERE + '/../pictures.json'; text = open(f).read(); book = {p['name']: p for p in json.loads(text)['pictures']}
    for g in sorted(glob.glob(OUT + 'stand_*.png')):
        u = os.path.basename(g)[6:-4]
        if '_' in u: continue
        stand = small(g); each = drawings(u); off = 0; save = lambda c, name: c.resize((W * 2, H * 2), Image.NEAREST).save(OUT + name + '.png', optimize=True)
        if each: off, dx, dy = over(stand, each[0])
        if each and not off: out = Image.new('RGBA', (W, H)); out.paste(each[1], (dx, dy))
        else:
            x0, y0, x1, y1 = stand.getbbox(); cut = (y0 + y1) // 2; out = stand.copy(); out.paste((0, 0, 0, 0), (0, 0, W, cut + 1)); out.paste(stand.crop((0, 0, W, cut)), (0, 1))
        name = f'stand_{u}_1'; save(out, name); print(u, 'pixels that differ from the standing one:', off)
        if name not in book:
            old = book['stand_' + u]; line = '  ' + json.dumps({'name': name, 'size': old['size'], 'safe': old['safe'], 'what': 'the same, breathed out: his upper half one pixel lower, his feet where they were. The app changes between the two'}, ensure_ascii=False)
            i = text.index('\n', text.index('{"name": "stand_' + u + '"')); text = text[:i] + '\n' + line + ',' + text[i:]
    json.loads(text); open(f, 'w').write(text)
