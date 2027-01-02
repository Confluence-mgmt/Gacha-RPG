"""The sheet of before and after for T-261, at 300, 96 and 48 pixels: what main showed before, out of git, above what the app shows now.
usage: before_after.py <commit before> <picture.jpg>        needs Git LFS"""
import io, subprocess, sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

sys.path.insert(0, str(Path(__file__).parent))
from into_app import ITEMS, ROOT, SIGNS  # noqa: E402
from cut import CARD  # noqa: E402

SHOWN = [("Breach Spear", ITEMS / "item_clapper_spear.png"), ("Storm Glass", ITEMS / "item_storm_glass.png"), ("Warding Seal", ITEMS / "item_warding_bell.png"), ("Cracked Mirror", ITEMS / "item_cracked_mirror.png"), ("Yoke Hammer", ITEMS / "item_yoke_hammer.png"),
         *((n, SIGNS / f"icon_{f}.png") for n, f in (("Smith's Powder", "powder"), ("Smith's Ingot", "ingots"), ("Fire Giant Fragment", "shard_fire"), ("Water Shard", "gem_small_water"), ("Water Prism", "gem_medium_water"), ("Water Heartstone", "gem_large_water"), ("Blade Whetstone", "stone_physical"), ("Vigor Seed", "seed_hp"), ("Great Fury Seed", "seed_atk_king"),
           ("Rope Strand", "rope"), ("Root Acorn", "acorn"), ("Tinker Button", "gear_brass"), ("Forge Nail", "nails"), ("Kite Ribbon", "ribbon"), ("Choir Sheet", "hymn"), ("Raid Core", "core")))]


def before(commit, file):
    data = subprocess.run(["git", "-C", str(ROOT), "show", f"{commit}:{file.relative_to(ROOT).as_posix()}"], capture_output=True, check=True).stdout
    return Image.open(io.BytesIO(data if data[:4] == b"\x89PNG" else subprocess.run(["git", "-C", str(ROOT), "lfs", "smudge"], input=data, capture_output=True, check=True).stdout))


if __name__ == "__main__":
    commit, target = sys.argv[1:]; wide, high, columns = 430, 680, 7; page = Image.new("RGB", (columns * wide, -(-len(SHOWN) // columns) * high), CARD); pen, font = ImageDraw.Draw(page), ImageFont.load_default(24)
    for i, (name, file) in enumerate(SHOWN):
        x, y = i % columns * wide + 10, i // columns * high + 8; pen.text((x, y), name, fill="white", font=font)
        for row, pic in enumerate((before(commit, file), Image.open(file))):
            at = x
            for side in (300, 96): img = pic.convert("RGBA").resize((side, side), Image.LANCZOS); page.paste(img, (at, y + 32 + row * 318), img); at += side + 8
            img = pic.convert("RGBA").resize((48, 48), Image.LANCZOS); page.paste(img, (x + 332, y + 150 + row * 318), img)
    page.save(target, quality=88)
