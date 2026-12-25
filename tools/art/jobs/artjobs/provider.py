"""Our own client for fal.ai: upload, submit, status, result, cancel, download, bill. Python's standard library only.

Written from fal.ai's own pages, read on 2026-12-25:
  queue     https://fal.ai/docs/api-reference/inference-api/index.md and the pages below it
  upload    https://fal.ai/docs/documentation/model-apis/file-access-controls.md (the two steps of a direct upload)
  headers   https://fal.ai/docs/documentation/model-apis/common-parameters.md
  errors    https://fal.ai/docs/documentation/model-apis/errors.md and request-errors.md
  bills     https://fal.ai/docs/platform-apis/v1/models/billing-events.md

The one thing that costs money is submit(). It is sent once and never again by itself: fal.ai has no key against double
requests there. Everything else may be asked again.
"""
import json
import re
import socket
import ssl
import time
from http.client import HTTPException
from urllib import error, parse, request

from . import SETTINGS, Refused, amount, keys

QUEUE, REST, API = "https://queue.fal.run/", "https://rest.fal.ai/", "https://api.fal.ai/"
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
    """The door to the network. The pretend provider has the same two methods."""

    def __init__(self):
        self.with_key, self.plain = request.build_opener(_StayHere()), request.build_opener(_OnlyHttps())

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
        """One request, one JSON answer. The key goes to fal.ai's own three addresses and nowhere else."""
        if not url.startswith("https://"): raise ProviderError("an address without https", code="odd_address")
        if key and not url.startswith((QUEUE, REST, API)): raise ProviderError("fal.ai gave an address that is not its own. The key is not sent there", code="odd_address")
        head = {"User-Agent": "art-jobs/1", "Accept": "application/json", **(headers or {})}
        if key: head["Authorization"] = f"Key {key}"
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


class Client:
    def __init__(self, door, key):
        self.door, self.key = door, key

    def _again(self, work):
        """For questions that cost nothing: a passing fault is asked again, a little later each time."""
        for n in range(1, MISSES + 1):
            try: return work()
            except ProviderError as e:
                if not e.passing or e.typed or n == MISSES: raise
                time.sleep(min(30, 2 ** n))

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

    def download(self, url): return self._again(lambda: self.door.download(url))

    def bill(self, number, since):
        """What fal.ai took for this request in USD, or None when it does not say (yet). Needs a key with the billing right."""
        answer = self.door.api("GET", f"{SETTINGS['billing_page']}?{parse.urlencode({'request_id': number, 'start': since})}", self.key)
        lines, more = answer.get("billing_events"), answer.get("has_more")
        if not isinstance(lines, list) or more: return None
        mine = [e.get("cost_total") for e in lines if isinstance(e, dict) and e.get("request_id") == number]
        try: return round(sum(amount(v, "a bill") for v in mine), 6) if mine else None
        except Refused: return None
