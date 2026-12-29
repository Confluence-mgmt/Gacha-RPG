# The console that the buttons at the foot of Home sit in: black iron and gold like the bar with the tabs, higher in the middle, round the large button.
#   python3 console.py      writes home_console.png (by code alone) and home_ground.png (the floor of home_heroes) into ../Resources/Looks/Plain/Pictures.
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)) + '/../../UiKit/Paint~')
from kit import *
OUT = os.path.abspath(os.path.dirname(os.path.abspath(__file__)) + '/../Resources/Looks/Plain/Pictures') + '/'
GOLD = [(0, '#FFF6C4'), (.18, '#FFD766'), (.45, '#D9942B'), (.6, '#8E4F16'), (.8, '#E3A33A'), (1, '#FFE79A')]; IRON = [(0, '#4A4260'), (.3, '#241C38'), (1, '#120C20')]; INK = '#0A0512'
W, H, S = 1080, 470, 1.5; w, h = round(W * S), round(H * S)
MID, ROUND, TOP = 530, 206, 56      # the middle of Quests, how far the arch is from it, and where the shoulders are

def shape(i):
    """The outline, i further inside: shoulders with cut corners, and the arch round the large button."""
    r = ROUND - i; cy = 208; half = math.sqrt(max(1, r * r - (cy - TOP - i) ** 2)); a0 = math.atan2(TOP + i - cy, -half); a1 = math.atan2(TOP + i - cy, half)
    arch = [(MID + r * math.cos(a), cy + r * math.sin(a)) for a in np.linspace(a0 if a0 < 0 else a0 - 2 * math.pi, a1, 60)]
    c = 26 - i * .59
    p = [(i, H + 20), (i, TOP + i + c), (i + c, TOP + i)] + arch + [(W - i - c, TOP + i), (W - i, TOP + i + c), (W - i, H + 20)]
    return [(x * S, y * S) for x, y in p]

o = Image.new('RGBA', (w, h)); full = lambda s: grad(w, h, s)
glow_ = mask(w, h, shape(-2), 2, 10); d = Image.new('RGBA', (w, h), (8, 2, 20, 255)); d.putalpha(glow_.point(lambda v: int(v * .8))); o.alpha_composite(d)
for i, g in ((0, [(0, INK), (1, INK)]), (3, GOLD), (8, IRON), (17, GOLD[::-1]), (21, [(0, INK), (1, INK)])): lay(o, full(g), mask(w, h, shape(i), 2))
body = full([(0, '#2E2260'), (.35, '#1C1240'), (1, '#120A2C')]); body.alpha_composite(light(w, h, .49, .5, .5, .75, '#7A4CFF', .42)); body.alpha_composite(light(w, h, .49, .45, .3, .55, '#FF8A3A', .35))
m = mask(w, h, shape(23), 2); lay(o, body, m)
edge = ImageChops.subtract(m, mask(w, h, [(x, y + 9) for x, y in shape(25)], 2, 5)); lay(o, Image.new('RGBA', (w, h), (6, 2, 16, 255)), edge.point(lambda v: int(v * .7)))
# seams between the upper and the lower button at both sides, and studs where the plates meet
q = ImageDraw.Draw(o)
for x0, x1 in ((34, 338), (722, 1046)):
    y = 243 * S; q.line((x0 * S, y, x1 * S, y), fill=(8, 3, 20, 255), width=5); q.line((x0 * S, y + 4, x1 * S, y + 4), fill=(140, 104, 60, 150), width=2)
for x in (340, 720):
    for y in (86, 243, 446):
        for r, c in ((9, (10, 5, 18, 255)), (7, (217, 148, 43, 255)), (4, (255, 230, 150, 255))): q.ellipse(((x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S), fill=c)
o.save(OUT + 'home_console.png')

def ground():
    """The lit place that the hero of Home stands on: the circle in the floor of home_heroes on a round of stone, with a soft shadow. In the frame of the figures of ../../Heroes, so that both have one foot line."""
    fw, fh, foot = 1050, 1694, 1585; rx, ry = 505, 118
    a = np.asarray(raw('home_heroes').crop((118, 2178, 1414, 2640)).resize((2 * rx, 2 * ry), Image.LANCZOS).convert('RGBA')).astype('f4'); a[..., :3] = np.clip(a[..., :3] * 1.55, 0, 255)
    y, x = np.mgrid[0:2 * ry, 0:2 * rx]; d = np.hypot((x - rx) / rx, (y - ry) / ry); a[..., 3] = 255 * np.clip((1 - d) * 60, 0, 1); top = Image.fromarray(a.astype('u1'))
    top.alpha_composite(light(2 * rx, 2 * ry, .5, .5, .5, .55, '#FFC06A', .55))
    # the shadow is darkest where the feet are
    s = np.zeros((2 * ry, 2 * rx, 4), 'u1'); s[..., :3] = (14, 5, 26); s[..., 3] = 150 * np.clip(1 - np.hypot((x - rx) / (rx * .62), (y - ry * 1.05) / (ry * .55)), 0, 1) ** .8; top.alpha_composite(Image.fromarray(s))
    o = Image.new('RGBA', (fw, fh)); left, up, deep = (fw - 2 * rx) // 2, foot - ry, 30
    o.alpha_composite(light(fw, 500, .5, .5, .5, .5, '#FF9A3E', .5), (0, foot - 250 + (fh - foot - 250 if foot + 250 > fh else 0)))
    for i in range(deep, 0, -1):    # the edge of the stone, from below to its gold rim
        c = (217, 148, 43, 255) if i <= 7 else (int(44 - i * .7), int(32 - i * .5), int(60 - i * .8), 255); ImageDraw.Draw(o).ellipse((left, up + i, left + 2 * rx, up + i + 2 * ry), fill=c)
    o.alpha_composite(top, (left, up)); o.save(OUT + 'home_ground.png')

ground()
