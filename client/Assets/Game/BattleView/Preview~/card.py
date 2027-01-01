"""The pictures of the card before a fight (Logic/Places/StageCard.cs, T-266): the two places of the fights, each in one piece, and who waits there, as a dark shape against the sky.
  from the root of the repo, with the python of tools/art/post/run.sh:  <python> client/Assets/Game/BattleView/Preview~/card.py
All of it is laid together out of our own pictures (Art/Places, Art/Enemies). Nothing is bought or painted.
"""
import cv2
import numpy as np
from PIL import Image
ART, OUT = 'client/Assets/Art/', 'client/Assets/Game/BattleView/Resources/Looks/Plain/Pictures/'
W, H, HORIZON = 1180, 1888, 787
load = lambda f: np.asarray(Image.open(f).convert('RGBA')).astype('f4')


def over(a, b, x, y):
    """b laid over a, with its corner there."""
    x0, y0, x1, y1 = max(0, x), max(0, y), min(a.shape[1], x + b.shape[1]), min(a.shape[0], y + b.shape[0]); c = b[y0 - y:y1 - y, x0 - x:x1 - x]; k = c[..., 3:] / 255
    a[y0:y1, x0:x1, :3] = a[y0:y1, x0:x1, :3] * (1 - k) + c[..., :3] * k


def place(name):
    far, middle, ground = (load(ART + f'Places/Resources/Places/{name}_{l}.png') for l in ('far', 'middle', 'ground')); o = np.zeros((H, W, 4), 'f4'); o[..., 3] = 255
    over(o, far, 0, HORIZON - 787); s = W / 1080; m = cv2.resize(middle, None, fx=s, fy=s, interpolation=cv2.INTER_CUBIC); over(o, m, 0, round(HORIZON - 660 * s))
    s = (H - HORIZON + 4) / 775; g = cv2.resize(ground, None, fx=s, fy=s, interpolation=cv2.INTER_CUBIC); over(o, g, (W - g.shape[1]) // 2, HORIZON - 2)
    # Darker to the foot, where the name stands, and a little to the top.
    y = np.arange(H) / H; dark = 1 - .80 * np.clip((y - .52) / .28, 0, 1) ** 1.2 - .35 * np.clip((.16 - y) / .16, 0, 1)
    o[..., :3] *= dark[:, None, None]; Image.fromarray(o.clip(0, 255).round().astype('u1')).save(OUT + f'card_place_{name}.png', optimize=True)


def shape(name, rgba, high, embers=0):
    """Nearly black, with the light of the sky behind him on his edge: from the upper right, where the sun stands in both places."""
    s = high / rgba.shape[0]; a = cv2.resize(rgba[..., 3], None, fx=s, fy=s, interpolation=cv2.INTER_CUBIC); r = max(1.0, s * .8)
    a = np.clip((cv2.GaussianBlur(a, (0, 0), r) / 255 - .5) * 2 * r + .5, 0, 1) if s > 1.5 else np.clip(a / 255, 0, 1)
    a = np.pad(a, 12); soft = cv2.GaussianBlur(a, (0, 0), 3); shifted = np.roll(np.roll(soft, 4, 0), -4, 1); rim = np.clip((a - shifted) * 1.3, 0, 1)
    c = np.array([20, 12, 34], 'f4') * (1 - rim[..., None]) + np.array([255, 150, 96], 'f4') * rim[..., None]
    if embers:
        big = np.pad(cv2.resize(rgba[..., :3], None, fx=s, fy=s, interpolation=cv2.INTER_AREA), ((12, 12), (12, 12), (0, 0))); hot = np.clip((big[..., :1] - big[..., 2:]) / 255 * 1.5, 0, 1); c = np.maximum(c, big * hot * embers)
    o = np.dstack([c, a * 255]).clip(0, 255).round().astype('u1'); o[o[..., 3] == 0] = 0; Image.fromarray(o).save(OUT + f'card_foe_{name}.png', optimize=True); print(name, o.shape[1], o.shape[0])


for n in ('dusk', 'day'): place(n)
shape('giant', load(ART + 'Places/Resources/Places/giant.png'), 1040, .45)
for n in ('hound', 'shield', 'mage', 'knight'):
    a = load(ART + f'Enemies/Resources/Enemies/{n}_fire.png')[:192, :240]; y, x = np.where(a[..., 3] > 128); shape(n, a[y.min():y.max() + 1, x.min():x.max() + 1], round((y.max() + 1 - y.min()) * 5))
