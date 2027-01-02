"""The pages for two blind judges of painted items (T-261). Nothing on them, and no name of a file, says what is new, what is the measure, or what is hoped for.
usage: pages.py <folder of cut.py> <folder for the pages> <number for the order>
a.png: all things with horn and vial among them, large. b1.png, b2.png, b3.png: the same in another order, at 48, 96 and 300, one size on each, so that nobody reads the small one off the large. key.json: for us alone, a judge never gets it.
First judge, a.png: Sort the numbers into groups by the way they are painted; one group is a possible answer. Say what each group looks like. Then the three best and the three weakest, and why. Then faults at the outlines. Then what each number is.
Second judge, b1, then b2, then b3, each answered before the next is opened: What is each number? Which two could be mistaken for each other?"""
import json, random, sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

sys.path.insert(0, str(Path(__file__).parent))
from cut import CARD, ROOT, sheet  # noqa: E402

MEASURE = ROOT / "art-src/units/menu/still/signs_3/level-0-1/generated.png"
ON_IT = "blade staff bow shield potion tome lantern horn ring boots heart armour".split()


def laid(page, one, x, y, side):
    img = Image.fromarray(one, "RGBA"); k = side / max(img.size); img = img.resize((max(1, round(img.width * k)), max(1, round(img.height * k))), Image.LANCZOS)
    page.paste(img, (x + (side - img.width) // 2, y + (side - img.height) // 2), img)


def main(source, target, seed):
    source, target = Path(source), Path(target); target.mkdir(parents=True, exist_ok=True); said = json.loads((ROOT / "art-src/items/words.json").read_text())["things"]
    things = {t: np.asarray(Image.open(source / f"{t}.png").convert("RGBA")) for s in said.values() for t in s if (source / f"{t}.png").exists()}
    old = sheet(np.asarray(Image.open(MEASURE).convert("RGB")).astype("f8"), ON_IT)[1]; things.update({"horn": old["horn"], "vial": old["potion"]})
    dice, font, key = random.Random(int(seed)), ImageFont.load_default(26), {}
    for name in ("a", "b"):
        order = sorted(things); dice.shuffle(order); key[name] = {str(i + 1): t for i, t in enumerate(order)}
        for page_name, side in (("a", 400),) if name == "a" else (("b1", 48), ("b2", 96), ("b3", 300)):
            wide, high = side + 60, side + 60; page = Image.new("RGB", (4 * wide, -(-len(order) // 4) * high), CARD); pen = ImageDraw.Draw(page)
            for i, thing in enumerate(order): x, y = i % 4 * wide + 30, i // 4 * high + 40; pen.text((x - 20, y - 34), str(i + 1), fill=(255, 255, 255), font=font); laid(page, things[thing], x, y, side)
            page.save(target / f"{page_name}.png")
    (target / "key.json").write_text(json.dumps(key, indent=1)); print(len(things), "things")


if __name__ == "__main__": main(*sys.argv[1:])
