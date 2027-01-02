"""Somebody who plays the app: a finger, eyes, and a book in which every step stands. Knows nothing of the machine (machine.py) and nothing of the game's rules."""
import contextlib, io, json, re, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PATIENCE = 10_000  # milliseconds of the game: the DeadEnd alarm in the app has the same (client/Assets/Game/Robot/Logic/DeadEnd.cs)
FIRST = 240  # the same before its first word: it starts, and makes its first picture
FROZEN = 90  # real seconds without a sign of life. The app gives one every 5 s (SignOfLife in RobotRunner.cs). One picture, drawn by the processor, takes less than a second, the first of a page a few
LONGEST = 240_000  # a page that changes for ever leads nowhere either
LOADS = 5000  # milliseconds in which a fight is put up, and nobody looks. In the app of 1 January 2027 (aea7e432) a look in the one moment before its cards had a place killed the robot's own thread, and that looked like a frozen game
LOOK = ROOT / "client/Assets/Art/UiKit/Resources/Looks/Plain/look.json"


class Red(Exception):
    """The run is red, and this is why."""


class Frozen(Red):
    """The app stands still and answers nobody any more."""


class Player:
    def __init__(self, line, folder, hello, hand="thumb"):
        self.line, self.stream, self.folder, self.hello, self.hand = line, line.makefile("rw", encoding="utf-8", newline="\n"), Path(folder), hello, hand
        (self.folder / "pictures").mkdir(exist_ok=True)
        self.taps = open(self.folder / "taps.txt", "a", encoding="utf-8")
        self.number, self.ms, self.page, self.finds, self.measured = 0, 0, "", [], set()

    # ---- orders

    def ask(self, order):
        answer = {"alive": 0}
        self.line.settimeout(FROZEN)
        try:
            self.stream.write(order + "\n"); self.stream.flush()
            while "alive" in answer:
                line = self.stream.readline()
                if not line: raise Red(f"the app is gone, on the page \"{self.page}\" at second {self.ms / 1000:.1f} of the game: app.log says why")
                answer = json.loads(line)
        except TimeoutError:
            raise Frozen(f"FROZEN: the app stands still and answers nothing for {FROZEN} s. Last known: page \"{self.page}\", second {self.ms / 1000:.1f} of the game. It was told: {order}. Where it is stuck: the end of app.log and app-output.log")
        if "refused" in answer: raise ValueError(answer["refused"])
        self.ms, self.page = answer["ms"], answer["page"]
        return answer

    def do(self, order, words=""):
        """An order that takes time. A line in the book, and the alarm."""
        before = self.page
        answer = self.ask(order)
        if not order.startswith("wait"):
            print(f"{self.ms / 1000:8.2f} s  {order:<34} {words:<28} {before}" + (f"  ->  {self.page}" if self.page != before else ""), file=self.taps, flush=True)
        if answer["deadEnd"]: self.dead(answer["deadEnd"])
        if self.page.startswith("Battle") and not before.startswith("Battle"): return self.do(f"wait {LOADS}")
        return answer

    def close(self):
        self.taps.close(); self.stream.close()

    def picture(self, name):
        """What is on the glass now. Returns (the file, what is there)."""
        self.number += 1
        file = self.folder / "pictures" / f"{self.number:03}-{re.sub('[^A-Za-z0-9]+', '-', name).strip('-')[:60]}.png"
        look = self.ask(f"look {file}")
        self.measure(look)
        return file, look

    def look(self): return self.ask("look")

    def wait(self, ms): return self.do(f"wait {ms:g}")

    def dead(self, page):
        # The film goes on for a moment, so that whoever looks sees it stand still.
        file, _ = self.picture("DEAD-END")
        raise Red(f"DEAD END: on the page \"{page}\" nothing leads on or back. Picture: {file.name}")

    # ---- what a script says

    def ways(self, look, name=None):
        """What a finger reaches. name: an id, or its beginning with a * at the end."""
        fits = lambda id: name is None or id == name or name.endswith("*") and id.startswith(name[:-1])
        return [way for way in look["ways"] if way["reached"] and not way["dull"] and fits(way["id"])]

    @staticmethod
    def state(look):
        fight = look.get("fight") or {}
        return json.dumps([look["page"], [(way["screen"], way["id"], way["text"], way["reached"], way["dull"]) for way in look["ways"]], fight.get("tick"), fight.get("lesson")])

    def until(self, *names, what=None):
        """Waits for one of these, and gives it. A predicate is asked with what is there. After ten seconds in which nothing changes the run is red."""
        begin = since = self.ms
        last = None
        while True:
            look = self.look()
            for name in names:
                if callable(name):
                    if name(look): return look
                elif found := self.ways(look, name): return found[0]
            if (now := self.state(look)) != last: last, since = now, self.ms
            if self.ms - since >= PATIENCE or self.ms - begin >= LONGEST: self.stuck(what or " or ".join(n for n in names if isinstance(n, str)) or "the next step")
            self.wait(250)

    def stuck(self, wanted):
        """Does anything here lead on or back? Each thing that a finger reaches is tapped once."""
        file, look = self.picture("stuck")
        page, before, tried = look["page"], self.state(look), []
        for way in self.ways(look):
            self.press(way); self.wait(1500)
            tried.append(way["id"])
            after = self.look()
            if self.state(after) != before:
                raise Red(f"on the page \"{page}\" there is no {wanted}. \"{way['id']}\" leads on, so it is no dead end: the page or the script has changed. Picture: {file.name}")
        raise Red(f"DEAD END: on the page \"{page}\" nothing leads on or back. Wanted: {wanted}. Tapped without an answer: {', '.join(tried) or 'there is nothing to tap'}. Picture: {file.name}")

    def press(self, way):
        x, y, width, height = way["at"]
        self.do(f"tap {x + width / 2:.0f} {y + height / 2:.0f}", f"\"{way['text'] or way['id']}\"")

    def tap(self, name, picture=True):
        """Waits until it is there, makes a picture, taps it. A picture from before the tap shows what was tapped."""
        way = self.until(name)
        if picture: self.picture(f"{way['screen']}-{way['id']}")
        self.press(way)
        self.wait(300)
        return way

    def swipe(self, x, y, to_x, to_y, words=""):
        """A thumb flicks. A mouse, as in BlueStacks, presses, rests and then pulls slowly. And somebody only taps. The game has to understand all three."""
        ends = f"{x:.0f} {y:.0f} {to_x:.0f} {to_y:.0f}"
        self.do({"thumb": f"swipe {ends} 150", "mouse": f"drag {ends} 600 900", "tap": f"tap {x:.0f} {y:.0f}"}[self.hand], words)

    # ---- what the kit can tell

    def measure(self, look):
        """Cut words, things on each other, small tap areas, and buttons of the page in front that no finger reaches. Once for each page. They are told and do not turn the run red: what is known of them stands in
        PlacesTests, and a person decides about the rest."""
        fresh = {f"{one['screen']}": {"glass": "robot", "layout": one["layout"]} for one in look.get("layouts", []) if (look["page"], one["screen"]) not in self.measured}
        self.measured |= {(look["page"], name) for name in fresh}
        if fresh: self.find([f"{look['page']}: {line}" for line in places(fresh)])
        if fresh and look["ways"]:
            front = look["ways"][0]["screen"]
            self.find([f"{look['page']}: no finger reaches \"{way['id']}\" of {front}: it is outside or under something" for way in look["ways"] if way["screen"] == front and not way["reached"]])

    def find(self, lines):
        """Written down at once: a run that is cut off still tells them (rescue in play.py)."""
        self.finds += lines
        with open(self.folder / "finds.txt", "a", encoding="utf-8") as book: book.writelines(line + "\n" for line in lines)


def places(pages):
    """The lines of client/ci/places.py for these pages."""
    sys.path.insert(0, str(ROOT / "client/ci"))
    import places as meter
    said = io.StringIO()
    with contextlib.redirect_stdout(said): meter.main(LOOK, pages)
    return [line for line in said.getvalue().splitlines() if not line.startswith("places: ")]
