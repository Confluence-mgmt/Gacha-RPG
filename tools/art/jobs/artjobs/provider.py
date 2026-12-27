"""Our own clients for the two sellers, fal.ai and PixelLab. Python's standard library only, and Pillow for the pictures PixelLab sends.

Written from fal.ai's own pages, read on 2026-12-25:
  queue     https://fal.ai/docs/api-reference/inference-api/index.md and the pages below it
  upload    https://fal.ai/docs/documentation/model-apis/file-access-controls.md (the two steps of a direct upload)
  headers   https://fal.ai/docs/documentation/model-apis/common-parameters.md
  errors    https://fal.ai/docs/documentation/model-apis/errors.md and request-errors.md
  bills     https://fal.ai/docs/platform-apis/v1/models/billing-events.md
And from PixelLab's official description, read on 2026-12-26: https://api.pixellab.ai/v2/openapi.json

Both also work behind a proxy that adds the real key: urllib takes HTTPS_PROXY from the environment by itself, and
_trust() takes the proxy's certificate from the usual variables.

The one thing that costs money is submit(). It is sent once and never again by itself: neither seller has a number
against double requests. Everything else may be asked again.
"""
import base64
import binascii
import io
import json
import os
import re
import socket
import ssl
import time
from http.client import HTTPException
from urllib import error, parse, request

from PIL import Image

from . import SETTINGS, Refused, amount, keys

QUEUE, REST, API = "https://queue.fal.run/", "https://rest.fal.ai/", "https://api.fal.ai/"
LAB = "https://api.pixellab.ai/v2/"
HOMES = {"fal.ai": ("Key", (QUEUE, REST, API)), "PixelLab": ("Bearer", (LAB,))}  # How each seller wants its key, and where it may go.
UPLOAD = REST + "storage/upload/initiate?storage_type=fal-cdn-v3"
LARGEST, LARGEST_ANSWER = 200_000_000, 20_000_000  # bytes of a file, and of an answer in JSON
LONGEST = 900  # seconds for one whole answer. The timeout of a request is only for each piece of it
WAIT, MISSES = 5, 6  # seconds between two looks, and how many answers in a row may fail
# Answers of submit that fal.ai documents as a no: nothing was put into the queue. Any other error may hide a yes.
NO = {400: "invalid_request", 401: "auth", 402: "quota", 403: "auth", 404: "invalid_request", 413: "invalid_request", 422: "invalid_request", 429: "rate_limit"}


class ProviderError(Exception):
    """code: short, for the program. http: the number of the answer, if one came. final: this request will never give a file."""

    def __init__(self, text, code=None, http=None, final=False, typed=False):
        super().__init__(text)
        self.code, self.http, self.final, self.typed = code, http, final, typed

    @property
    def passing(self): return self.code in ("not_sent", "no_answer") or self.http in (408, 429) or (self.http or 0) >= 500


def _trust():
    """The usual certificates, and those of a proxy that stands between us and the internet."""
    trust = ssl.create_default_context()
    for name in ("SSL_CERT_FILE", "REQUESTS_CA_BUNDLE", "CURL_CA_BUNDLE", "NODE_EXTRA_CA_CERTS"):
        if os.path.isfile(os.environ.get(name) or ""): trust.load_verify_locations(os.environ[name])
    return trust


def opener(*handlers): return request.build_opener(request.HTTPSHandler(context=_trust()), *handlers)


class _StayHere(request.HTTPRedirectHandler):
    """urllib would carry the key along to wherever an answer points. No request with a key follows."""
    def redirect_request(self, *_): return None


class _OnlyHttps(request.HTTPRedirectHandler):
    """A file may lie somewhere else by now, but never at an open or local address."""
    def redirect_request(self, ask, fp, code, msg, headers, newurl):
        if not newurl.startswith("https://"): raise ProviderError("the file points to an address without https", code="odd_address")
        return super().redirect_request(ask, fp, code, msg, headers, newurl)


def _read(answer, limit, end):
    """Piece by piece, so that neither size nor time is up to the other side."""
    pieces, size = [], 0
    while size <= limit:
        piece = answer.read1(65536)
        if not piece: break
        pieces.append(piece)
        size += len(piece)
        if time.monotonic() > end: raise TimeoutError("the answer took too long")
    return b"".join(pieces)


def _never_left(e):
    """Certain that nothing was sent: no address, no connection, or the proxy said no."""
    why = getattr(e, "reason", e)
    return isinstance(why, (socket.gaierror, ConnectionRefusedError, ssl.SSLCertVerificationError)) or "Tunnel connection failed" in str(why)


def _said(data):
    """(short text, type) of an error body, in any of its documented shapes."""
    try: body = json.loads(data)
    except ValueError: return "", None
    if not isinstance(body, dict): return "", None
    detail, kind = body.get("detail") or body.get("error") or "", body.get("error_type")
    if isinstance(detail, list):
        first = next((d for d in detail if isinstance(d, dict)), {})
        detail, kind = first.get("msg") or "", first.get("type") or kind
    # Cleaned before it is cut, or half a key would stay.
    return keys.clean(str(detail))[:300], keys.plain_code(kind) or "odd_code" if kind else None


class Transport:
    """The door to the network. The pretend sellers have the same two methods."""

    def __init__(self, seller="fal.ai"):
        self.seller, (self.scheme, self.homes) = seller, HOMES[seller]
        self.with_key, self.plain = opener(_StayHere()), opener(_OnlyHttps())

    def _ask(self, opener, ask, timeout, limit):
        end = time.monotonic() + LONGEST
        try:
            with opener.open(ask, timeout=timeout) as answer:
                data, length = _read(answer, limit, end), answer.headers.get("Content-Length")
        except error.HTTPError as e:
            try: data = _read(e, 100_000, end)
            except (OSError, HTTPException): data = b""
            text, kind = _said(data)
            raise ProviderError(f"HTTP {e.code}{': ' + kind if kind else ''}{' ' + text if text else ''}", code=NO[e.code] if e.code in (401, 402, 403, 404, 429) else kind or NO.get(e.code, "http_error"), http=e.code, typed=bool(kind)) from None
        except (OSError, HTTPException) as e:
            sent = not _never_left(e)
            raise ProviderError(f"{'no answer' if sent else 'no connection'} ({type(e).__name__}: {keys.clean(str(e))})", code="no_answer" if sent else "not_sent") from None
        if len(data) > limit: raise ProviderError("the answer is larger than any file we expect", code="odd_answer")
        if length and length.isdigit() and int(length) != len(data): raise ProviderError("the answer was cut off", code="no_answer")
        return data

    def api(self, method, url, key, body=None, content_type="application/json", headers=None, timeout=90):
        """One request, one JSON answer. The key goes to the seller's own addresses and nowhere else."""
        if not url.startswith("https://"): raise ProviderError("an address without https", code="odd_address")
        if key and not url.startswith(self.homes): raise ProviderError(f"{self.seller} gave an address that is not its own. The key is not sent there", code="odd_address")
        head = {"User-Agent": "art-jobs/1", "Accept": "application/json", **(headers or {})}
        if key: head["Authorization"] = f"{self.scheme} {key}"
        if body is not None: head["Content-Type"] = content_type
        data = self._ask(self.with_key, request.Request(url, data=body, method=method, headers=head), timeout, LARGEST_ANSWER)
        if not key: return {}
        try: found = json.loads(data)
        except ValueError: found = None
        if not isinstance(found, dict): raise ProviderError("the answer is not what the documentation says", code="odd_answer")
        return found

    def download(self, url, timeout=300):
        """A result file. It lies at an open address, so no key goes along."""
        if not url.startswith("https://"): raise ProviderError("an address without https", code="odd_address")
        return self._ask(self.plain, request.Request(url, headers={"User-Agent": "art-jobs/1"}), timeout, LARGEST)


class _Asking:
    def __init__(self, door, key):
        self.door, self.key = door, key

    def _again(self, work):
        """For questions that cost nothing: a passing fault is asked again, a little later each time."""
        for n in range(1, MISSES + 1):
            try: return work()
            except ProviderError as e:
                if not e.passing or e.typed or n == MISSES: raise
                time.sleep(min(30, 2 ** n))

    def seed(self, answer):
        """The seed an answer names, for ledger and record. Only few pages promise one, so its absence is said as well."""
        seed = answer.get("seed")
        if type(seed) is int: return {"seed": seed}
        return {"seed": None, "seedNote": f"{self.seller} returned {'no seed' if seed is None else 'a seed that is not a whole number'}"}

    def download(self, url): return self._again(lambda: self.door.download(url))


class Client(_Asking):
    """fal.ai."""
    seller = "fal.ai"

    def upload(self, name, data, kind):
        def work():
            place = self.door.api("POST", UPLOAD, self.key, json.dumps({"file_name": name, "content_type": kind}).encode())
            if not all(isinstance(place.get(k), str) for k in ("upload_url", "file_url")): raise ProviderError("the upload got no address", code="odd_answer")
            self.door.api("PUT", place["upload_url"], None, data, kind, timeout=300)
            return place["file_url"]
        return self._again(work)

    def submit(self, model, fields):
        """The paid step. Sent once. Gives the request number and the addresses to ask at.

        Fails with code not_sent (it never left), with refused=True (a documented no), or with code submit_unknown."""
        try:
            # Another model in its place would have other terms and another price than the ones we checked.
            answer = self.door.api("POST", QUEUE + parse.quote(model, safe="/"), self.key, json.dumps(fields).encode(), headers={"x-app-fal-disable-fallback": "true", "X-Fal-Store-IO": "1"})
        except ProviderError as e:
            e.refused = e.http in NO
            if e.refused or e.code == "not_sent": raise
            raise ProviderError(f"{e} (it may have been taken all the same, so it counts as paid)", code="submit_unknown", http=e.http) from None
        number = answer.get("request_id")
        if not isinstance(number, str) or not re.fullmatch(r"[A-Za-z0-9_-]{1,100}", number):
            raise ProviderError("the answer has no request number (it may have been taken all the same, so it counts as paid)", code="submit_unknown")
        return {"requestId": number, **{k: answer[theirs] for k, theirs in (("statusUrl", "status_url"), ("resultUrl", "response_url"), ("cancelUrl", "cancel_url")) if isinstance(answer.get(theirs), str)}}

    def result(self, ticket, seconds):
        """Waits, then gives the answer of the model."""
        if not ticket.get("statusUrl") or not ticket.get("resultUrl"): raise ProviderError("fal.ai gave no address to ask at", code="odd_answer")
        end = time.monotonic() + seconds
        while True:
            state = self._again(lambda: self.door.api("GET", ticket["statusUrl"], self.key))
            if state.get("status") == "COMPLETED": break
            if time.monotonic() > end: raise ProviderError(f"pending_timeout: not ready after {seconds} seconds. It is still on its way", code="pending_timeout")
            time.sleep(WAIT)
        try: return self._again(lambda: self.door.api("GET", ticket["resultUrl"], self.key))
        except ProviderError as e:
            # A failed or cancelled request is COMPLETED too, and its error comes with the result.
            e.final = e.http in (422, 499) or e.typed or bool(state.get("error") or state.get("error_type"))
            raise

    def cancel(self, ticket):
        """True when it was taken out of the queue. False when it is running and was only asked to stop."""
        if not ticket.get("cancelUrl"): raise ProviderError("fal.ai gave no address to cancel at", code="odd_answer")
        return self.door.api("PUT", ticket["cancelUrl"], self.key).get("status") == "OK"

    def file(self, answer, kind):
        """The bytes the answer speaks of."""
        files = [answer.get("video")] if kind == "clip" else answer.get("images")
        place = files[0] if isinstance(files, list) and files else None
        url = place.get("url") if isinstance(place, dict) else None
        if not isinstance(url, str): raise ProviderError("the request is done, but the answer names no file", code="no_file", final=True)
        return self.download(url)

    def cost(self, answer):
        """What the answer says of its own cost. Some models that bill by tokens name it. The bill has the last word."""
        used = answer.get("usage")
        usd = used.get("cost") if isinstance(used, dict) else None
        return {"reportedUsd": usd} if type(usd) in (int, float) and 0 < usd < 1000 else {}

    def bill(self, number, since):
        """What fal.ai took for this request in USD, or None when it does not say (yet). Needs a key with the billing right."""
        answer = self.door.api("GET", f"{SETTINGS['billing_page']}?{parse.urlencode({'request_id': number, 'start': since})}", self.key)
        lines, more = answer.get("billing_events"), answer.get("has_more")
        if not isinstance(lines, list) or more: return None
        mine = [e.get("cost_total") for e in lines if isinstance(e, dict) and e.get("request_id") == number]
        try: return round(sum(amount(v, "a bill") for v in mine), 6) if mine else None
        except Refused: return None


class LabClient(_Asking):
    """PixelLab. Pictures travel inside the request, there is no upload. It has no list of bills: each answer says what it took."""
    seller = "PixelLab"

    def __init__(self, door, key):
        super().__init__(door, key)
        self.at_once = {}

    def upload(self, name, data, kind): return {"type": "base64", "base64": base64.b64encode(data).decode(), "format": kind.split("/")[1]}

    def submit(self, path, fields):
        """The paid step. Sent once. The same three ways to fail as with fal.ai."""
        try: answer = self.door.api("POST", LAB + path, self.key, json.dumps(fields).encode())
        except ProviderError as e:
            e.refused = e.http in NO or e.http == 529  # 529: too many requests, says their description.
            if e.refused or e.code == "not_sent": raise
            raise ProviderError(f"{e} (it may have been taken all the same, so it counts as paid)", code="submit_unknown", http=e.http) from None
        if "keypoints" in answer and "background_job_id" not in answer:  # The skeleton comes at once, without a number.
            number = f"at-once-{os.urandom(8).hex()}"
            self.at_once[number] = answer
            return {"requestId": number}
        number = answer.get("background_job_id")
        if not isinstance(number, str) or not re.fullmatch(r"[A-Za-z0-9_-]{1,100}", number):
            raise ProviderError("the answer has no job number (it may have been taken all the same, so it counts as paid)", code="submit_unknown")
        return {"requestId": number, "statusUrl": f"{LAB}background-jobs/{number}"}

    def result(self, ticket, seconds):
        if ticket["requestId"] in self.at_once: return self.at_once[ticket["requestId"]]
        if not ticket.get("statusUrl"): raise ProviderError("this answer came at once and was lost before it was written down", code="lost", final=True)
        end = time.monotonic() + seconds
        while True:
            state = self._again(lambda: self.door.api("GET", ticket["statusUrl"], self.key))
            if state.get("status") == "completed": break
            if state.get("status") == "failed":
                told = state.get("last_response")
                why = next((told[k] for k in ("error", "detail", "message") if isinstance(told.get(k), str)), "") if isinstance(told, dict) else ""
                raise ProviderError(f"the job failed. {keys.clean(why)[:300]}", code="failed", final=True)
            if time.monotonic() > end: raise ProviderError(f"pending_timeout: not ready after {seconds} seconds. It is still on its way", code="pending_timeout")
            time.sleep(WAIT)
        last = state.get("last_response")
        last = last if isinstance(last, dict) else {}
        return {**last, "usage": state.get("usage") or last.get("usage")}

    def cancel(self, ticket):
        if not ticket.get("statusUrl"): raise ProviderError("there is nothing to cancel", code="odd_answer")
        self.door.api("DELETE", ticket["statusUrl"], self.key)
        return True

    def file(self, answer, kind):
        """One file. Several pictures (poses by skeleton) become one strip, side by side, without a loss."""
        if kind == "joints":
            points = answer.get("keypoints")
            if not isinstance(points, list) or not points: raise ProviderError("the answer names no joints", code="no_file", final=True)
            return (json.dumps({"keypoints": points}, indent=1) + "\n").encode()
        found = answer.get("images") or [answer[k] for k in ("image", "image_url", "url") if answer.get(k)][:1]
        pictures = [self._picture(p) for p in found] if isinstance(found, list) else []
        opened = []
        if None not in pictures:
            try:
                for p in pictures:
                    with Image.open(io.BytesIO(p)) as img: opened.append(img.convert("RGBA"))
            except (OSError, ValueError, SyntaxError, Image.DecompressionBombError): opened = []
        if not opened or len({p.size for p in opened}) > 1:
            # Paid, and their description does not say how each answer looks. So it stays waiting: mend this and resume. Or close it after a day.
            fault = ProviderError("the job is done, but we do not understand its answer. It is kept in artifacts/art/answers", code="odd_answer")
            fault.answer = answer
            raise fault
        if len(pictures) == 1: return pictures[0]
        wide, high = opened[0].size
        strip, out = Image.new("RGBA", (wide * len(opened), high)), io.BytesIO()
        for i, p in enumerate(opened): strip.paste(p, (i * wide, 0))
        strip.save(out, "PNG")
        return out.getvalue()

    def _picture(self, found):
        """A picture in any of the forms their description names: base64, a data address, raw pixels or an address."""
        shape = found if isinstance(found, dict) else {}
        text = next((shape[k] for k in ("base64", "image_url", "url") if isinstance(shape.get(k), str)), None) if shape else found
        if not isinstance(text, str) or not text: return None
        if text.startswith("https://"): return self.download(text)
        try: data = base64.b64decode(text.split(",", 1)[1] if text.startswith("data:") else text, validate=True)
        except (ValueError, IndexError, binascii.Error): return None
        if shape.get("type") == "rgba_bytes":
            wide = shape.get("width")
            if type(wide) is not int or not 1 <= wide <= 65535 or not data or len(data) % (4 * wide) or len(data) // (4 * wide) > 65535: return None
            out = io.BytesIO()
            Image.frombytes("RGBA", (wide, len(data) // (4 * wide)), data).save(out, "PNG")
            return out.getvalue()
        return data

    def cost(self, answer):
        """This is their bill. On a plan they count generations and not dollars. Then what we held stays held."""
        used = answer.get("usage")
        if not isinstance(used, dict): return {}
        usd, made = used.get("usd"), used.get("generations")
        real = lambda v: type(v) in (int, float) and 0 <= v < 1000
        if used.get("type") == "generations" or not real(usd): return {"generations": made} if real(made) else {}
        return {"actual_usd": round(usd, 6)} if usd else {}
