"""What each model takes, what it costs, and the body of its request. All from ../models.json."""
import io
import json

import numpy as np
from PIL import Image, ImageDraw

from . import JOBS, SETTINGS, Refused

MODELS = json.loads((JOBS / "models.json").read_text(encoding="utf-8"))["models"]
PICTURES = SETTINGS["pictures"]
# Refusals before the provider took the request (no request number) that say nothing about the action, such as a wrong key.
NOT_A_TRY = {"auth", "quota", "rate_limit", "entitlement", "invalid_request", "not_sent", "no_key"}


def seller(name): return "PixelLab" if name.startswith("pixellab/") else "fal.ai"


def of(name, kind):
    model = MODELS.get(name)
    # A model that edits a picture makes poses too, and repairs when it takes a mask.
    fits = lambda m: m["kind"] == kind or m["kind"] == "still" and (kind == "pose" or kind == "repair" and "mask" in m)
    if model and not fits(model): raise Refused(f"{name} makes a {model['kind']}, this job is for a {kind}")
    return model


def estimate(job, kind, prompt="", pictures=()):
    """{usd, basis}. usd is what we hold: the price, or the highest it can be. None when we do not know it for sure."""
    model = of(job["model"], kind) or {}
    if kind == "clip":
        usd = model.get("usd_per_second", {}).get(job["resolution"], model.get("usd_per_second", {}).get("*"))
        return {"usd": None if usd is None else round(usd * job["seconds"], 6), "basis": f"{job['seconds']} s x {usd} USD"}
    if "usd_per_million" in model: return _tokens(job, model, prompt, len(pictures) + ("boxes" in job))  # A mask is a picture too.
    if "path" in model: return _example_price(job, model, pictures)
    usd, each, count = model.get("usd_per_picture", {}).get(job["resolution"]), model.get("usd_per_reference", 0), len(pictures or job.get("references", ()))
    if usd is None: return {"usd": None, "basis": "none"}
    return {"usd": round(usd + each * count, 6), "basis": f"1 picture x {usd} USD" + (f" + {count} references x {each} USD" if each and count else "")}


def _tokens(job, model, prompt, count):
    """The most one request can cost. A token is at least one byte of text, so the bytes of the prompt are its highest number."""
    price, most = model["usd_per_million"], model["tokens_most"]
    out = most["image_out"].get(job["resolution"])
    if out is None: return {"usd": None, "basis": "none"}
    used = {"text_in": len(prompt.encode()), "image_in": most["image_in"] * count, "text_out": most["text_out"], "image_out": out}
    return {"usd": round(sum(price[k] * n for k, n in used.items()) / 1e6 + 0.0001, 4), "basis": "at most " + ", ".join(f"{n} tokens {k}" for k, n in used.items())}


def _example_price(job, model, pictures):
    """Their page shows examples and says that charges vary. The next larger example counts, several times over."""
    table = model["usd_per_picture"]
    size = len(job["joints"]["poses"]) if model.get("by_frames") else max(map(max, map(_size, pictures)), default=0)
    usd = table.get("*") or next((table[k] for k in sorted(table, key=int) if size <= int(k)), None)
    return {"usd": None, "basis": "none"} if usd is None else {"usd": round(usd * model["hold_times"], 6), "basis": f"about {usd} USD, held {model['hold_times']} times"}


def _size(path):
    with Image.open(path) as img: return img.size


def check(job, kind, prompt, pictures, loop=False):
    """What the model would refuse, we refuse first: a refused request can cost money and a try."""
    model = of(job["model"], kind)
    if not model: return  # Without a known price it goes no further anyway.
    for what, dear in model.get("priced_at", {}).items():
        if model["fixed"].get(what) != dear: raise Refused(f"models.json: the price of {job['model']} is for {what} {dear}, but {model['fixed'].get(what)} would be sent")
    longest = model.get("prompt_longest")
    if longest and len(prompt) > longest: raise Refused(f"the prompt has {len(prompt)} signs with the fixed lines, {job['model']} takes {longest}. Make it shorter")
    if "path" in model: return _check_lab(job, kind, model, pictures)
    if kind == "clip":
        if job["seconds"] not in model["seconds"]: raise Refused(f"{job['model']} makes clips of {', '.join(map(str, model['seconds']))} seconds, not {job['seconds']}")
        if model.get("last_needed") and not loop: raise Refused(f"{job['model']} needs a last picture too, so it is only for actions that loop")
    else:
        if pictures and "references" not in model: raise Refused(f"{job['model']} takes no references. Take its edit model")
        if not pictures and "references" in model: raise Refused(f"{job['model']} needs at least one reference. Take its text-to-image model")
        if len(pictures) > model.get("most_references", 0): raise Refused(f"{job['model']} takes {model['most_references']} references at most")
        if job.get("shape", "auto") != "auto" and job["shape"] not in model.get("shapes", []):
            raise Refused(f"{job['model']} makes these shapes: {', '.join(['auto', *model.get('shapes', [])])}. With auto, say the shape in the prompt")
        if model.get("square") and pictures and _size(pictures[0])[0] != _size(pictures[0])[1]:
            raise Refused(f"{pictures[0].name} is not square, and we know the price of {job['model']} only for square pictures. Give it a wider border first")
        if "joints" in job: raise Refused(f"{job['model']} takes no joints. Say the pose in words")
    small = model.get("picture_smallest", 0)
    for path in pictures:
        if min(_size(path)) < small and not _grows(kind, path):  # A small one is enlarged on its way.
            raise Refused(f"{path.name} is smaller than {small} pixels on one side, {job['model']} does not take it")


def _check_lab(job, kind, model, pictures):
    low, high, step = model["sides"]
    for path in pictures[:1]:
        if any(not low <= n <= high or n % step for n in _size(path)):
            raise Refused(f"{path.name} is {' x '.join(map(str, _size(path)))}, {job['model']} takes sides from {low} to {high}{f' that divide by {step}' if step > 1 else ''}. Bring a large still to its pixels first: tools/art/post/run.sh grid")
    if kind == "pose" and job.get("guide"): raise Refused(f"{job['model']} takes no guide. Say the pose in words, or send joints")
    if not model.get("by_frames"):
        if "joints" in job or "looks" in job: raise Refused(f"{job['model']} takes no joints. For poses by skeleton: pixellab/animate-with-skeleton-v3")
        return
    if "joints" not in job or "looks" not in job:
        raise Refused(f"{job['model']} needs joints (first, poses) and looks: what the figure looks like, in a few words. A kind \"joints\" job finds the first")
    _skeletons(job["joints"])


JOINTS = ("NOSE", "NECK", "RIGHT SHOULDER", "RIGHT ELBOW", "RIGHT ARM", "LEFT SHOULDER", "LEFT ELBOW", "LEFT ARM", "RIGHT HIP", "RIGHT KNEE", "RIGHT LEG",
          "LEFT HIP", "LEFT KNEE", "LEFT LEG", "RIGHT EYE", "LEFT EYE", "RIGHT EAR", "LEFT EAR")


def _skeletons(joints):
    """(skeleton of the still, one for each pose) as PixelLab wants them. A pose names only the joints that move away from the first."""
    first, poses = joints.get("first"), joints.get("poses")
    point = lambda v: isinstance(v, list) and len(v) == 2 and all(type(n) in (int, float) and 0 <= n <= 1 for n in v)
    if set(joints) != {"first", "poses"} or not isinstance(first, dict) or set(first) != set(JOINTS): raise Refused(f"joints: \"first\" names exactly these: {', '.join(JOINTS)}")
    if not isinstance(poses, list) or not 3 <= len(poses) <= 15 or any(not isinstance(p, dict) or set(p) - set(JOINTS) for p in poses): raise Refused("joints: \"poses\" is a list of 3 to 15 poses, each names the joints that move")
    if not all(map(point, [*first.values(), *(v for p in poses for v in p.values())])): raise Refused("joints: every joint is [x, y], each from 0 to 1, counted from the top left of the picture")
    whole = lambda pose: [{"label": k, "x": pose[k][0], "y": pose[k][1]} for k in JOINTS]
    return whole(first), [whole({**first, **p}) for p in poses]


def _png(img):
    out = io.BytesIO()
    img.save(out, "PNG")
    return out.getvalue()


def _mask(size, boxes, times=1):
    """White is painted anew, black stays. Both sellers say so."""
    mask = Image.new("RGB", [n * times for n in size])
    for x, y, w, h in boxes: ImageDraw.Draw(mask).rectangle((x * times, y * times, (x + w) * times - 1, (y + h) * times - 1), fill=(255, 255, 255))
    return _png(mask)


def _grows(kind, picture):
    """Is this a picture in true pixels, which a big model must see enlarged? For a clip only the finished pixel still: small and with a clear background."""
    with Image.open(picture) as img:
        if max(img.size) > PICTURES["small"]: return False
        return kind in ("pose", "repair") or kind == "clip" and img.mode == "RGBA" and img.getchannel("A").getextrema()[0] == 0


def views(job, kind, sent):
    """What leaves this machine: a list of (bytes, type, what we did to it) for the recorded pictures in `sent`."""
    out, model = [], of(job["model"], kind)
    lab, times = "path" in model, 1
    for i, (path, data) in enumerate(sent):
        with Image.open(io.BytesIO(data)) as img:
            mime, size = Image.MIME[img.format], img.size
            if lab and mime != "image/png": data, mime = _png(img.convert("RGBA")), "image/png"
            if not lab and _grows(kind, io.BytesIO(data)):
                many = max(1, PICTURES["sides"].get(job.get("resolution"), 1024) // max(size))
                big, screen = _enlarge(img, many)
                out.append((big, "image/png", {"enlarged": many, **({"screen": screen} if screen else {})}))
                if i == 0: times = many
            else: out.append((data, mime, {}))
        if kind == "pixels": break  # The second picture only lends its colors.
    if kind == "repair": out.append((_mask(size, job["boxes"], times), "image/png", {"mask": job["boxes"]}))
    return out


def _enlarge(img, times):
    whole = np.array(img.convert("RGBA"))
    solid, screen = whole[..., 3] >= 128, None
    if not solid.all():
        worn = whole[solid][:, :3].astype(int)
        if not len(worn): raise Refused("there is nothing in the picture")
        screen = max(PICTURES["screens"], key=lambda c: np.abs(worn - c).sum(axis=1).min())
        whole[~solid, :3] = screen
    return _png(Image.fromarray(whole[..., :3]).resize((img.width * times, img.height * times), Image.Resampling.NEAREST)), "#%02x%02x%02x" % tuple(screen) if screen else None


def _colors(path):
    """The colors of a pixel still, for a fixed palette."""
    with Image.open(path) as img: whole = np.array(img.convert("RGBA"))
    found = np.unique(whole[whole[..., 3] >= 128][:, :3], axis=0)
    if not 2 <= len(found) <= 256: raise Refused(f"{path.name} has {len(found)} colors, a palette has 2 to 256. Bring it to its pixels first: tools/art/post/run.sh grid")
    return ["#%02x%02x%02x" % tuple(c) for c in found]


def address(job, kind):
    """Where the request goes: the name of the model at fal.ai, a path at PixelLab."""
    model = of(job["model"], kind)
    return model.get("path", job["model"])


def body(job, kind, prompt, urls, pictures, loop=False):
    """The fields of the request, by the names the model gives them."""
    model = of(job["model"], kind)
    if "path" in model: return _lab_body(job, kind, model["path"], prompt, urls, pictures)
    fields = {**model["fixed"], "prompt": prompt}
    if kind != "clip":
        fields[model["size"]] = model["sizes"][job["resolution"]]
        if job.get("shape", "auto") != "auto": fields["aspect_ratio"] = job["shape"]
        if kind == "repair": fields[model["mask"]] = urls[-1]; urls = urls[:-1]
        if urls: fields[model["references"]] = urls
        return fields
    n = job["seconds"]
    fields["duration"] = {"text": str(n), "text_s": f"{n}s"}.get(model.get("seconds_as"), n)
    fields[model["first"]] = urls[0]
    if loop: fields[model["last"]] = urls[0]
    if "*" not in model["usd_per_second"]: fields["resolution"] = model.get("resolutions", {}).get(job["resolution"], job["resolution"])
    if "shapes" in model:
        width, height = _size(pictures[0])
        ratio = lambda shape: int(shape.split(":")[0]) / int(shape.split(":")[1])
        fields["aspect_ratio"] = min(model["shapes"], key=lambda s: max(ratio(s) * height / width, width / height / ratio(s)))
    return fields


def _lab_body(job, kind, path, prompt, urls, pictures):
    with Image.open(pictures[0]) as img: clear, (width, height) = np.array(img.convert("RGBA"))[..., 3].min() < 128, img.size
    if path == "estimate-skeleton": return {"image": urls[0]}
    if path == "image-to-pixelart-pro-flash": return {"image": urls[0], "target_palette": {"colors": _colors(pictures[1])}}
    if path == "edit-image-pro-flash": return {"image": urls[0], "method": "text", "description": prompt, "no_background": bool(clear), "use_color_palette_correction": True}
    if path == "inpaint-image-pro-flash": return {"image": urls[0], "mask_image": urls[-1], "description": prompt, "no_background": bool(clear), "output_method": "Modify current layer"}
    if path == "inpaint-v3":
        sized = lambda image: {"image": image, "size": {"width": width, "height": height}}
        return {"inpainting_image": sized(urls[0]), "mask_image": sized(urls[-1]), "description": prompt, "no_background": bool(clear), "crop_to_mask": True}
    if path == "animate-with-skeleton-v3":
        first, poses = _skeletons(job["joints"])
        return {"description": job["looks"], "action": job["change"], "direction": "west", "view": "side", "first_frame": urls[0], "first_frame_keypoints": first, "keypoints": poses, "no_background": bool(clear)}
    raise Refused(f"we have no form for {path}")
