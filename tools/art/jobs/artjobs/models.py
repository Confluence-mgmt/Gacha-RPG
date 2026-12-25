"""What each model takes, what it costs, and the body of its request. All from ../models.json."""
import json

from PIL import Image

from . import JOBS, Refused

MODELS = json.loads((JOBS / "models.json").read_text(encoding="utf-8"))["models"]


def of(name, kind):
    model = MODELS.get(name)
    if model and model["kind"] != kind: raise Refused(f"{name} makes a {model['kind']}, this job is for a {kind}")
    return model


def estimate(job, kind):
    """{usd, basis}. usd is None when we do not know the price for sure."""
    model = of(job["model"], kind) or {}
    if kind == "clip":
        usd = model.get("usd_per_second", {}).get(job["resolution"], model.get("usd_per_second", {}).get("*"))
        return {"usd": None if usd is None else round(usd * job["seconds"], 6), "basis": f"{job['seconds']} s x {usd} USD"}
    usd, each = model.get("usd_per_picture", {}).get(job["resolution"]), model.get("usd_per_reference", 0)
    if usd is None: return {"usd": None, "basis": "none"}
    return {"usd": round(usd + each * len(job["references"]), 6), "basis": f"1 picture x {usd} USD" + (f" + {len(job['references'])} references x {each} USD" if each and job["references"] else "")}


def _size(path):
    with Image.open(path) as img: return img.size


def check(job, kind, prompt, pictures, loop=False):
    """What the model would refuse, we refuse first: a refused request can cost money and a try."""
    model = of(job["model"], kind)
    if not model: return  # Without a known price it goes no further anyway.
    longest = model.get("prompt_longest")
    if longest and len(prompt) > longest: raise Refused(f"the prompt has {len(prompt)} signs with the fixed lines, {job['model']} takes {longest}. Make it shorter")
    if kind == "clip":
        if job["seconds"] not in model["seconds"]: raise Refused(f"{job['model']} makes clips of {', '.join(map(str, model['seconds']))} seconds, not {job['seconds']}")
        if model.get("last_needed") and not loop: raise Refused(f"{job['model']} needs a last picture too, so it is only for actions that loop")
    else:
        if pictures and "references" not in model: raise Refused(f"{job['model']} takes no references. Take its edit model")
        if not pictures and "references" in model: raise Refused(f"{job['model']} needs at least one reference. Take its text-to-image model")
        if len(pictures) > model.get("most_references", 0): raise Refused(f"{job['model']} takes {model['most_references']} references at most")
        if job["shape"] != "auto" and job["shape"] not in model.get("shapes", []):
            raise Refused(f"{job['model']} makes these shapes: {', '.join(['auto', *model.get('shapes', [])])}. With auto, say the shape in the prompt")
    small = model.get("picture_smallest", 0)
    for path in pictures:
        if min(_size(path)) < small: raise Refused(f"{path.name} is smaller than {small} pixels on one side, {job['model']} does not take it")


def body(job, kind, prompt, urls, pictures, loop=False):
    """The fields of the request, by the names the model gives them."""
    model = of(job["model"], kind)
    fields = {**model["fixed"], "prompt": prompt}
    if kind == "still":
        fields[model["size"]] = model["sizes"][job["resolution"]]
        if job["shape"] != "auto": fields["aspect_ratio"] = job["shape"]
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
