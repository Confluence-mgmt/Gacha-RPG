# The console that the buttons at the foot of Home sit in: black iron and gold like the bar with the tabs, higher in the middle, round the large button.
#   python3 console.py      writes ../Resources/Looks/Plain/Pictures/home_console.png. By code alone, no source.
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
