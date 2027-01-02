"""The first session as a person plays it: reads every page before tapping, sees every hero who comes out of the portal, skips nothing. At the end of 1-3 it hands over to hand.sh, and whoever plays goes on from there."""
import first_session
import play as robot

LOOKS, WORD, MOST = 900, 280, 6000  # milliseconds: to take a page in, for each word on it (about 215 a minute), and never longer than this
DIGIT = 250  # somebody typing a year
PORTAL = 150_000  # eleven heroes, each with an entrance


def texts(page):
    """Every text of a page, as the kit describes it."""
    if isinstance(page, dict): return [v for k, v in page.items() if k == "text" and isinstance(v, str)] + [t for v in page.values() for t in texts(v)]
    return [t for one in page for t in texts(one)] if isinstance(page, list) else []


def reading(look, way):
    """How long a person needs for the page on which this button is."""
    if way["id"].startswith("year-"): return DIGIT
    words = sum(len(text.split()) for one in look["layouts"] if one["screen"] == way["screen"] for text in texts(one["layout"]))
    return min(MOST, LOOKS + WORD * words)


class Reader:
    """The player, but one who reads before tapping."""
    def __init__(self, player): self.player = player

    def __getattr__(self, name): return getattr(self.player, name)

    def tap(self, name, picture=True):
        way = self.player.until(name)
        self.player.wait(reading(self.player.look(), way))
        return self.player.tap(name, picture)


def portal(p):
    """Opens it and only watches. While heroes come, "Close" stands at the top and says Skip. The free summon then goes on by itself to all eleven."""
    p.tap("Open")
    begin = p.ms
    while "RevealPopUp" in p.look()["page"] or not p.ways(p.look(), "Go"):
        p.picture("portal")
        if p.ms - begin > PORTAL: p.stuck("end of the portal")
        p.wait(700)


def play(player):
    p = Reader(player)
    first_session.age(p)
    first_session.fight(p, "first-fight", ("Skill", "Arts", "Break"))
    first_session.story(p, lambda look: p.ways(look, "Hero/*"))
    p.tap(first_session.HERO); p.tap("Go"); p.tap("Yes")
    p.tap("Chances"); p.tap("Close")
    p.tap("Go"); portal(p)
    p.tap("Go"); p.tap("Yes")
    p.until(lambda look: "TeamView" in look["page"] or p.ways(look, "Go"), what="team")
    first_session.battle(p, "1-1")
    p.tap("Go"); p.wait(1500)
    p.tap("Go"); p.wait(1500)
    first_session.battle(p, "1-2")
    first_session.battle(p, "1-3")
    p.tap("Go")  # what Auto does
    p.until(lambda look: "HomePage" in look["page"] and p.ways(look, "Continue"), what="Home")
    p.picture("handed-over")
    robot.by_hand(player, robot.DOOR)
