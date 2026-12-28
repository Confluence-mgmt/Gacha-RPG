"""briefs.md out of roster.json, so that text and table cannot drift apart.   python3 art-src/outlines/briefs.py"""
import json
from pathlib import Path

HERE = Path(__file__).resolve().parent


def written():
    told = json.loads((HERE / "roster.json").read_text(encoding="utf-8"))
    units = told["units"]
    out = ["# Who the 23 are, one brief each", "",
           "Written by `briefs.py` from `roster.json`: change it there. How the shapes are made and tested: `README.md`, `docs/style/outline-test.md`.",
           "Each hero is one idea taken from the kit, seen as a black shape before a word is read. All look to the left. Pictures: `sheet.png`.", "",
           "**For whoever paints them:** `docs/ART_NORTH_STAR.md` binds. This page says who somebody is; colours, hands and sides go into the hero's card. "
           "About 70% of a figure is calm, detail sits only at the three places named here. Age, face and body are chosen so that no two heads could be swapped.", "",
           "The first ten have approved figures (R70, R86) and kits (`docs/tickets/first-ten.md`): their shape **is** that figure, filled black, and nothing about it is new. "
           "The other thirteen have only their line in section 21 of the spec; their weapons and looks are proposed here.", "",
           "## At a glance", "", "| | Hero | Big idea | Body | Age | Face |", "|---|---|---|---|---|---|"]
    out += [f"| {u['id']} | {u['name']} | {u['idea']} | {u['body']} | {u['years']}, {u['age']} | {u['face']} |" for u in units]
    for title, key in (("Bodies", "bodies"), ("Age groups", "ages"), ("Faces", "faces")):
        out += ["", f"**{title}:** " + "; ".join(f"{k} ({v})" for k, v in told[key].items()) + "."]
    for u in units:
        out += ["", f"## {u['id']} {u['name']}", "", f"{u['element']}. {u['who'][0].upper() + u['who'][1:]}, {u['years']}. {u['role'].capitalize()}. ![]({'shapes/' + u['id'] + '.png'})", "",
                "| | |", "|---|---|", f"| In the fight | {u['kit']} |", f"| **One big idea** | **{u['idea']}** |", f"| The shape | {u['shape']} |",
                f"| Body, face | {u['body'].capitalize()}: {told['bodies'][u['body']]}. {u['face'].capitalize()}: {told['faces'][u['face']]} |",
                f"| Clothes | {u['clothes']} |", f"| Hands | {u['hands']} |", f"| Detail sits at | {u['busy']}; all else is calm |",
                f"| On one side only, and why | {u['one_side']} |", f"| Character | {u['character']} |", f"| Not to be confused | {u['apart']} |"]
    return "\n".join(out) + "\n"


if __name__ == "__main__":
    (HERE / "briefs.md").write_text(written(), encoding="utf-8")
