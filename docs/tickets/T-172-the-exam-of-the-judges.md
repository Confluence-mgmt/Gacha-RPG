## T-172 The judges of pictures pass an exam

**User:** A bad picture is caught before I see it

**Lane:** parallel

**Read:** `docs/ART_NORTH_STAR.md` (step 5), `docs/ART_EVIDENCE.md` ("Our own pictures", "Judges"), `docs/addons/VISUAL.md`, rulings R95, R96

**Borrows:** Pillow and NumPy, our own paid pictures

**Owns:** `tools/art/judge/`

**Stays out of:** buying anything, changing a picture in `art-src/`

**Blocked by:** none

**Done when:**
1. A script plants 30 faults in sound pictures, each beside its sound twin, with seams nobody sees: an iris moved or recoloured, a finger more or less, a hand too large, a knee painted away, a part on the other side, a forearm too long → `test_planted_faults`
2. Hue of the eyes and "what changed outside the spot" are measured → `test_script_checks`
3. The parts are cut out, enlarged and laid beside the same part of the measure by one command → `test_parts`
4. The questions to observers and the rules that decide stand in one file each; the exam is shuffled, blind and split by family, and pictures used for writing questions do not count → `test_the_exam_is_fair`
5. The exam was held with fresh observers. The result stands in the README by kind of fault, passed or not, gaze apart → `tools/art/judge/README.md`

**Must-hold:** 1

**Notes:** The first try is in `ART_EVIDENCE.md`: asked for an opinion, a judge passed three of four refused pictures. If gaze or hands fail the exam, say so: then the person stays the only judge of them, and the page says that.
