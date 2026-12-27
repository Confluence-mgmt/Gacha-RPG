"""Small changes to a finished picture, made so that no seam is left. Every tool takes the picture as floats and gives a new one.

Points are (x, y) in pixels of the picture. Two families: moving what is there (push, swell, stretch), where the push fades to nothing
at the rim, and laying a piece of the same picture somewhere else (clone, quad), where the piece takes on the colour of its new rim.
"""
import numpy as np
from PIL import Image, ImageDraw, ImageFilter


def smooth(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def sample(pic, x, y):
    """The colours of the picture at any points between the pixels (Catmull-Rom, so lines stay sharp)."""
    high, wide = pic.shape[:2]
    x, y = np.clip(x, 0, wide - 1), np.clip(y, 0, high - 1)
    left, top = np.floor(x).astype(int), np.floor(y).astype(int)

    def weights(t):
        return (-.5 * t + t * t - .5 * t ** 3, 1 - 2.5 * t * t + 1.5 * t ** 3, .5 * t + 2 * t * t - 1.5 * t ** 3, -.5 * t * t + .5 * t ** 3)
    out = np.zeros(x.shape + pic.shape[2:])
    across, down = weights(x - left), weights(y - top)
    for j in range(4):
        row = np.clip(top + j - 1, 0, high - 1)
        for i in range(4):
            out += (down[j] * across[i])[..., None] * pic[row, np.clip(left + i - 1, 0, wide - 1)]
    return np.clip(out, 0, 255)


def grid(pic, box=None):
    """The points of the picture inside a box (left, top, right, bottom), and the place of the box."""
    high, wide = pic.shape[:2]
    left, top, right, bottom = box or (0, 0, wide, high)
    left, top, right, bottom = max(0, int(left)), max(0, int(top)), min(wide, int(np.ceil(right))), min(high, int(np.ceil(bottom)))
    y, x = np.mgrid[top:bottom, left:right].astype(float)
    return x, y, (slice(top, bottom), slice(left, right))


def moved(pic, box, where):
    x, y, spot = grid(pic, box)
    from_x, from_y = where(x, y)
    still = (from_x == x) & (from_y == y)
    out = pic.copy()
    out[spot] = np.where(still[..., None], pic[spot], sample(pic, from_x, from_y))
    return out


def push(pic, at, radius, by, core=.45, turn=0):
    """Moves what lies in an ellipse. Its inner part moves whole, towards the rim less and less. turn: of the ellipse, in degrees."""
    a = np.radians(turn)

    def where(x, y):
        u, v = x - at[0], y - at[1]
        far = np.hypot((u * np.cos(a) + v * np.sin(a)) / radius[0], (v * np.cos(a) - u * np.sin(a)) / radius[1])
        much = 1 - smooth((far - core) / (1 - core))
        return x - by[0] * much, y - by[1] * much
    reach = max(radius)
    return moved(pic, (at[0] - reach, at[1] - reach, at[0] + reach + 1, at[1] + reach + 1), where)


def swell(pic, at, inner, outer, scale, flat=1.0):
    """Makes what lies in a circle larger, around "at". What was within "inner" is "scale" times as large; at "outer" nothing moves."""
    rim = inner * scale

    def where(x, y):
        u, v = x - at[0], (y - at[1]) / flat
        far = np.hypot(u, v)
        t = np.clip((far - rim) / (outer - rim), 0, 1)
        back = np.where(far < rim, 1 / scale, (inner + (outer - inner) * t) / np.maximum(far, 1e-6))
        back = np.where(far >= outer, 1, back)
        return at[0] + u * back, at[1] + v * back * flat
    return moved(pic, (at[0] - outer, at[1] - outer * flat, at[0] + outer + 1, at[1] + outer * flat + 1), where)


def stretch(pic, start, end, more, wide, rest, tail, fade=30):
    """Makes the piece between two points longer by "more" pixels. What follows it, "rest" pixels long and "wide" to each side (or
    two widths: to the left and to the right of somebody walking from start to end), is carried along whole; the "tail" behind that is pressed together, so it has to be plain ground."""
    dx, dy = end[0] - start[0], end[1] - start[1]
    long = np.hypot(dx, dy)
    ux, uy = dx / long, dy / long

    def where(x, y):
        along = (x - start[0]) * ux + (y - start[1]) * uy
        across = (y - start[1]) * ux - (x - start[0]) * uy
        to_left, to_right = (wide, wide) if np.isscalar(wide) else wide
        beyond = np.where(across < 0, -across - to_left, across - to_right)
        knots = np.array([0, long + more, long + more + rest, long + more + rest + tail])
        back = np.interp(along, knots, [0, -more, -more, 0], left=0, right=0)
        back = back * (1 - smooth(beyond / fade))
        return x + back * ux, y + back * uy
    ends = [np.array(p) for p in (start, (start[0] + ux * (long + more + rest + tail), start[1] + uy * (long + more + rest + tail)))]
    reach = np.max(wide) + fade
    return moved(pic, (*(np.minimum(*ends) - reach), *(np.maximum(*ends) + reach + 1)), where)


def mask(pic, shape, soft):
    """1 inside the shape, 0 outside, with a soft rim that lies inside the shape."""
    x = [p[0] for p in shape]
    y = [p[1] for p in shape]
    _, _, spot = grid(pic, (min(x) - 2, min(y) - 2, max(x) + 3, max(y) + 3))
    top, left = spot[0].start, spot[1].start
    size = (spot[1].stop - left, spot[0].stop - top)
    drawn = Image.new("L", size)
    ImageDraw.Draw(drawn).polygon([(p[0] - left, p[1] - top) for p in shape], fill=255)
    if soft:
        wide = Image.new("L", (size[0] + 2 * int(soft) + 4, size[1] + 2 * int(soft) + 4))
        wide.paste(drawn, (int(soft) + 2, int(soft) + 2))
        thin = wide.filter(ImageFilter.MinFilter(2 * int(soft) + 1)).filter(ImageFilter.BoxBlur(soft))
        drawn = thin.crop((int(soft) + 2, int(soft) + 2, int(soft) + 2 + size[0], int(soft) + 2 + size[1]))
    return np.asarray(drawn, float) / 255, spot


def even(rim, inside):
    """Fills the inside with the smoothest field that meets the values around it (coarse first, then fine: the usual membrane)."""
    high, wide = inside.shape
    if min(high, wide) > 8:
        small = even_half(rim, inside)
    else:
        known = ~inside
        small = np.broadcast_to(rim[known].mean(axis=0) if known.any() else 0, rim.shape)
    field = np.where(inside[..., None], small, rim)
    for _ in range(60):
        padded = np.pad(field, ((1, 1), (1, 1), (0, 0)), "edge")
        near = (padded[:-2, 1:-1] + padded[2:, 1:-1] + padded[1:-1, :-2] + padded[1:-1, 2:]) / 4
        field = np.where(inside[..., None], near, rim)
    return field


def even_half(rim, inside):
    high, wide = inside.shape
    pad = ((0, high % 2), (0, wide % 2))
    known = np.pad((~inside).astype(float), pad, "edge")
    worth = np.pad(rim * (~inside)[..., None], (*pad, (0, 0)), "edge")

    def halved(a):
        return a[::2, ::2] + a[1::2, ::2] + a[::2, 1::2] + a[1::2, 1::2]
    count, total = halved(known), halved(worth)
    half = even(np.where(count[..., None] > 0, total / np.maximum(count, 1)[..., None], 0), count == 0)
    return np.repeat(np.repeat(half, 2, axis=0), 2, axis=1)[:high, :wide]


def laid(pic, shape, new, spot, soft, blend):
    """Lays the new colours into the shape. blend: the piece is shifted in colour until it meets its new rim."""
    much, _ = mask(pic, shape, soft)
    old = pic[spot]
    if blend:
        inside = mask(pic, shape, 0)[0] > .5
        new = new + even(np.where(inside[..., None], 0, old - new), inside)
    out = pic.copy()
    out[spot] = np.clip(old + (new - old) * much[..., None], 0, 255)
    return out


def clone(pic, shape, source, turn=0, scale=1, flip=False, soft=2, blend=True, plain=None, look=None):
    """Lays another place of the same picture into the shape: the middle of the shape shows the point "source". plain: a point of
    plain ground beside the shape; the piece is made as light as the ground is there. look: another picture to take
    the piece from."""
    look = pic if look is None else look
    _, spot = mask(pic, shape, 0)
    x, y, _ = grid(pic, (spot[1].start, spot[0].start, spot[1].stop, spot[0].stop))
    middle = ((min(p[0] for p in shape) + max(p[0] for p in shape)) / 2, (min(p[1] for p in shape) + max(p[1] for p in shape)) / 2)
    a = np.radians(turn)
    u, v = (x - middle[0]) / scale, (y - middle[1]) / scale
    u, v = u * np.cos(a) + v * np.sin(a), v * np.cos(a) - u * np.sin(a)
    new = sample(look, source[0] + (-u if flip else u), source[1] + v)
    if plain:
        def ground(px, py):
            px, py = int(px), int(py)
            return pic[py - 6:py + 7, px - 6:px + 7].mean(axis=(0, 1))
        new = new + ground(*plain) - ground(plain[0] - middle[0] + source[0], plain[1] - middle[1] + source[1])
    return laid(pic, shape, new, spot, soft, blend)


def quad(pic, source, target, soft=2, blend=False, look=None):
    """Lays the piece between four corners between four other corners (perspective map; corners in the same order)."""
    rows, wanted = [], []
    for (x, y), (u, v) in zip(target, source):
        rows += [[x, y, 1, 0, 0, 0, -u * x, -u * y], [0, 0, 0, x, y, 1, -v * x, -v * y]]
        wanted += [u, v]
    a, b, c, d, e, f, g, h = np.linalg.solve(np.array(rows, float), np.array(wanted, float))
    _, spot = mask(pic, target, 0)
    x, y, _ = grid(pic, (spot[1].start, spot[0].start, spot[1].stop, spot[0].stop))
    under = g * x + h * y + 1
    return laid(pic, target, sample(pic if look is None else look, (a * x + b * y + c) / under, (d * x + e * y + f) / under), spot, soft, blend)


def ink(pic, line, wide=3, colour=(16, 12, 12), thin=False, soft=0):
    """Draws an ink line through the points, round like a drawn one. thin: it ends in points. soft: its rim runs out over about so many pixels."""
    points = np.array([line[0], *line, line[-1]], float)
    path = []
    for a, b, c, d in zip(points, points[1:], points[2:], points[3:]):
        for t in np.linspace(0, 1, 2 + int(4 * np.hypot(*(c - b))), endpoint=False):
            path.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    path = np.array([*path, points[-1]])
    left, top = np.floor(path.min(axis=0)).astype(int) - 4 - int(wide)
    right, bottom = np.ceil(path.max(axis=0)).astype(int) + 5 + int(wide)
    left, top, right, bottom = left - 2 * soft, top - 2 * soft, right + 2 * soft, bottom + 2 * soft
    drawn = Image.new("L", ((right - left) * 8, (bottom - top) * 8))
    pen = ImageDraw.Draw(drawn)
    for i, (x, y) in enumerate(path):
        half = 4 * wide * (np.sin(np.pi * (i + 1) / (len(path) + 1)) ** .5 if thin else 1)
        px, py = (x - left + .5) * 8, (y - top + .5) * 8
        pen.ellipse((px - half, py - half, px + half, py + half), fill=255)
    if soft:
        drawn = drawn.filter(ImageFilter.GaussianBlur(4 * soft))
    much = np.asarray(drawn.resize((right - left, bottom - top), Image.Resampling.BOX), float)[..., None] / 255
    out = pic.copy()
    spot = (slice(top, bottom), slice(left, right))
    out[spot] += (np.array(colour, float) - out[spot]) * much
    return out


def gaze(pic, opening, iris, radius, by, whole=None, ink=1.2, shade=1.0):
    """Moves the iris inside the opening of the eye and paints the white where it was. The lids stay. whole: "right" or "left", the half
    of the iris that is seen, when a corner of the eye hides the other one; the hidden half is mirrored from it. ink: how wide the line
    of the lid is drawn again where the iris had touched it. shade: how bright the new white is against the old."""
    left, top = int(min(p[0] for p in opening)) - 3, int(min(p[1] for p in opening)) - 3
    wide, high = int(max(p[0] for p in opening)) + 4 - left, int(max(p[1] for p in opening)) + 4 - top
    fine, shape = 8, [((px - left + .5) * 8, (py - top + .5) * 8) for px, py in opening]
    drawn, line = Image.new("L", (wide * fine, high * fine)), Image.new("L", (wide * fine, high * fine))
    ImageDraw.Draw(drawn).polygon(shape, fill=255)
    ImageDraw.Draw(line).line([*shape, *shape[:2]], fill=255, width=round(2 * ink * fine), joint="curve")
    open_eye, line = (np.asarray(p.resize((wide, high), Image.Resampling.BOX), float) / 255 for p in (drawn, line))
    x, y, spot = grid(pic, (left, top, left + wide, top + high))
    old = pic[spot]

    def disc(at, more):
        far = np.hypot((x - at[0]) / (radius[0] + more), (y - at[1]) / (radius[1] + more))
        return np.clip((1 - far) * min(radius) + .5, 0, 1)
    was = disc(iris, 2.5)
    white = even(old, (was > 0) | (open_eye < 1) | (line > 0))
    white = white * (1 - (1 - shade) * smooth(was * 2))[..., None]
    dark = np.sort(old.reshape(-1, 3).sum(axis=1))[old.shape[0] * old.shape[1] // 20]
    dark = old.reshape(-1, 3)[np.argmin(np.abs(old.reshape(-1, 3).sum(axis=1) - dark))]
    u, v = x - by[0] - iris[0], y - by[1] - iris[1]
    if whole:
        u = np.abs(u) * (1 if whole == "right" else -1)
    new = white + (sample(pic, iris[0] + u, iris[1] + v) - white) * disc((iris[0] + by[0], iris[1] + by[1]), 0)[..., None]
    new = new + (dark - new) * (line * smooth(was * 2))[..., None]
    out = pic.copy()
    out[spot] += (new - old) * open_eye[..., None]
    return out


def tint(pic, shape, hue, strong=1.0, soft=1, least=.25):
    """Turns the coloured pixels of a shape to one hue (0 to 360). Grey, black and white stay. strong: how coloured, against before."""
    much, spot = mask(pic, shape, soft)
    old = pic[spot] / 255
    top, low = old.max(axis=2), old.min(axis=2)
    colour = np.clip((top - low) / np.maximum(top, 1e-6) * strong, 0, 1)
    sector = (hue / 60 + np.array([5, 3, 1])) % 6
    pure = np.clip(np.minimum(sector, 4 - sector), 0, 1)
    new = 255 * top[..., None] * (1 - colour[..., None] * pure)
    much = much * smooth(((top - low) / np.maximum(top, 1e-6) - least / 2) / (least / 2))
    out = pic.copy()
    out[spot] += (new - pic[spot]) * much[..., None]
    return out


TOOLS = {f.__name__: f for f in (push, swell, stretch, clone, quad, ink, gaze, tint)}


def changed(pic, steps):
    """The picture after a list of steps, each {"tool": name, ...}. With "from_start": true a piece is taken from the picture as it was."""
    start = np.asarray(pic, float)
    out = start.copy()
    for step in steps:
        step = dict(step)
        if step.pop("from_start", False):
            step["look"] = start
        out = TOOLS[step.pop("tool")](out, **step)
    return np.clip(np.rint(out), 0, 255).astype(np.uint8)
