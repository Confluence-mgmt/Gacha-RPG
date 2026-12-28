# The 23 as black shapes

Who each hero is, settled before anything is painted (T-041). `sheet.png` is the picture for the person, `row.png` the row at 120 pixels, `briefs.md` one brief for each, `docs/style/outline-test.md` how the test went.

| File | What |
|---|---|
| `roster.json` | Who: name, body, age, face, idea, clothes. **Change it here**, then `python3 art-src/outlines/briefs.py` |
| `units.py` | One function for each hero: pose, hair, clothes, weapon |
| `figure.py` | The body and the drawing tools |
| `draw.py` | All pictures and `facts.json`, about 10 seconds. `--cards` makes the pictures for a judge |
| `shapes.json` | Fingerprints of body shapes that the mannequin does not use yet, same source and commit, CC0 (`docs/BORROWED.md`) |

```bash
python3 art-src/outlines/draw.py                                 # needs numpy and Pillow
python3 -I -m unittest discover -s art-src/outlines/tests -v     # needs nothing
```

**How the other thirteen are made.** The body is our mannequin (T-171): its real body with the proportions of the fight (head about a third), posed by its own solver. So arms, hands, legs and grips are a body's and not drawn. `draw.py` refuses a hero whose hand or foot cannot reach its place. Hair, clothes and weapon are drawn over it. No generator, no money.

**Measures** are rows of the fight: 104 for a normal hero (R77), all in one scale. Specks of light under 13 square rows (5 for the ten) are closed. `facts.json` keeps what was measured: one connected piece, ink along trunk, arms and legs, hands and soles in place.

**The first ten are not drawn here:** each is its approved figure (`units/<unit>/still/pixels/pixels.png`, R70, R86), filled black, its pixel steps smoothed. Only Kaeda got one thing more: a thin light between blade and hair. When a figure is approved anew, run `draw.py`: a test says so.

**For later:** a pose here is a good start for a hero's mannequin, but it is measured only as a black shape. The checks of `tools/art/mannequin` (joints, grip, face) come when his three pictures are briefed.
