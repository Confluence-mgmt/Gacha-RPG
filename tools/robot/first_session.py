"""The first script: from a fresh install to Home, as client/Dotnet/RealServer/Hand.cs goes the same way without Unity. Steps: client/Assets/Game/FirstSession/README.md"""

SWIPE = 200  # so far up, on a glass of 1080 wide. "A quick flick of a thumb is 150 and more" (Gestures.cs)
HERO = "Hero/u08"


def age(p):
    p.tap("month-5"); p.tap("next")
    for digit in "1990": p.tap(f"year-{digit}", picture=False)
    p.tap("next"); p.tap("send")


def lesson(p, fight):
    """Does what the lesson asks for, on the card that it lights."""
    x, y = fight["cards"][fight["lesson"]["column"]]
    now = fight["lesson"]["now"]
    learnt = lambda look: not asks(look) or look["fight"]["lesson"]["now"] != now
    p.picture(f"lesson-{now}")
    # A thumb does it at the first try. With a mouse or a tap the first one may be in vain, and the second one has to count, whatever it was (T-255).
    for _ in range(1 if p.hand == "thumb" else 2):
        if now == "Arts": p.swipe(x, y, x, y - SWIPE * p.hello["width"] / 1080, "the card, up")
        else: p.do(f"tap {x} {y}", "the card")
        p.wait(2000)
        if learnt(p.look()): break
        p.picture(f"lesson-{now}-in-vain")
    # If nothing comes of it the lesson waits for ever: that is what the founder met.
    p.until(learnt, what=f"end of the lesson {now}")
    p.picture(f"after-the-lesson-{now}")


def asks(look):
    fight = look.get("fight") or {}
    return bool(fight.get("lesson") and fight["lesson"]["waits"])


def fights(look): return "fight" in look and not look["fight"]["over"]


def fight(p, name, lessons=()):
    p.until(fights, what="fight")
    p.picture(f"{name}-begins")
    for wanted in lessons:
        look = p.until(asks, what=f"lesson {wanted}")
        if look["fight"]["lesson"]["now"] != wanted: raise ValueError(f"the lesson is {look['fight']['lesson']['now']}, and not {wanted}")
        lesson(p, look["fight"])
    look = p.until(lambda look: not fights(look) or "autoAt" in look["fight"] and not asks(look), what="button Auto")
    if fights(look) and not look["fight"]["auto"]:
        p.wait(2500)
        look = p.look()
        if fights(look) and not look["fight"]["auto"]: p.do("tap {} {}".format(*look["fight"]["autoAt"]), "Auto")
    for part in range(1, 100):
        p.wait(5000)
        look = p.look()
        if not fights(look): break
        p.picture(f"{name}-{part}")
        p.until(lambda now: not fights(now) or now["fight"]["tick"] != look["fight"]["tick"], what="fight that goes on")
    p.picture(f"{name}-is-over")


def story(p, goes_on):
    """Reads line after line until the next page is there."""
    while True:
        look = p.until("Anywhere", goes_on, what="story or what comes after it")
        if "ways" in look: return
        p.tap("Anywhere")


def battle(p, name):
    p.tap("Go")
    story(p, fights)
    fight(p, name)
    # The result: page after page, until the session stands there again.
    for _ in range(40):
        look = p.until("Ok", "Next", "Anywhere", lambda look: "EndPage" not in look["page"] and "Home" in look["page"] and p.ways(look), what="way out of the result")
        if "ways" in look: return
        p.tap(look["id"])


def last_page(p):
    """What the session says at its very end, since 1 January 2027: "Your heroes know you now". An app from before goes straight to Home."""
    look = p.until("Go", lambda look: "HomePage" in look["page"] and p.ways(look), what="end of the session")
    if "ways" not in look: p.tap("Go")


def play(p):
    age(p)
    fight(p, "first-fight", ("Skill", "Arts", "Break"))
    story(p, lambda look: p.ways(look, "Hero/*"))
    p.tap(HERO); p.tap("Go"); p.tap("Yes")
    p.tap("Chances"); p.tap("Close")
    p.tap("Go"); p.tap("Open")
    for _ in range(40):  # "Close" says Skip as long as something still comes, and Done in the end
        if "ways" in p.until("Close", lambda look: p.ways(look, "Go")): break
        p.tap("Close")
    p.tap("Go"); p.tap("Yes")
    p.until(lambda look: "TeamView" in look["page"] or p.ways(look, "Go"), what="team")
    battle(p, "1-1")
    p.tap("Go")  # one level
    p.wait(1500)
    p.tap("Go")  # one item
    p.wait(1500)
    battle(p, "1-2")
    battle(p, "1-3")
    p.tap("Go")  # what Auto does
    last_page(p)
    p.until(lambda look: "HomePage" in look["page"] and p.ways(look, "Continue"), what="Home")
    p.wait(2000)
    p.picture("home")
