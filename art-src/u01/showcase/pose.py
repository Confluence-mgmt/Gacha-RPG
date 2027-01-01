"""Cuts one pose of Kaeda out of the picture of her three mannequins, the one the person chose the poses from (T-171), so that it can go along as the guide of a painting (T-263).
usage: pose.py <true|super> <target.png>. Then tools/art/jobs/run.sh still, which writes its papers."""
import sys
from pathlib import Path

from PIL import Image

SHEET = Path(__file__).resolve().parents[3] / "tools/art/mannequin/pictures/kaeda.png"

if __name__ == "__main__":
    with Image.open(SHEET) as img:
        side = img.height; left = {"true": 1, "super": 2}[sys.argv[1]] * side
        img.convert("RGB").crop((left, 0, left + side, side)).resize((1024, 1024), Image.LANCZOS).save(sys.argv[2], optimize=True)
