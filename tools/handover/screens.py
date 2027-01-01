#!/usr/bin/env python3
"""Fetches the real screens for the style page: Unity draws every page of the game after each merge, and this takes the few we show out of the newest drawing on main.

  python3 tools/handover/screens.py     writes docs/handover/screens. Needs gh, logged in, and Pillow

The drawing is more than a gigabyte, so only the parts of the file with our pictures are read.
"""
import io, json, subprocess, tempfile, urllib.request, zipfile
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "docs/handover/screens"
REPO = "repos/confluence-mgmt/gacha-rpg"
# What it is called here: the page and the glass in the drawing, and for the samples the rows that are not empty.
SCREENS = {
    "home": ("home/tall", None), "team": ("units/tall", None), "fight": ("overlay-ready/tall", None), "big-move": ("impact-arts/tall", None),
    "box": ("shop-buy/tall", None), "stages": ("stages/tall", None), "home-small": ("home/small", None), "home-tablet": ("home/tablet", None),
    "states-main": ("parts-1/tall", (368, 860)), "states-round": ("parts-2/tall", (368, 1680)), "states-second": ("parts-3/tall", (368, 1340)),
    "states-arch-danger": ("parts-4/tall", (368, 1570)), "states-icon": ("parts-5/tall", (368, 1380)), "states-tab": ("parts-6/tall", (368, 1460)), "states-panel": ("parts-7/tall", (368, 1140)),
}


class Far(io.RawIOBase):
    """A file on a server, of which only the parts that somebody reads are fetched."""
    PART = 1 << 20

    def __init__(self, url):
        self.url, self.at, self.parts = url, 0, {}
        self.size = int(self._get(0, 0)[1].split("/")[1])

    def _get(self, first, last):
        with urllib.request.urlopen(urllib.request.Request(self.url, headers={"Range": f"bytes={first}-{last}"}), timeout=60) as r: return r.read(), r.headers["Content-Range"]

    def readable(self): return True
    def seekable(self): return True
    def tell(self): return self.at

    def seek(self, to, whence=0):
        self.at = to + (0, self.at, self.size)[whence]
        return self.at

    def readinto(self, into):
        if self.at >= self.size: return 0
        n = self.at // self.PART
        if n not in self.parts: self.parts[n] = self._get(n * self.PART, min(self.size, (n + 1) * self.PART) - 1)[0]
        got = self.parts[n][self.at - n * self.PART:][:len(into)]
        into[:len(got)] = got
        self.at += len(got)
        return len(got)


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *_): return None


def newest():
    found = json.loads(subprocess.run(["gh", "api", f"{REPO}/actions/artifacts?name=pictures&per_page=30"], check=True, capture_output=True, text=True).stdout)["artifacts"]
    return next(a for a in found if not a["expired"] and a["workflow_run"]["head_branch"] == "main")


def address(artifact):
    """Where the file really lies. The key goes to GitHub only, never on to there."""
    key = subprocess.run(["gh", "auth", "token"], check=True, capture_output=True, text=True).stdout.strip()
    ask = urllib.request.Request(artifact["archive_download_url"], headers={"Authorization": "Bearer " + key})
    try: urllib.request.build_opener(NoRedirect).open(ask, timeout=60)
    except urllib.error.HTTPError as answer:
        if answer.code in (301, 302, 307): return answer.headers["Location"]
        raise
    raise SystemExit("screens: GitHub did not say where the file is")


def main():
    artifact = newest()
    OUT.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(io.BufferedReader(Far(address(artifact)), 1 << 16)) as drawing:
        for name, (page, rows) in SCREENS.items():
            folder, glass = page.split("/")
            picture = Image.open(io.BytesIO(drawing.read(f"{folder}/{glass}-normal/picture.png"))).convert("RGB")
            if rows: picture = picture.crop((0, rows[0], picture.width, rows[1]))
            picture.save(OUT / f"{name}.jpg", quality=90, optimize=True)
            print("screens:", name, *picture.size)
    (OUT / "screens.json").write_text(json.dumps({"about": "Drawn by our own game in Unity (client.yml), fetched by tools/handover/screens.py", "date": artifact["created_at"][:10], "commit": artifact["workflow_run"]["head_sha"],
                                                  "screens": {n: p for n, (p, _) in SCREENS.items()}}, indent=1) + "\n", encoding="utf-8")


if __name__ == "__main__": main()
