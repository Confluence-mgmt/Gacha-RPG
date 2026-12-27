"""The three steps side by side, large above and as on a phone (430 wide) below. No names: a stranger must know the strongest without them.
usage: sheet.py <arts cut out> <true arts> <super arts> <out.png>"""
import sys

import numpy as np
from PIL import Image

BIG, PHONE, GAP = 1200, 430, 40


def band():
    """A dark fight and a slanted band of light, as code will draw it in the app."""
    y, x = np.mgrid[0:2048, 0:2048] / 2048.
    across = y + .10 * x
    inside = np.clip((across - .30) / .004, 0, 1) * np.clip((.90 - across) / .004, 0, 1)
    dice, tone = np.random.default_rng(5), .30 + .55 * np.exp(-((across - .6) / .16) ** 2)
    for _ in range(46):  # streaks of light, each with a head and a long tail
        at, start, long, thick = .31 + .58 * dice.random(), dice.random() * 1.3 - .3, .3 + dice.random() * .8, .0008 + .004 * dice.random() ** 2
        tone += .75 * np.exp(-((across - at) / thick) ** 2) * np.clip((x - start) / long, 0, 1) * (x < start + long)
    edge = np.exp(-((across - .30) / .006) ** 2) + np.exp(-((across - .90) / .006) ** 2)
    tone = np.clip(tone + edge, 0, 1.25)
    light = np.stack([np.clip(120 + 200 * tone, 0, 255), np.clip(12 + 190 * tone ** 1.5, 0, 245), np.clip(8 + 130 * tone ** 2.6, 0, 200)], -1)
    dark = np.stack([26 + 14 * y, 22 + 10 * y, 36 + 16 * y], -1)
    return Image.fromarray((dark * (1 - inside[..., None]) + light * inside[..., None]).astype(np.uint8))


if __name__ == "__main__":
    arts = band(); she = Image.open(sys.argv[1]).convert("RGBA").resize((2048, 2048), Image.LANCZOS); arts.paste(she, (0, 0), she)
    three = [arts] + [Image.open(p).convert("RGB") for p in sys.argv[2:4]]
    out = Image.new("RGB", (3 * BIG + 4 * GAP, BIG + PHONE + 3 * GAP), (18, 17, 22))
    for i, picture in enumerate(three):
        left = GAP + i * (BIG + GAP)
        out.paste(picture.resize((BIG, BIG), Image.LANCZOS), (left, GAP)); out.paste(picture.resize((PHONE, PHONE), Image.LANCZOS), (left + (BIG - PHONE) // 2, BIG + 2 * GAP))
        if len(sys.argv) > 5: picture.resize((1000, 1000), Image.LANCZOS).save(f"{sys.argv[5]}{'cab'[i]}.png")
    out.save(sys.argv[4])
