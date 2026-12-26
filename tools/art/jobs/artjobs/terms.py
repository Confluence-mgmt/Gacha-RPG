"""Law 8 and 15.8: on the day of use, read the terms again and keep a copy.

The copies go to artifacts/, which git ignores: they are other people's texts and this project is public. The record in the
project keeps the address, the day and the sha256 of each copy.
"""
import hashlib
import html
import json
import re
from datetime import date, datetime, timezone
from http.client import HTTPException
from urllib import error, parse, request

from . import SETTINGS, Refused, models
from .provider import opener


def fetch(url):
    with opener().open(request.Request(url, headers={"User-Agent": "art-jobs/1"}), timeout=60) as answer:
        return answer.read(20_000_000)


def _plain(page):
    page = re.sub(r"(?s)<(script|style)\b.*?</\1>", " ", page.decode("utf-8", "replace"))
    return re.sub(r"\s+", " ", re.sub(r"<[^>]+>", " ", page))


def check_price(model, get=fetch):
    """Law of the budget: the price we count with is the price they ask. Says no when the page changed since we compared."""
    known, lab = SETTINGS["prices"], models.seller(model) == "PixelLab"
    page, read_on = SETTINGS["pixellab"]["price_page"] if lab else SETTINGS["terms"]["model_page"].format(model=model), known["read_on"]
    if model not in known["texts"]: raise Refused(f"the price of {model} was never compared. Read {page}, compare it with models.json, then add it to settings.json")
    try: text = get(page).decode("utf-8", "replace").replace('\\"', '"')
    except (OSError, HTTPException) as e: text = "" if isinstance(e, error.HTTPError) and e.code < 500 else None
    if lab and text is not None:
        # One page for all: the part from this endpoint to the next.
        part = _plain(text.encode()).split(f"POST /v2/ {models.MODELS[model]['path']} ", 1)[-1].split("POST /v2/ ")[0]
        if re.search(re.escape(known["texts"][model]) + r"(?![\d.,:])", part): return f"the price page says the same as on {read_on}"
        raise Refused(f"the price of {model} may have changed. Read {page}, compare it with models.json, then renew it in settings.json")
    here = [] if text is None else [text[m.start():m.start() + 3000] for m in re.finditer(re.escape(f'"modelUrl":"https://fal.run/{model}"'), text)]
    found = {m.group(1) for m in (re.search(r'"pricingInfoOverride":"(.*?)"', part) for part in here) if m}
    if found == {known["texts"][model]}: return f"the price page says the same as on {read_on}"
    if found: raise Refused(f"the price of {model} may have changed. Read {page}, compare it with models.json, then renew it in settings.json")
    if text is not None: raise Refused(f"the price of {model} is not on {page} any more. Read the page, then renew settings.json. Nothing was sent")
    # Only when the page did not come at all.
    days = (datetime.now(timezone.utc).date() - date.fromisoformat(read_on)).days
    if not 0 <= days <= known["max_days"]: raise Refused(f"the price of {model} cannot be checked, and our list was compared {days} days ago. Nothing was sent")
    return f"the price page could not be read, the list was compared {days} days ago"


def _read_lab(copies):
    """PixelLab has one page of terms for everything it makes."""
    want = SETTINGS["pixellab"]
    text = html.unescape(_plain(copies["provider"][0]))
    day = re.search(r"Last Updated:? *(\d{4}-\d\d-\d\d)", text)
    if not day or day.group(1) != want["terms_read"]:
        raise Refused(f"the terms of PixelLab are of {day.group(1) if day else 'an unknown day'}, we have read those of {want['terms_read']}. Read {want['terms_page']}, then change terms_read in settings.json")
    if want["sentence"] not in text: raise Refused(f"the sentence about commercial use is no longer on {want['terms_page']}. Read it again before going on")
    return {"model_licence": "commercial", "model_page": want["price_page"], "sentence": want["sentence"], "provider_terms_of": day.group(1), "note": want["note"]}


def read(root, model, get=fetch):
    want, today, lab = SETTINGS["terms"], datetime.now(timezone.utc).strftime("%Y-%m-%d"), models.seller(model) == "PixelLab"
    pages = {"provider": SETTINGS["pixellab"]["terms_page"]} if lab else {"provider": want["provider_page"], "licence": want["licence_page"], "model": want["model_record"].format(model=parse.quote(model, safe="/"))}
    copies, folder = {}, root / "artifacts" / "art" / "terms" / today
    folder.mkdir(parents=True, exist_ok=True)
    for name, url in pages.items():
        try: data = get(url)
        except OSError as e: raise Refused(f"the terms at {url} could not be read ({type(e).__name__}). Nothing was sent") from None
        sha = hashlib.sha256(data).hexdigest()
        path = folder / f"{name}-{sha[:12]}{'.json' if name == 'model' else '.txt'}"
        path.write_bytes(data)
        copies[name] = data, {"page": url, "copy": path.relative_to(root).as_posix(), "sha256": sha}
    if lab: return {"read_on": today, **_read_lab(copies), "copies": {k: v[1] for k, v in copies.items()}}
    day = re.search(r"Last Updated:? *([A-Z][a-z]+ \d{1,2}, \d{4})", _plain(copies["provider"][0]))
    if not day or day.group(1) != want["provider_page_read"]:
        raise Refused(f"the terms of the provider are of {day.group(1) if day else 'an unknown day'}, we have read those of {want['provider_page_read']}. "
                      f"Read {pages['provider']}, then change provider_page_read in settings.json")
    if want["licence_sentence"] not in re.sub(r"\s+", " ", copies["licence"][0].decode("utf-8", "replace")):
        raise Refused(f"the sentence about commercial use is no longer on {pages['licence']}. Read it again before going on")
    try: found = [m["metadata"] for m in json.loads(copies["model"][0])["models"] if m["endpoint_id"] == model]
    except (ValueError, KeyError, TypeError): found = []
    if len(found) != 1: raise Refused(f"the provider does not list the model {model}")
    licence, status = found[0].get("license_type"), found[0].get("status")
    if licence != want["licence_needed"]: raise Refused(f"the licence of {model} is \"{licence}\", not {want['licence_needed']}. Take another model")
    if status != "active": raise Refused(f"the model {model} is \"{status}\". Take another model")
    return {"read_on": today, "model_licence": licence, "model_page": want["model_page"].format(model=model), "sentence": want["licence_sentence"],
            "provider_terms_of": day.group(1), "note": want["provider_note"], "copies": {k: v[1] for k, v in copies.items()}}
