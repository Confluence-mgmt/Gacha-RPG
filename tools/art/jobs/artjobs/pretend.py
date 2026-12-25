"""A pretend fal.ai. It answers like the real one, costs nothing and never opens a connection.

It speaks to the unchanged Forge code, so a pretend run walks the same way as a paid one: upload, submit, wait, download,
bill. The clip it "makes" is the still itself, moved by code.
"""
import io
import json
import os
import tempfile
from contextlib import contextmanager
from math import pi, sin
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw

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


@contextmanager
def only_the_pretend_key():
    """A pretend run must never see a real key, also when one is set on this machine."""
    before = os.environ.get("FAL_KEY")
    os.environ["FAL_KEY"] = KEY
    try: yield
    finally:
        if before is None: os.environ.pop("FAL_KEY", None)
        else: os.environ["FAL_KEY"] = before


class PretendFal:
    """Has the two doors of the Forge's Transport: api() and download()."""

    def __init__(self, bill=None, fail=None, stuck=False, billed_later=False, late=None):
        """fail: refused at the door. late: an HTTP number, the request is taken and its status then answers this."""
        self.bill, self.fail, self.stuck, self.billed_later, self.late = bill, fail, stuck, billed_later, late
        self.uploads, self.jobs, self.sent = {}, {}, []

    def api(self, method, url, key, body=None, content_type="application/json", timeout=90, meta=None):
        from media_providers import MediaError
        assert key in (KEY, "pretend-upload-token"), "a pretend run was given a real key"
        if url.startswith("https://rest.fal.ai/storage/auth/token"): return {"token": "pretend-upload-token", "token_type": "Bearer"}
        if url == "https://v3.fal.media/files/upload":
            self.uploads[f"https://v3.fal.media/pretend/{len(self.uploads)}.png"] = body
            return {"access_url": list(self.uploads)[-1]}
        if method == "POST" and url.startswith("https://queue.fal.run/"):
            fields = json.loads(body)
            self.sent.append({"model": url[len("https://queue.fal.run/"):], **fields})
            if self.fail: raise MediaError("pretend: refused", code=self.fail, sent=True, provider={"httpStatus": 400})
            name = f"pretend-{os.urandom(6).hex()}"
            self.jobs[name] = fields
            base = f"https://queue.fal.run/pretend/requests/{name}"
            return {"request_id": name, "status_url": base + "/status", "response_url": base}
        if url.startswith("https://queue.fal.run/pretend/requests/"):
            # 422 comes with the result, as the real one does. Any other number comes with the status.
            if self.late and url.endswith("/status") != (self.late == 422):
                raise MediaError(f"pretend: HTTP {self.late}", code="invalid_request", sent=True, provider={"httpStatus": self.late})
            if url.endswith("/status"): return {"status": "IN_PROGRESS" if self.stuck else "COMPLETED"}
            return {"video": {"url": f"https://v3.fal.media/pretend/{url.rsplit('/', 1)[1]}.mp4"}}
        if url.startswith("https://api.fal.ai/v1/models/billing-events?"):
            asked = url.split("request_id=")[1].split("&")[0]
            if self.billed_later or asked not in self.jobs: return {"billing_events": [], "has_more": False}
            return {"billing_events": [{"request_id": asked, "cost_total": 0.3 if self.bill is None else self.bill, "quantity": 3, "unit": "second"}], "has_more": False}
        raise AssertionError(f"the pretend provider does not know {method} {url}")

    def download(self, url, timeout=90, auth=None):
        fields = self.jobs[url.rsplit("/", 1)[1][:-4]]
        first = next(v for v in fields.values() if isinstance(v, str) and v in self.uploads)
        seconds = float(str(fields.get("duration", 3)).rstrip("s"))
        return make_clip(self.uploads[first], seconds)
