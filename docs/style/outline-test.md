# The outline test (T-041, add-on 9.1)

**The question:** can one tell all 23 heroes apart as black shapes? Wanted: whoever has seen each once names at least 20 of 23.

**Look at:** `art-src/outlines/sheet.png` (all, large, with names), `art-src/outlines/row.png` (one row, a normal hero 120 pixels high). Who they are: `art-src/outlines/briefs.md`.

## Result

| Round | Judge saw | Named right | State of the pictures |
|---|---|---|---|
| 1 | each once with its name, then all mixed, mirrored, 120 pixels | 23, 23, 23 | first |
| 2 | the same at **60 pixels** | 23, 23, 23 | second |
| 2 | **never the names on a picture**: one sentence for each hero, 120 pixels | 23, 23, 23 right; 20, 22 and 21 without help from what was left over | second |
| 3 | as round 2, first line | 23, 23, 23 | third |

After round 3 two spots were repaired and not judged again: a stray loop of line at u10 is gone, and the hand of u14 on his spear can be seen.

Every judge was a fresh one, saw only pictures and knew nothing of the project.

**What the numbers do not prove.** The judges are machines and still had the named sheet before them while they answered. They said so themselves: that is telling apart, not remembering. The line without names is the stricter one. **No person has taken the test yet, and the person has the last word.** To do it by hand: `python3 art-src/outlines/draw.py --cards <new folder> 120 1`, look at `seen.png` once, wait a while, then name `first.png` and `second.png`.

## What was redesigned because of it

| Hero | Seen | Now |
|---|---|---|
| u09 Isolde | Umbrella and bag: one judge saw one particular nanny of the films, "strong" | Half a giant shell as the barrier, no bag |
| u11 Wren | Drum and mallets beside u06 with gong and striker: "both drummers", 15% | A horn longer than he is |
| u04 Rusk, u10 Garrick | The same mane blown back, 8 to 20% | Rusk: a wheel of a mane and a muzzle. Garrick: a few broad tufts, a second barb |
| u21 Dagny | Anvil "like an axe, a broken key" | The anvil stands upright on its pole |
| u06 Tamsin | Notched gong "like a cog" | Round, with one hammered ring |
| u20 Lumi | Bowl and hands a knot before her face | Held out, free of the face |
| u03 Veska, u07 Dorrin | "The blade grows out of her hip", "the shield stands beside him" | Both fists before the hip, a forearm that reaches the shield |

## What stays open

- **Kaeda is the weakest shape of all, said every judge:** blade, hair and shoulder run into one lump, the grip cannot be seen. She is her approved figure, so nothing was changed. A little light between head and blade would do it, should her figure ever be drawn again.
- **The thing in the hand carries most of them.** Without it Maren, Oriel, Halden and Aster would be hard to tell apart. Colour and face have to help there.
- Pell's ball shows a spiked ball, not a seal: the burning strokes on it are light and do not show in black (R86 decided the ball).
- Isolde's shell can still be taken for a fan at first sight.
- Nearest types that the judges named, all "moderate" or weaker, none a copy: a small fighter with an oversized sword (Veska), an ox man (Orsk), a lion fighter (Rusk). Watch them when they are painted.

## Range

7 faces, 5 age groups, 12 bodies; no two share face, age group and body. Checked by `art-src/outlines/tests/test_outlines.py`, test `outline_roster_range`.

The two shapes that cover each other most, feet on the same spot, are u04 and u18: 51% in common, by script.
