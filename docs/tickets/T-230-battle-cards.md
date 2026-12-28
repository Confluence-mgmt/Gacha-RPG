## T-230 The cards, the gauge and the item buttons of the fight

**User:** My heroes' faces fill their cards, the Arts gauge is a thing I want to fill, and each item shows itself

**Lane:** serial

**Read:** This file, `docs/REFERENCE_TOUR.md`, R110, R112

**Borrows:** What is there; pictures and sounds a person delivers later take the place of ours without a change in code

**Owns:** `client/Assets/Game/BattleOverlay/`

**Stays out of:** any purchase

**Blocked by:** T-219

**Done when:**
1. `FacesFillTheCard`: the painting is cut tight on the face, from the top of the hair to the chin or collar, eyes in the upper half, for all ten heroes, from a point set once for each hero
2. `TheGaugeHasThreeStates`: the frame of the card itself is the Arts gauge: it grows metal, then gold, then flares at Arts, True Arts and Super Arts, each with its own form, movement and word; no plain yellow bar. The skill has a small bar of its own with its word
3. `ItemButtonsShowTheItem`: the item large at the right, cut by the edge, its name over it, color of its element when ready, dark with a bar when not, target sign top left
4. States sit over the foot of the picture, health is a number in italics with a bar
5. Every picture lies in its own file with a name, a size and a safe area (T-233), so that an artist can replace it
6. Two fresh blind judges beside the same moment of the recording: at least 12 of 14, or only the artist's pictures missing

**Must-hold:** 1, 2, 3

**Notes:** The person, 28 December: our Arts bar is "a really boring yellow bar", the face in the card "too zoomed out", the item buttons beside the recording random. Measured places: `docs/REFERENCE_TOUR.md`, fight. R85 holds.
