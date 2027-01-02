## T-245 The page of a hero tells who the hero is

**User:** I see the names of the abilities, the level, the class and a large face

**Lane:** serial

**Read:** This file, `docs/tickets/round-2-look.md` (the finds named below, with places and sizes), `docs/POLISH_GUIDE.md`, `docs/KIT.md`, R59, R85, R110, R112

**Borrows:** Pictures we already own and parts the kit already has

**Owns:** `client/Assets/Game/Units/`, `client/Assets/Art/Heroes/`

**Stays out of:** any purchase, rules of growth

**Blocked by:** T-244, T-265, T-267, T-276

**Done when:**
1. Names of Skill, Arts, True Arts and Super Arts stand beside their plates -> `UnitPageTests.EveryAbilityHasItsName`; Ascended is a red plate (find 5)
2. Faces fill their cells in lists, level on the dark foot (find 16)
3. ~~No light behind a painted hero ends in a straight edge, on any page (find 17)~~ Done by T-265: the light was made again and reaches nothing long before the frame ends; all eleven pictures are fully clear at their border (measured 1 January). Held by `CutOutTests.NothingIsOverALimit`, so no second test
4. Teams use their room (find 21). ~~Growing pages (find 20)~~ Done by T-250: bar and material follow the values, and on a tall glass the figure stands further to the front (`TeamStrip.Stage`, "amid")
5. The person's list of 28 December for the team page holds: red for Ascended, level, light of the element, Material list, Crests, Sell -> report with pictures
6. Fresh blind judges (pictures only, before and after in changed order): after is better on every changed page, at least 12 of 14 or only an artist's skin missing
7. The team strip lives on all three pages that show it: each hero plays the idle it has in the fight, started a little apart; a hero without one rises and sinks by 2 pixels; off with the calm setting -> `TeamStripTests.NobodyStandsStill` (`docs/tickets/round-2-feel.md`, find 1); values that may still grow pulse (find 14). Kaeda takes the two of her four that have her standing pose. At least 8 % of the glass is another within 2 s (`docs/pictures/T-245`)

**Must-hold:** 1, 3, 5, 7

**Notes:** Round 2 of the test team, 1 January 2027, on commit a5891a12. The sizes in the finds are starting values: the picture decides.

## Left over from T-244

- (1 January: gone from every page of Equip, Units and the forge. Left are the gifts and missions of Home, Results and the reveal, which belong to T-273, T-274 and T-276.) The old sword sign still stands for copies on the page of a limit break, in the reveal of a summon, in drops, gifts and the tutorial. Use the pictures of T-244 (`Things`) in all of them.
- ~~The banner of the forge has torn flames and a black left half.~~ Cut anew from the same picture, `docs/pictures/T-245/README.md`.
