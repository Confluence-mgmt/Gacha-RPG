"""For test_robot.py: speaks as the real app does (client/Assets/Game/Robot/RobotRunner.cs), draws a small grey picture and hums. pages: {name: {"covered": [ids under something], "dull": [ids that only say why not], "ways": {id: next page or None}, "wait": next page by itself after a second, "late": [seconds without a word, before each sign of life], "freezes": for ever, at the next order that takes time}}.
  python3 pretend_app.py <pages.json> -screen-width 108 ... -robot <port> -robot-pictures 30 [-robot-film]
"""
import array, json, math, os, signal, socket, sys, time

pages = json.load(open(sys.argv[1], encoding="utf-8"))
word = lambda name: sys.argv[sys.argv.index(name) + 1]
width, height, rate = int(word("-screen-width")), int(word("-screen-height")), 48000
step = 1 / int(word("-robot-pictures"))
call = lambda: socket.create_connection(("127.0.0.1", int(word("-robot"))))
line = call()
film = [call(), call()] if "-robot-film" in sys.argv else None
talk = line.makefile("rw", encoding="utf-8", newline="\n")
say = lambda answer: (talk.write(json.dumps(answer) + "\n"), talk.flush())
late, lost = pages.get("late", 0), pages.get("lost", 0)  # faults of the sound: so many pictures too late, every so many-th picture without any
page, picture, since, idle, beeps, dead = pages["first"], 0, 0, 0, [], None
log = open(word("-logFile"), "w", encoding="utf-8"); log.write(pages.get("log", "all is well") + "\n"); log.close()


def ways(): return list(pages[page].get("ways", {}))


def spot(i): return [10, 10 + 30 * i, 80, 24]


def one(white=False):
    """A picture with its sound."""
    global picture, since, page, idle, dead
    if film:
        film[0].sendall(bytes([255 if white else 60]) * (width * height * 3))
        sound = array.array("f", [0]) * (round(rate * step) * 2)
        if not pages.get("silent"):
            for i in range(0, len(sound), 2): sound[i] = sound[i + 1] = 0.02 * math.sin(2 * math.pi * 200 * (picture * step + i / 2 / rate))
        for begin in beeps:
            for i in range(0, len(sound), 2):
                at = picture * step + i / 2 / rate - begin
                if 0 <= at < 0.1: sound[i] = sound[i + 1] = 0.8 * math.sin(2 * math.pi * 1000 * at)
        if not lost or picture % lost: film[1].sendall(sound.tobytes())
    picture += 1; since += step
    idle = 0 if ways() or "fight" in pages[page] else idle + step
    dead = page if idle >= 10 else None
    if "wait" in pages[page] and since >= 1: page, since = pages[page]["wait"], 0


def now(answer): return answer | {"picture": picture, "ms": round(picture * step * 1000), "page": page, "deadEnd": dead, "realMs": 0}


def quit(*_):
    """As Mono does when it is asked with SIGQUIT. It goes on afterwards, unless the test says that it ends."""
    print("where each thread stands", flush=True)
    if pages.get("ends when asked"): os._exit(1)


signal.signal(signal.SIGQUIT, quit)  # at once: a loaded machine may ask before the freeze has begun
if pages.get("never begins"): time.sleep(600)
say({"width": width, "height": height, "pictures": 1 / step, "rate": rate, "channels": 2, "device": "pretend", "unity": "none"})
for order in talk:
    kind, *rest = order.split()
    if kind == "end": break
    if kind == "look":
        if rest: open(rest[0], "wb").write(b"\x89PNG")
        fight = pages[page].get("fight")
        say(now({"ways": [{"screen": page, "id": id, "at": spot(i), "text": id, "dull": id in pages[page].get("dull", []), "reached": id not in pages[page].get("covered", [])} for i, id in enumerate(ways())], "layouts": [], **({"fight": {"tick": picture, **fight}} if fight else {})}))
        continue
    numbers = list(map(float, rest))
    if kind in ("tap", "swipe", "drag", "two") and not all(0 <= x < width and 0 <= y < height for x, y in zip(numbers[:4:2], numbers[1:4:2])): say({"refused": "beside the glass"}); continue
    if kind == "clap": beeps.append(picture * step + late * step)
    for silent in pages[page].pop("late", []): time.sleep(silent); say({"alive": picture})  # slow, once, and alive
    if "freezes" in pages[page]: time.sleep(600)
    for i in range({"wait": lambda: math.ceil(numbers[0] / 1000 / step - .001), "clap": lambda: 3}.get(kind, lambda: 4)()): one(kind == "clap")
    if kind in ("tap", "two"):
        for i, id in enumerate(ways()):
            x, y, w, h = spot(i)
            if any(x <= at < x + w and y <= down < y + h for at, down in zip(numbers[:4:2], numbers[1:4:2])) and (to := pages[page]["ways"][id]): page, since = to, 0; break
        else:
            if kind == "tap" and "fight" in pages[page] and pages[page].get("tap"): page, since = pages[page]["tap"], 0
    if kind in ("swipe", "drag") and pages[page].get(kind): page, since = pages[page][kind], 0
    say(now({}))
if film:
    for one_line in film: one_line.close()
