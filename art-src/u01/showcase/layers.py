"""Takes a showcase painting apart into layers that the app can move against each other. Free tools only: OpenCV and NumPy.

usage: layers.py true|super <generated.png> <out folder>
Each layer is as large as the painting, so all lie on one point. Laid on each other they give the painting again.
The outlines below are drawn by eye on the painting at 1932 pixels; GrabCut finds the true edge in a band around them. Fire and hair are parted by color.
What a layer hides on the one behind it is filled softly from its surroundings: good for shifts of about 30 of 2048 pixels, but blade or hand against the figure only about 10.
"""
import sys
from pathlib import Path

import cv2
import numpy as np

SEEN = 1932.
TRUE = {
    "blade": [[(10, 0), (60, 12), (180, 88), (345, 290), (560, 490), (760, 690), (960, 880), (1090, 1005), (1212, 1115), (1262, 1098), (1322, 1148), (1262, 1196), (1250, 1290), (1228, 1335), (1192, 1476), (1092, 1345), (1142, 1322), (1000, 1235), (850, 1105), (700, 965), (545, 815), (420, 670), (300, 525), (180, 385), (85, 235), (35, 130)],
              [(340, 825), (400, 722), (562, 740), (540, 800), (432, 893)], [(72, 940), (110, 936), (215, 1010), (232, 1090), (222, 1134), (120, 1070)], [(48, 428), (118, 425), (202, 500), (195, 535), (70, 490)], [(445, 100), (490, 0), (548, 0), (520, 50), (462, 108)],
              [(655, 1015), (690, 1006), (768, 1050), (740, 1070), (672, 1062)], [(230, 540), (262, 512), (296, 560), (284, 600), (240, 580)], [(486, 372), (575, 410), (575, 465), (505, 425)], [(620, 440), (660, 470), (655, 498), (628, 480)], [(768, 672), (802, 676), (795, 710), (770, 708)], [(668, 556), (708, 570), (700, 596), (672, 580)], [(298, 636), (330, 640), (335, 682), (305, 668)]],
    "figure": [[(960, 640), (985, 500), (1040, 440), (1030, 330), (1080, 210), (1190, 120), (1300, 115), (1420, 180), (1480, 300), (1480, 470), (1500, 560), (1640, 620), (1640, 690), (1780, 575), (1932, 552), (1932, 1850), (1840, 1825), (1770, 1822), (1800, 1760), (1740, 1670), (1580, 1610), (1530, 1622), (1490, 1560), (1560, 1720), (1625, 1932), (1200, 1932), (1110, 1780), (975, 1668), (900, 1660), (740, 1770), (560, 1932), (200, 1932), (330, 1790), (440, 1650), (480, 1590), (330, 1540), (240, 1560), (175, 1715), (105, 1590), (90, 1560), (0, 1720), (0, 1440), (80, 1290), (240, 1200), (400, 1188), (560, 1225), (680, 1240), (700, 1200), (775, 1135), (850, 1095), (930, 1070), (945, 1015), (1005, 960), (1030, 890), (985, 760)]],
    "hair": [(720, 60), (1932, 60), (1932, 560), (1600, 620), (1300, 480), (1010, 520), (960, 660), (720, 660)],
}
SUPER = {
    "hand": [[(590, 905), (640, 890), (752, 935), (765, 980), (700, 1055), (640, 1125), (640, 1215), (690, 1330), (712, 1415), (690, 1438), (650, 1410), (590, 1310), (540, 1345), (480, 1395), (462, 1500), (440, 1590), (418, 1572), (415, 1450), (398, 1400), (385, 1440), (352, 1555), (328, 1565), (320, 1500), (355, 1370), (300, 1400), (250, 1462), (228, 1450), (250, 1370), (320, 1280), (270, 1262), (205, 1330), (172, 1328), (200, 1260), (290, 1205), (400, 1190), (480, 1130), (540, 1030)]],
    "body": [[(905, 380), (930, 290), (880, 230), (1000, 155), (1110, 200), (1165, 330), (1115, 420), (1100, 530), (1150, 545), (1200, 475), (1300, 490), (1370, 400), (1410, 330), (1440, 270), (1290, 215), (1360, 95), (1430, 125), (1405, 215), (1440, 200), (1515, 208), (1520, 225), (1655, 262), (1600, 285), (1515, 260), (1490, 320), (1450, 490), (1340, 590), (1310, 690), (1290, 800), (1330, 930), (1370, 1110), (1290, 1130), (1290, 1200), (1260, 1290), (1300, 1450), (1390, 1640), (1420, 1720), (1495, 1870), (1480, 1905), (1380, 1890), (1300, 1800), (1280, 1700), (1250, 1600), (1170, 1400), (1130, 1290), (1040, 1290), (980, 1310), (1040, 1480), (1068, 1550), (1040, 1590), (960, 1650), (905, 1650), (905, 1620), (960, 1540), (880, 1370), (826, 1290), (840, 1210), (960, 1150), (990, 1010), (1040, 900), (950, 850), (930, 740), (870, 800), (800, 1030), (700, 1110), (480, 1080), (450, 980), (480, 910), (640, 780), (760, 700), (770, 600), (880, 545), (960, 530)],
             [(1660, 1090), (1820, 1110), (1922, 1225), (1880, 1400), (1772, 1582), (1800, 1400), (1720, 1260)]],
    "sky": [(1330, 0), (1932, 0), (1932, 380), (1700, 470), (1500, 650), (1380, 700), (1340, 600), (1460, 480), (1530, 270), (1665, 262), (1600, 225), (1500, 190), (1430, 120)],  # its cracks are bright, yet they are sky
    "ground": 1500,  # below this line fire belongs to the towers
}


def scaled(points, size): return np.round(np.array(points) * (size / SEEN)).astype(np.int32)


def drawn(outlines, size):
    mask = np.zeros((size, size), np.uint8)
    for one in outlines: cv2.fillPoly(mask, [scaled(one, size)], 255)
    return mask


def edge(pic, mask, band):
    """The true edge within a band around an outline drawn by eye, with a soft border."""
    small = lambda a, how: cv2.resize(a, (1024, 1024), interpolation=how)
    round_ = lambda r: cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * r + 1, 2 * r + 1))
    half = small(mask, cv2.INTER_NEAREST); marks = np.full(half.shape, cv2.GC_BGD, np.uint8)
    marks[cv2.dilate(half, round_(band)) > 0] = cv2.GC_PR_BGD; marks[half > 0] = cv2.GC_PR_FGD; marks[cv2.erode(half, round_(band)) > 0] = cv2.GC_FGD
    cv2.grabCut(small(pic, cv2.INTER_AREA), marks, None, np.zeros((1, 65)), np.zeros((1, 65)), 4, cv2.GC_INIT_WITH_MASK)
    found = np.where((marks == cv2.GC_FGD) | (marks == cv2.GC_PR_FGD), 255, 0).astype(np.uint8)
    found = cv2.morphologyEx(cv2.morphologyEx(found, cv2.MORPH_OPEN, round_(2)), cv2.MORPH_CLOSE, round_(3))
    large = cv2.GaussianBlur(cv2.resize(found, mask.shape[::-1], interpolation=cv2.INTER_CUBIC), (0, 0), 1.6)
    return np.clip((large / 255. - .25) / .5, 0, 1)


def fire(pic):
    """How much of a pixel is fire or red hair: far more red than blue, or very bright."""
    b, g, r = [pic[..., i].astype(float) for i in range(3)]
    return np.clip((np.maximum(r - b, r - 165) - 26) / 60, 0, 1)


def fill(pic, gone, margin):
    """The picture without what is gone: near holes from near, large ones from far. margin: so many pixels beside it are not trusted either, for the glow."""
    keep = (gone < .02).astype(np.float32); keep = cv2.erode(keep, np.ones((margin, margin))); out, done = pic.astype(np.float32) * keep[..., None], keep.copy()
    lit, size = pic.astype(np.float32) * keep[..., None], pic.shape[:2]
    for sigma in (3, 8, 20, 50, 120, 300):
        by = max(1, sigma // 6); less = lambda a: cv2.resize(a, (size[1] // by, size[0] // by), interpolation=cv2.INTER_AREA)  # wide blurs on a small copy
        wide = lambda a: cv2.resize(cv2.GaussianBlur(less(a), (0, 0), sigma / by), size[::-1], interpolation=cv2.INTER_LINEAR)
        weight = wide(keep); soft = wide(lit) / np.maximum(weight, 1e-6)[..., None]
        part = np.clip(weight * 3, 0, 1) * (1 - done); out += soft * part[..., None]; done += part
    return out / np.maximum(done, 1e-6)[..., None]


def layer(pic, alpha, behind, glow=0, but=0.):
    """The color a layer needs so that it gives the painting again over what lies behind it. glow: so far around it its light belongs to it too, but not where `but` is."""
    if glow:
        light = np.clip((pic - behind) / np.maximum(255. - behind, 1), 0, 1).max(-1); near = cv2.GaussianBlur(wider(alpha, glow), (0, 0), glow / 6)
        alpha = np.maximum(alpha, light * near * (1 - but))
    a = alpha[..., None]; color = np.where(a > .004, (pic - (1 - a) * behind) / np.maximum(a, .004), pic)
    color = color * cv2.dilate((alpha > .002).astype(np.uint8), np.ones((17, 17)))[..., None]  # nothing hidden far from what is seen: a third of the file
    return np.dstack([np.clip(color, 0, 255), alpha * 255]).round().astype(np.uint8)


def wider(mask, by): return cv2.dilate((mask > .5).astype(np.uint8), np.ones((by, by))).astype(float)


def over(top, below):
    a = top[..., 3:].astype(float) / 255; return top[..., :3] * a + below * (1 - a)


def true(pic):
    size = pic.shape[0]; blade = edge(pic, drawn(TRUE["blade"], size), 9)
    body = edge(pic, drawn(TRUE["figure"], size), 14)
    hair = fire(pic) * (cv2.GaussianBlur(drawn([TRUE["hair"]], size), (0, 0), 6) / 255.)
    figure = np.maximum(body, hair)
    back = fill(pic, np.maximum.reduce([figure, blade, fire(pic)]), 35)
    under = fill(pic, blade, 7)  # what the blade hides: coat and fire
    hole = cv2.GaussianBlur((blade > .02).astype(np.float32), (0, 0), 2)[..., None]; without = pic * (1 - hole) + under * hole
    hers = np.maximum(wider(body, 21), cv2.GaussianBlur(drawn([TRUE["hair"]], size), (0, 0), 6) / 255.)
    burning = layer(without, fire(without) * (1 - hers), back, 91, hers); below = over(burning, back)
    she = layer(without, figure, below, 91); below = over(she, below)
    return [("back", back), ("fire", burning), ("figure", she), ("blade", layer(pic, blade, below))]


def super_(pic):
    size = pic.shape[0]; hand = edge(pic, drawn(SUPER["hand"], size), 8) * np.clip((cv2.GaussianBlur(pic[..., 2], (0, 0), 1.5).astype(float) - 60) / 45, 0, 1); body = edge(pic, drawn(SUPER["body"], size), 12)
    flame = fire(pic); sky = cv2.GaussianBlur(drawn([SUPER["sky"]], size), (0, 0), 3) / 255.
    line = int(SUPER["ground"] * size / SEEN); low = np.clip((np.arange(size) - line) / 40., 0, 1)[:, None]
    near = wider(body, 25)
    flame = flame * (1 - sky * (1 - near)) * (1 - low * (1 - near)) * (1 - wider(hand, 41) * (body < .5)); figure = np.maximum(body, flame)
    back = fill(pic, np.maximum(figure, hand), 35); under = fill(pic, hand, 7)
    hole = cv2.GaussianBlur((hand > .02).astype(np.float32), (0, 0), 2)[..., None]; without = pic * (1 - hole) + under * hole
    she = layer(without, figure * (1 - (hand > .5) * (body < .5)), back, 91); below = over(she, back)
    return [("back", back), ("figure", she), ("hand", layer(pic, hand, below))]


if __name__ == "__main__":
    which, source, out = sys.argv[1], sys.argv[2], Path(sys.argv[3]); out.mkdir(parents=True, exist_ok=True)
    painting = cv2.imread(source).astype(np.uint8); whole = None
    for name, picture in {"true": true, "super": super_}[which](painting):
        cv2.imwrite(str(out / f"{name}.png"), np.clip(picture, 0, 255).round().astype(np.uint8))
        whole = picture.astype(float) if whole is None else over(picture, whole)
    off = np.abs(whole - painting).max(-1); print(f"{which}: laid together, {(off > 12).mean() * 100:.2f}% of the pixels differ by more than 12 of 255")
