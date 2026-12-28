# The outline test (T-041, add-on 9.1)

**The question:** can one tell all 23 heroes apart as black shapes? Wanted: whoever has seen each once names at least 20 of 23.

**Look at:** `art-src/outlines/sheet.png` (all, large, with names), `art-src/outlines/row.png` (one row, a normal hero 120 pixels high). Who they are: `art-src/outlines/briefs.md`.

## Result

Round 5 saw the pictures as they are now.

| Round | Judge saw | Named right | Pictures |
|---|---|---|---|
| 1 | each once with its name, then all mixed, mirrored, 120 pixels | 23, 23, 23 | all 22 newly drawn |
| 2 | the same at **60 pixels** | 23, 23, 23 | repaired |
| 2 | **never a name on a picture**: one sentence for each hero, 120 pixels | 23, 23, 23; without elimination 20, 22, 21 | repaired |
| 3 | as round 1, at 60 pixels | 23, 23, 23 | repaired |
| 4 | as round 1, at 60 pixels | 23, 23, 23 | the first ten are their approved figures |
| 4 | one sentence for each hero, 120 pixels | 21; without elimination 20 (Kaeda and Veska taken for each other) | the same |
| 5 | as round 1, at 60 pixels | 23 (one judge) | final |

**What the numbers do not prove.** The judges are machines and still had the named sheet before them while they answered. They said so themselves: that is telling apart, not remembering. The lines with sentences are the stricter ones. **No person has taken the test yet, and the person has the last word.** To do it by hand: `python3 art-src/outlines/draw.py --cards <new folder> 120 1`, look at `seen.png` once, wait a while, then name `first.png` and `second.png`.

## What was redesigned or repaired

| Hero | Seen | Now |
|---|---|---|
| u02 to u05, u07, u08, u10, u14, u15 | Drawn anew by this ticket, though the person had approved their figures | The approved figures, filled black |
| u01 Kaeda | Blade, hair and shoulder one lump | A thin light between blade and hair, nothing redrawn |
| u09 Isolde | Umbrella and bag: too near to a known figure | Half a giant shell, no bag |
| u11 Wren | Drum and mallets beside u06 with gong and striker, 15% | A long horn with an open mouth, the elbow hangs |
| u21 Dagny | Anvil "like an axe", arms lost in the hair | Anvil upright, held out to the side, the other fist before her |
| u06 Tamsin | Notched gong "like a cog", striker beside the fist | Round with a hammered ring, striker through the fist |
| u18 Orsk | Claw hand, no face | A thick simple hand, the muzzle of an ox |
| u19 Fenwick | Beard, arm and rod like a trunk | Arm low, light under the chin, a fist |
| u22 Kip | String into the skull, bow on the leg | Bow far out, string free |
| u12 Moss, u20 Lumi | "No face" (a judge of the bodies, seen large) | Brow, nose and beard; wings behind her, face free |

## What stays open

- **Kaeda** is still the shape that says least: judges read her blade as an axe or a wedge. Beside a sentence instead of a name she is taken for Veska, who also has long hair, a torn coat and a broad sword. White against black tells them apart in colour, as `art-src/style.md` wants.
- **The thing in the hand carries most of them.** Without it Maren, Oriel and Halden would be hard to tell apart (10 to 15%, the likeliest pair). Colour and face have to help there.
- Halden's ring reads as a halo before it reads as a dial; the marks of the hours are inside the figure and do not show in black.
- Pell's ball shows a spiked ball, not a seal (R86 decided the ball). Isolde's shell can be taken for a fan at first sight.
- Judges named types that some are near to (a small fighter with an oversized sword, an ox man, a lion fighter), never as a copy. Watch them when they are painted.

## Range and shape, checked by script

7 faces, 5 age groups, 12 bodies; no two share face, age group and body (`outline_roster_range`). Each shape is one connected piece; the thirteen posed bodies have ink along trunk, arms and legs; the ten cover at least 97% of their approved figure and go at most 3% beyond it. `art-src/outlines/tests/test_outlines.py`.
