## T-087 Several breaks in one tap

**User:** Gives a unit all its duplicates at once, as in the recording

**Lane:** parallel

**Read:** This file, `server/README.md`, `server/Game.Server/Growth/README.md`, the server part of equipment. Rulings that apply:

- R51: One form for refusals
- R59: The recording takes up to five materials for one break page

**Borrows:** The preview and mark of a single break in `Growth/` and `Equipment/`

**Owns:** `server/Game.Server/Growth/` `server/Game.Server/Equipment/`, their tests, their contracts

**Stays out of:** `client/`, `config/`, `server/Game.Server/Selling/`

**Blocked by:** T-055, T-086

**Done when:**
1. One call breaks a unit up to as often as materials are given, five at most: all or nothing, one change, one mark → `GrowthTests.SeveralBreaks`
2. The same for an item, ten at most → `EquipmentTests.SeveralBreaks`
3. Preview and result come from the same rule, Luck and its cap right after each break → `GrowthTests.SeveralBreaksPreview`
4. A doubled, locked, worn or foreign material refuses the whole call → tests
5. A single break works as before, an old call too → the tests of today

**Must-hold:** 1, 4

**Notes:** Found by T-079: the server takes one material for each call. The screen has places for five and one number that says how many may be filled. Missions count each break.
