"""A pretend fal.ai. It answers like the real one, costs nothing and never opens a connection.

It stands where provider.Transport stands, so a pretend run walks the same way as a paid one: upload, submit, wait,
download, bill. The clip it "makes" is the still itself, moved by code.
"""
import io
import json
import os
import tempfile
from math import pi, sin
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw

from .models import MODELS
from .provider import QUEUE, ProviderError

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
            if MODELS[self.jobs[name]["model"]]["kind"] == "still": return {"images": [{"url": f"https://v3b.fal.media/files/{name}.png", "content_type": "image/png"}]}
            return {"video": {"url": f"https://v3b.fal.media/files/{name}.mp4", "content_type": "video/mp4"}}
        if url.startswith("https://api.fal.ai/v1/models/billing-events?"):
            asked = url.split("request_id=")[1].split("&")[0]
            if self.billed_later or asked not in self.jobs: return {"billing_events": [], "has_more": False, "next_cursor": None}
            return {"billing_events": [{"request_id": asked, "cost_total": 0.3 if self.bill is None else self.bill, "quantity": 3, "unit": "second"}], "has_more": False, "next_cursor": None}
        raise AssertionError(f"the pretend provider does not know {method} {url}")

    def download(self, url, timeout=300):
        fields = self.jobs[url.rsplit("/", 1)[1].rsplit(".", 1)[0]]
        model = MODELS[fields["model"]]
        if model["kind"] == "still":
            return make_picture(fields["prompt"], self.uploads[fields[model["references"]][0]] if "references" in model else None)
        return make_clip(self.uploads[fields[model["first"]]], float(str(fields["duration"]).rstrip("s")))
