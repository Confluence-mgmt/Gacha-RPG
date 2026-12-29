# The quiet ground behind lists, growing, results and the shops (T-206), made out of the bright place: soft, about a quarter of its light, with a faint ring.
#   python3 quiet_ground.py      writes ../Resources/Looks/Plain/Pictures/place_quiet.png. Needs numpy and pillow. A new place.png? Run it again.
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
HERE = os.path.dirname(os.path.abspath(__file__))
place = Image.open(os.path.join(HERE, '../../../Art/UiKit/Resources/Looks/Plain/Pictures/place.png')).convert('RGB')
W, H = 720, round(720 * place.height / place.width)
soft = np.asarray(place.resize((W, H), Image.LANCZOS).filter(ImageFilter.GaussianBlur(16)), 'f4')
grey = soft.mean(2, keepdims=True)
soft = .45 * soft + .55 * grey * np.array([.72, .78, 1.75], 'f4')  # gold and stone would turn to mud in the dark: towards the blue of our night
# The bright sky in the middle comes down more than the rest, or a list would lie on a lamp.
high = soft.max(2, keepdims=True) / 255
dark = soft * (1 - .45 * high)
dark *= .25 * np.asarray(place.convert('L'), 'f4').mean() / np.asarray(Image.fromarray(dark.astype('u1')).convert('L'), 'f4').mean()
big = Image.new('L', (W * 2, H * 2), 0); pen = ImageDraw.Draw(big); x, y = W, H * 2 * .47
for r, w, light in ((560, 3, 60), (596, 6, 80), (300, 2, 40)): pen.ellipse((x - r, y - r, x + r, y + r), outline=light, width=w)
for i in range(48):
    a = i * np.pi / 24; c, s = np.cos(a), np.sin(a); r = 584 if i % 4 else 574
    pen.line((x + c * 564, y + s * 564, x + c * r, y + s * r), fill=60, width=3)
ring = np.asarray(big.resize((W, H), Image.LANCZOS).filter(ImageFilter.GaussianBlur(.6)), 'f4')[..., None] / 255
out = dark + ring * np.array([150, 120, 190], 'f4') * .55
Image.fromarray(np.clip(out + np.random.default_rng(206).uniform(-.5, .5, out.shape), 0, 255).round().astype('u1')).save(os.path.join(HERE, '../Resources/Looks/Plain/Pictures/place_quiet.png'), optimize=True)
