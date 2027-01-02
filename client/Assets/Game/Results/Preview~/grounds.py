"""The ground behind the two pages after a won fight: the place of that fight (Art/Places, painted by us), laid together as the fight shows it, soft and dimmed, so that words can be read on it.
No picture model, nothing fetched.   python3 -I grounds.py     needs Pillow and numpy.   Makes ground_dusk.png and ground_day.png.
"""
import os

import numpy as np
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
PLACES = os.path.join(HERE, '../../../Art/Places/Resources/Places')
OUT = os.path.join(HERE, '../Resources/Looks/Plain/Pictures')
WIDE, HIGH = 1080, 2340


def laid(place):
    def layer(name, high): # as wide as it has to be for this height, cut in the middle
        p = Image.open(os.path.join(PLACES, f'{place}_{name}.png')).convert('RGBA')
        k = max(high / p.height, WIDE / p.width)
        p = p.resize((round(p.width * k), round(p.height * k)), Image.LANCZOS)
        x = (p.width - WIDE) // 2
        return p.crop((x, 0, x + WIDE, p.height))
    page = Image.new('RGBA', (WIDE, HIGH), (8, 8, 14, 255))
    page.alpha_composite(layer('far', 1700), (0, 0))
    middle, ground = layer('middle', 860), layer('ground', 1120)
    page.alpha_composite(middle, (0, 1320 - middle.height))
    page.alpha_composite(ground.crop((0, 0, WIDE, min(ground.height, HIGH - 1250))), (0, 1250))
    return page.convert('RGB')


def dimmed(page):
    a = np.asarray(page.resize((WIDE // 2, HIGH // 2), Image.LANCZOS).filter(ImageFilter.GaussianBlur(1.6))).astype(float) / 255
    gray = a @ [.2126, .7152, .0722]
    a = gray[..., None] * .22 + a * .78
    down = np.linspace(0, 1, a.shape[0])[:, None, None]
    # Both places equally bright, whatever was painted: lighter behind the hero, darker where the rows and the foot are.
    here = gray.mean(axis=1, keepdims=True)
    here = np.convolve(np.pad(here[:, 0], 120, mode='edge'), np.ones(241) / 241, 'valid')[:, None, None]
    wanted = .36 - .1 * np.clip((down - .5) / .3, 0, 1)
    a = a * np.clip(wanted / here, .3, 1.5)
    return Image.fromarray((a.clip(0, 1) * 255).round().astype('uint8'))


if __name__ == '__main__':
    for place in ('dusk', 'day'): # RGB and no palette: the hand-over and the drop-in take nothing else (tools/handover/files.py)
        dimmed(laid(place)).save(os.path.join(OUT, f'ground_{place}.png'), optimize=True)
