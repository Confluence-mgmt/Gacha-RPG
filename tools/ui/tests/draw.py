"""Draws captures by code, with a layout.json that tells the truth about them. No picture and no font file is needed."""
import hashlib, json
from PIL import Image, ImageDraw, ImageFilter, ImageFont

COLORS = {"night": "#101B26", "enamel": "#1B2C3A", "chalk": "#EEF2EC", "mist": "#A3B6BC", "molten": "#F27A45", "alarm": "#FF6B5E"}
SIZES = {"small": 30, "body": 40, "button": 46, "section": 56, "title": 72, "battle": 150}
CANVAS = {"small": (1080, 1920), "tall": (1080, 2340), "tablet": (1080, 1440)}
SAFE = {"small": [0, 40, 1080, 1880], "tall": [0, 140, 1080, 2100], "tablet": [0, 40, 1080, 1360]}
TOKENS = {"color": {"$type": "color", **{k: {"$value": {"colorSpace": "srgb", "components": [int(v[i:i + 2], 16) / 255 for i in (1, 3, 5)], "hex": v}} for k, v in COLORS.items()},
                    "label": {"$value": "{color.night}"}},
          "size": {"$type": "dimension", **{k: {"$value": {"value": v, "unit": "px"}} for k, v in SIZES.items()}},
          "font": {"$type": "fontFamily", "text": {"$value": ["Test Sans", "sans-serif"]}}}
FONTS = {}


def font(px):
    if px not in FONTS: FONTS[px] = ImageFont.load_default(px)
    return FONTS[px]


def rgb(c): return tuple(int(COLORS.get(c, c)[i:i + 2], 16) for i in (1, 3, 5))


class Shot:
    def __init__(self, size="tall", ground="night", scale=1):
        self.canvas, self.safe, self.scale = CANVAS[size], SAFE[size], scale
        self.pic = Image.new("RGB", tuple(int(v * scale) for v in self.canvas), rgb(ground)); self.bare = self.pic.copy()
        self.elements = []

    def both(self): return self.pic, self.bare
    def px(self, *v): return [n * self.scale for n in v]

    def paint(self, x, y, w, h, color, alpha=1.0, only=None):
        for im in ([only] if only else self.both()):
            b = tuple(int(v) for v in self.px(x, y, x + w, y + h)); b = (max(0, b[0]), max(0, b[1]), min(im.width, b[2]), min(im.height, b[3]))
            if b[2] <= b[0] or b[3] <= b[1]: continue
            part = im.crop(b); im.paste(Image.blend(part, Image.new("RGB", part.size, rgb(color)), alpha), b[:2])

    def add(self, id, kind, rect, **more):
        e = {"id": id, "kind": kind, "rect": list(rect), **more}; self.elements.append(e); return e

    def box(self, id, x, y, w, h, color="enamel", alpha=1.0, kind="box", tap=False, **more):
        self.paint(x, y, w, h, color, alpha)
        if kind != "art" or tap: more = {"hit": [x, y, w, h], **more} if tap else more
        if kind in ("box", "mark"): more = {"color": COLORS[color], "tokens": {"color": f"color.{color}"}, **more}
        return self.add(id, kind, (x, y, w, h), **more)

    def text(self, id, x, y, words, size="body", color="chalk", alpha=1.0, outline=None, clip=None, rect=None, truth=True, eaten=0, **more):
        """alpha: dimmed. outline: (width, color). eaten: so many pixels of it grow into the letters. x, y: where the ink begins"""
        px, lines = SIZES.get(size, size), []
        f, s = font(px * self.scale), self.scale
        for i, row in enumerate(words.split("\n")):
            wide = outline[0] * s if outline else 0
            l, t, r, b = f.getbbox(row)
            at = (x * s - l, (y + i * px * 1.3) * s - t)
            ox, oy = int(at[0] + l) - 20, int(at[1] + t) - 20; at2 = (at[0] - ox, at[1] - oy)
            layer = Image.new("RGBA", (int(r - l) + 60, int(b - t) + 60), (*rgb(outline[1] if outline else color), 0)); d = ImageDraw.Draw(layer)
            if wide: d.text(at2, row, font=f, fill=(*rgb(outline[1]), 255), stroke_width=wide)
            face = Image.new("L", layer.size); ImageDraw.Draw(face).text(at2, row, font=f, fill=255)
            layer.paste(rgb(color) + (255,), mask=face.filter(ImageFilter.MinFilter(2 * eaten + 1))) if eaten else d.text(at2, row, font=f, fill=(*rgb(color), 255))
            look = Image.new("L", layer.size); ImageDraw.Draw(look).text(at2, row, font=f, fill=255); seen = look.point(lambda v: 255 * (v > 90)).getbbox()     # the letters alone
            if truth and seen: lines.append([(seen[0] + ox) / s, (seen[1] + oy) / s, (seen[2] - seen[0]) / s, (seen[3] - seen[1]) / s])
            box = [int(at[0] + l - wide - 2), int(at[1] + t - wide - 2), int(at[0] + r + wide + 3), int(at[1] + b + wide + 3)]
            if clip: c = self.px(clip[0], clip[1], clip[0] + clip[2], clip[1] + clip[3]); box = [max(box[0], int(c[0])), max(box[1], int(c[1])), min(box[2], int(c[2])), min(box[3], int(c[3]))]
            box = [max(0, box[0]), max(0, box[1]), min(self.pic.width, box[2]), min(self.pic.height, box[3])]
            if box[2] <= box[0] or box[3] <= box[1]: continue
            part = layer.crop([box[0] - ox, box[1] - oy, box[2] - ox, box[3] - oy]); mask = part.getchannel("A").point(lambda v: round(v * alpha)); self.pic.paste(part.convert("RGB"), box[:2], mask)
        if rect is None and lines: x1 = max(l[0] + l[2] for l in lines); y1 = lines[-1][1] + lines[-1][3]; rect = [x, y, x1 - x, y1 - y]
        if clip: more["clip"] = list(clip)
        name = size if size in SIZES else "body"
        e = {"text": words, "size": px, "font": "Test Sans", "color": COLORS.get(color, color), "lines": lines,
             "tokens": {"color": f"color.{color}", "size": f"size.{name}", "font": "font.text"}, **more}
        return self.add(id, "text", rect, **e)

    def layout(self): return {"version": 1, "canvas": list(self.canvas), "safe": self.safe, "elements": self.elements}

    def save(self, folder):
        folder.mkdir(parents=True, exist_ok=True)
        self.pic.save(folder / "picture.png", compress_level=1); self.bare.save(folder / "bare.png", compress_level=1)
        write_layout(self, folder)
        return folder


def write_layout(shot, folder):
    d = shot.layout(); d.setdefault("sha256", {n: hashlib.sha256((folder / n).read_bytes()).hexdigest() for n in ("picture.png", "bare.png")})
    (folder / "layout.json").write_text(json.dumps(d))


def photo(s, x, y, w, h, tones, step=40):
    """A restless picture: tiles of several tones"""
    for i in range(0, w, step):
        for j in range(0, h, step): s.paint(x + i, y + j, min(step, w - i), min(step, h - j), tones[(i // step * 7 + j // step * 3) % len(tones)])


def home(size="tall", state="normal", scale=1):
    """A whole screen with everything that has set off false alarms elsewhere"""
    s = Shot(size, scale=scale); w, h = s.canvas; top = s.safe[1]; bottom = top + s.safe[3]
    photo(s, 0, 0, w, h, ["#101B26", "#1B2C3A", "#243848"], 120); s.add("Back", "art", (0, 0, w, h))
    s.box("Figure", 240, top + 200, 600, 700, "mist", kind="art", tap=True)            # large, behind the buttons, can be pressed
    s.box("Top/Plate", -20, 0, w + 40, top + 130, "enamel", kind="art")                # runs under the cutout
    s.box("Top", 20, top, w - 40, 130, "enamel", part="top-bar")
    s.text("Top/Name", 40, top + 15, "Maximiliana of the Far Bell"); s.text("Top/Rank", 40, top + 75, "Rank 214", "small", "mist")
    s.box("Top/Crystals", 730, top + 3, 200, 124, "night", part="currency-chip", tap=True); s.text("Top/Crystals/Count", 750, top + 45, "128 450")
    s.box("Mail", 900, top + 200, 130, 130, "enamel", part="icon-button", tap=True)
    s.box("Mail/Icon", 930, top + 220, 70, 60, "mist"); s.text("Mail/Label", 930, top + 292, "Mail", "small")
    s.box("Mail/New", 990, top + 190, 50, 50, "alarm", kind="mark"); s.text("Mail/New/Count", 1003, top + 202, "3", "small", "night")
    s.box("Bar", 60, top + 200, 500, 60, "night", part="progress-bar"); s.box("Bar/Fill", 60, top + 200, 200, 60, "enamel", kind="art")
    s.text("Bar/Label", 180, top + 212, "3 200 / 5 000")
    s.text("Hit", 300, top + 330, "BROKEN", "battle", outline=(6, "#101B26"))           # over the bright figure
    window = [40, bottom - 760, 1000, 480]                                             # a list that scrolls below its window
    for i in range(4):
        y = bottom - 760 + i * 150; row = f"List/Row {i}"; seen = min(130, bottom - 280 - y)
        s.paint(40, y, 1000, seen, "enamel"); s.add(row, "box", (40, y, 1000, 130), part="list-row", hit=[40, y, 1000, 130], clip=window, scroll="y", color="#1b2c3a", tokens={"color": "color.enamel"})
        s.text(f"{row}/Name", 60, y + 45, "The bell that never rang", clip=window, scroll="y")
        s.paint(880, y + 3, 150, min(124, seen - 3), "night"); s.add(f"{row}/Go", "box", (880, y + 3, 150, 124), hit=[880, y + 3, 150, 124], clip=window, scroll="y", part="second-button", color="#101B26", tokens={"color": "color.night"})
        s.text(f"{row}/Go/Label", 910, y + 45, "Go", clip=window, scroll="y")
    s.box("Play", 340, bottom - 250, 400, 160, "molten", part="main-button", tap=True); s.text("Play/Label", 480, bottom - 190, "Play", "button", "night")
    if state in ("empty", "error", "locked"):                                          # a pop-up: what is behind it is out of play
        s.box("Dim", 0, 0, w, h, "#000000", .7, kind="scrim", tap=True)
        s.box("Say", 100, top + 400, 880, 500, "enamel", part="pop-up")
        s.text("Say/Title", 140, top + 440, {"empty": "Nothing here yet", "error": "No connection", "locked": "Locked"}[state], "title")
        s.text("Say/Why", 140, top + 560, "Clear stage 1-4 first,\nthen the bell can ring.")
        s.box("Say/Ok", 600, top + 730, 330, 130, "molten", part="main-button", tap=True); s.text("Say/Ok/Label", 700, top + 770, "Go there", "button", "night")
    if state == "loading": s.box("Wait", 60, top + 1000 if h > 2000 else top + 150, 400, 40, "enamel", kind="art")
    return s
