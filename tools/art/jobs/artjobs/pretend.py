"""A pretend fal.ai and a pretend PixelLab. They answer like the real ones, cost nothing and never open a connection.

It stands where provider.Transport stands, so a pretend run walks the same way as a paid one: upload, submit, wait,
download, bill. The clip it "makes" is the still itself, moved by code.
"""
import base64
import io
import json
import os
import re
import tempfile
from math import cos, pi, radians, sin
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw

from .models import MODELS
from .provider import LAB, QUEUE, ProviderError

KEY = "pretend-key-that-opens-nothing"
FPS = 24


def draw_still(path, size=512):
    """A stand-in figure on flat green, drawn by code."""
    img = Image.new("RGB", (size, size), (0, 177, 64))
    d, s = ImageDraw.Draw(img), size / 512
    box = lambda *v: [x * s for x in v]
    d.rounded_rectangle(box(216, 200, 300, 340), 20 * s, (150, 60, 50))
    d.ellipse(box(218, 118, 298, 200), (236, 196, 160))
    d.rectangle(box(222, 335, 250, 450), (60, 60, 90))
    d.rectangle(box(268, 335, 296, 450), (60, 60, 90))
    d.line(box(296, 230, 400, 180), (210, 210, 220), int(14 * s))
    path.parent.mkdir(parents=True, exist_ok=True)
    img.save(path)


def _hand(arm, x):
    """Where the hand is, and the way to any point on the blade."""
    way, side = ((-sin(radians(a)), cos(radians(a))) for a in (arm, arm + 25))
    hand = (round(x - 4 + 24 * way[0]), round(170 + 24 * way[1]))
    return hand, lambda far, off=0: (round(hand[0] + far * side[0] - off * side[1]), round(hand[1] + far * side[1] + off * side[0]))


def pixel_ends(arm=40, lean=0, blade=36):
    """The two ends of the blade of pixel_figure."""
    at = _hand(arm, 128 - lean)[1]
    return [list(at(4)), list(at(3 + blade))]


def pixel_figure(arm=40, lean=0, blade=36, step=0):
    """A stand-in figure in true pixels: 256 x 256, clear background, 100 pixels high, facing left, on the ground line 232.

    arm: where the sword arm points in degrees, 0 is down, 90 straight ahead, 180 up. blade: its length in pixels."""
    img = Image.new("RGBA", (256, 256))
    d = ImageDraw.Draw(img)
    ink, skin, dark, hair, coat, fold, light, legs, boot, steel, shine, gold = ((r, g, b, 255) for r, g, b in (
        (32, 24, 36), (236, 190, 150), (196, 140, 110), (150, 44, 40), (62, 72, 128), (44, 50, 94), (92, 106, 170), (84, 74, 78), (66, 42, 34), (176, 186, 200), (226, 232, 240), (222, 176, 70)))
    x = 128 - lean

    def bar(a, b, wide, fill):
        for w, c in ((wide + 2, ink), (wide, fill)):
            d.line((*a, *b), c, w)
            for px, py in (a, b): d.ellipse((px - w // 2, py - w // 2, px + (w - 1) // 2, py + (w - 1) // 2), c)
    for foot, hip in ((112 - step, x - 5), (142, x + 6)):
        bar((hip, 196), (foot + 2, 222), 8, legs)
        d.rectangle((foot - 9, 222, foot + 6, 231), ink); d.rectangle((foot - 8, 223, foot + 5, 230), boot)
    d.polygon(((x - 14, 162), (x + 13, 162), (x + 19, 206), (x - 15, 206)), coat, ink)
    d.polygon(((x + 3, 164), (x + 12, 164), (x + 17, 204), (x + 7, 204)), fold)
    d.rectangle((x - 11, 166, x - 7, 188), light)
    d.rectangle((x - 14, 189, x + 15, 192), gold)
    d.ellipse((x - 17, 133, x + 14, 162), ink); d.ellipse((x - 16, 134, x + 13, 161), skin)
    d.rectangle((x - 4, 158, x + 4, 162), dark)
    d.pieslice((x - 17, 132, x + 16, 162), 185, 60, hair, ink)
    d.rectangle((x - 11, 147, x - 9, 151), ink)
    hand, at = _hand(arm, x)
    d.line((*at(4), *at(4 + blade)), ink, 5); d.line((*at(4), *at(3 + blade)), steel, 3); d.line((*at(6, 1), *at(1 + blade, 1)), shine, 1)
    d.line((*at(4, -5), *at(4, 5)), gold, 3)
    bar((x - 4, 170), hand, 8, light)
    d.ellipse((hand[0] - 4, hand[1] - 4, hand[0] + 4, hand[1] + 4), skin, ink)
    return img


def like_a_model(img, times, screen=(0, 177, 64), seed=1):
    """What a big picture model gives back: the pixels large, a little soft, with a little noise."""
    flat = Image.new("RGB", img.size, screen)
    flat.paste(img, (0, 0), img)
    big = np.asarray(flat.resize((img.width * times, img.height * times), Image.Resampling.NEAREST)).astype(np.float32)
    big = cv2.GaussianBlur(big, (0, 0), 0.7) + np.random.RandomState(seed).normal(0, 2, big.shape).astype(np.float32)
    return Image.fromarray(np.clip(np.round(big), 0, 255).astype(np.uint8))


def _pose_of(words):
    """Pretend jobs say the pose in numbers, such as "the sword arm points at 130 degrees, the body leans 4 back"."""
    found = [re.search(p, words) for p in (r"(-?\d+) degrees", r"leans (\d+) back", r"leans (\d+) ahead")]
    arm, back, ahead = (int(f.group(1)) if f else None for f in found)
    return pixel_figure(40 if arm is None else arm, (ahead or 0) - (back or 0))


def _png(img):
    out = io.BytesIO()
    img.save(out, "PNG", compress_level=1)
    return out.getvalue()


def make_clip(still, seconds):
    with Image.open(io.BytesIO(still)) as img: frame = cv2.cvtColor(np.array(img.convert("RGB")), cv2.COLOR_RGB2BGR)
    height, width = (n - n % 2 for n in frame.shape[:2])
    frame, count = frame[:height, :width], int(seconds * FPS)
    with tempfile.TemporaryDirectory() as folder:
        name = str(Path(folder) / "clip.mp4")
        video = cv2.VideoWriter(name, cv2.VideoWriter_fourcc(*"mp4v"), FPS, (width, height))
        for i in range(count):
            lean = 0.05 * sin(pi * i / (count - 1)) ** 2
            low = height * 0.88
            turn = np.float32([[1, -lean, lean * low], [0, 1, 0]])
            video.write(cv2.warpAffine(frame, turn, (width, height), borderMode=cv2.BORDER_REPLICATE))
        video.release()
        return Path(name).read_bytes()


def make_picture(words, first):
    """A drawn figure. With a reference: that one, turned round, so it is seen that it was used."""
    with tempfile.TemporaryDirectory() as folder:
        path = Path(folder) / "picture.png"
        if first:
            with Image.open(io.BytesIO(first)) as img: img.convert("RGB").transpose(Image.Transpose.FLIP_LEFT_RIGHT).save(path)
        else: draw_still(path, 320 + len(words) % 7)
        return path.read_bytes()


class PretendFal:
    """Has the two doors of provider.Transport, api() and download(), and answers in the shapes of fal.ai's documentation."""

    def __init__(self, bill=None, fail=None, stuck=False, billed_later=False, late=None):
        """fail: refused at the door. late: an HTTP number, the request is taken and its status then answers this."""
        self.bill, self.fail, self.stuck, self.billed_later, self.late = bill, fail, stuck, billed_later, late
        self.uploads, self.jobs, self.sent = {}, {}, []

    def api(self, method, url, key, body=None, content_type="application/json", headers=None, timeout=90):
        if method == "PUT" and url.startswith("https://v3b.fal.media/pretend-upload/"):
            assert key is None, "the key was sent to the file store"
            self.uploads[url.replace("pretend-upload", "files")] = body
            return {}
        assert key == KEY, "a pretend run was given a real key"
        if url == "https://rest.fal.ai/storage/upload/initiate?storage_type=fal-cdn-v3":
            name = f"{len(self.uploads)}-{json.loads(body)['file_name']}"
            return {"upload_url": f"https://v3b.fal.media/pretend-upload/{name}", "file_url": f"https://v3b.fal.media/files/{name}"}
        if method == "POST" and url.startswith(QUEUE):
            fields = json.loads(body)
            self.sent.append({"model": url[len(QUEUE):], **fields})
            if self.fail: raise ProviderError("pretend: refused", code=self.fail, http=400)
            name = f"pretend-{os.urandom(6).hex()}"
            self.jobs[name] = {"model": url[len(QUEUE):], **fields}
            base = f"{QUEUE}pretend/requests/{name}"
            return {"status": "IN_QUEUE", "request_id": name, "status_url": base + "/status", "response_url": base, "cancel_url": base + "/cancel", "queue_position": 0}
        if url.startswith(QUEUE + "pretend/requests/"):
            if url.endswith("/cancel"): return {"status": "OK" if self.stuck else "CANCELLATION_REQUESTED"}
            # 422 comes with the result, as the real one does. Any other number comes with the status.
            if self.late and url.endswith("/status") != (self.late == 422):
                raise ProviderError(f"pretend: HTTP {self.late}", code="invalid_request", http=self.late)
            name = url.split("/requests/")[1].split("/")[0]
            if url.endswith("/status"): return {"status": "IN_PROGRESS" if self.stuck else "COMPLETED", "request_id": name}
            if MODELS[self.jobs[name]["model"]]["kind"] == "still": return {**({"usage": {"cost": 0.07}} if "thinking_level" in self.jobs[name] else {}), "images": [{"url": f"https://v3b.fal.media/files/{name}.png", "content_type": "image/png"}]}
            return {"video": {"url": f"https://v3b.fal.media/files/{name}.mp4", "content_type": "video/mp4"}}
        if url.startswith("https://api.fal.ai/v1/models/billing-events?"):
            asked = url.split("request_id=")[1].split("&")[0]
            if self.billed_later or asked not in self.jobs: return {"billing_events": [], "has_more": False, "next_cursor": None}
            return {"billing_events": [{"request_id": asked, "cost_total": 0.3 if self.bill is None else self.bill, "quantity": 3, "unit": "second"}], "has_more": False, "next_cursor": None}
        raise AssertionError(f"the pretend provider does not know {method} {url}")

    def download(self, url, timeout=300):
        fields = self.jobs[url.rsplit("/", 1)[1].rsplit(".", 1)[0]]
        model = MODELS[fields["model"]]
        if "The only change:" in str(fields.get("prompt")) or "Only the marked part" in str(fields.get("prompt")):
            return _png(like_a_model(_pose_of(fields["prompt"]), 4 if str(fields[model["size"]]).upper() == "1K" else 8))
        if model["kind"] == "still":
            return make_picture(fields["prompt"], self.uploads[fields[model["references"]][0]] if "references" in model else None)
        return make_clip(self.uploads[fields[model["first"]]], float(str(fields["duration"]).rstrip("s")))


class PretendLab:
    """The same for PixelLab. usage: what its answers say they took."""

    def __init__(self, usage=None, fail=None, stuck=False, answer=None):
        self.usage, self.fail, self.stuck, self.answer = usage or {"type": "usd", "usd": 0.041}, fail, stuck, answer
        self.jobs, self.sent = {}, []

    def api(self, method, url, key, body=None, content_type="application/json", headers=None, timeout=90):
        assert key == KEY, "a pretend run was given a real key"
        assert url.startswith(LAB), url
        path = url[len(LAB):]
        if method == "POST":
            fields = json.loads(body)
            self.sent.append({"path": path, **fields})
            if self.fail: raise ProviderError("pretend: refused", code="quota", http=self.fail)
            if path == "estimate-skeleton":
                from .models import JOINTS
                return {"usage": self.usage, "keypoints": [{"label": k, "x": 0.5, "y": round(0.5 + i / 50, 3), "z_index": 0} for i, k in enumerate(JOINTS)]}
            name = f"pretend-{os.urandom(6).hex()}"
            self.jobs[name] = (path, fields)
            return {"background_job_id": name, "status": "processing"}
        name = path.split("/")[1]
        if method == "DELETE": return {"id": name, "status": "failed", "message": "cancelled"}
        if name not in self.jobs: raise ProviderError("pretend: not here", code="invalid_request", http=404)
        if self.stuck: return {"id": name, "status": "processing"}
        return {"id": name, "status": "completed", "usage": self.usage, "last_response": self.answer or self._made(*self.jobs[name])}

    def _made(self, path, fields):
        code = lambda img: {"type": "base64", "base64": base64.b64encode(_png(img)).decode(), "format": "png"}
        if path == "animate-with-skeleton-v3":
            reach = lambda pose: next(p["y"] for p in pose if p["label"] == "LEFT ARM")
            return {"images": [code(pixel_figure(arm=int(180 * (1 - reach(p))))) for p in fields["keypoints"]]}
        return {"image": code(_pose_of(fields.get("description", "")))}

    def download(self, url, timeout=300): raise AssertionError("PixelLab sends its pictures inside the answer")
