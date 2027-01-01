"""The pictures of the enemies for the pages before a fight (Logic/Foes.cs, T-267): each body in the colors of his element, as he stands in the fight.
  from the root of the repo:  python3 client/Assets/Game/Quests/Preview~/foes.py
They are the first drawing of our own sheets (Art/Enemies, drawn for T-241), four times as large with hard edges, as the fight shows them, in a square with the feet at its foot.
Nothing is bought, downloaded or painted.
"""
import glob
import os
from PIL import Image
OUT = 'client/Assets/Game/Quests/Resources/Looks/Plain/Pictures/'
WIDE, HIGH, LARGER, RIM = 240, 192, 4, 2  # the cell of EnemyFigures, and a little air, so that no edge is cut when it is drawn smaller
for file in sorted(glob.glob('client/Assets/Art/Enemies/Resources/Enemies/*.png')):
    one = Image.open(file).convert('RGBA').crop((0, 0, WIDE, HIGH))
    one = one.crop(one.getchannel('A').getbbox())
    side = max(one.size) + 2 * RIM
    whole = Image.new('RGBA', (side, side))
    whole.paste(one, ((side - one.width) // 2, side - RIM - one.height))
    whole.resize((side * LARGER, side * LARGER), Image.NEAREST).save(OUT + 'foe_' + os.path.basename(file), optimize=True)
    print(os.path.basename(file), side)
