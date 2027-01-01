"""Only the first fight with its three lessons, from a fresh install to the page after it. Quick to play with each hand, and the Arts lesson is where a player got stuck before."""
import first_session


def play(p):
    first_session.age(p)
    first_session.fight(p, "first-fight", ("Skill", "Arts", "Break"))
    # Won is not enough: a player has to get on from here.
    p.until("Anywhere", lambda look: p.ways(look, "Hero/*"), what="story after the fight")
    p.picture("after-the-fight")
