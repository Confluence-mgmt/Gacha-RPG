# The heads of the portraits, close up, for rows where a face is small (ruling R77), and the frame that every metal can tint.
#   python3 heads.py          reads and writes Resources/Looks/Plain/Pictures. Needs pillow. No model, nothing new: only cuts of our own pictures
# look.py puts the middle of each head at 49 of 100 from the top and makes it 34 high, so one cut fits all. Run this after it.
import os
from PIL import Image, ImageDraw
P = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../Resources/Looks/Plain/Pictures/')
SHARE, SIZE, CORNER = .5, 320, .11  # half of the picture; the corners are cut, so that they stay inside the frame
for n in ('', '2', '3', '4', '5'):
    im = Image.open(P + 'face' + n + '.png').convert('RGB')
    s = im.width
    im = im.crop([round(s * v) for v in (.5 - SHARE / 2, .49 - SHARE / 2, .5 + SHARE / 2, .49 + SHARE / 2)]).resize((SIZE, SIZE), Image.LANCZOS)
    big, c = SIZE * 4, SIZE * 4 * CORNER
    mask = Image.new('L', (big, big))
    ImageDraw.Draw(mask).polygon([(c, 0), (big - c, 0), (big, c), (big, big - c), (big - c, big), (c, big), (0, big - c), (0, c)], fill=255)
    im.putalpha(mask.resize((SIZE, SIZE), Image.LANCZOS))
    im.save(P + 'head' + n + '.png')
# The frame of what is chosen is painted in gold, and gold stays gold under any tint. Its light alone, stretched to white, takes every color.
im = Image.open(P + 'edge_chosen.png').convert('RGBA')
light = im.convert('L').point(lambda v: min(255, round(v * 1.12)))
Image.merge('RGBA', (light, light, light, im.getchannel('A'))).save(P + 'edge_metal.png')
