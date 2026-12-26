## T-079 Units, equipment and growing

**User:** Builds a team and sees it grow

**Lane:** parallel

**Read:** This file, `docs/REFERENCE_TOUR.md` (the measures) and the recording it names, at the seconds of these screens. Spec 7 and 8. Rulings that apply:

- R59: The build of every screen follows the recording one to one, the pictures are ours
- R58: One plain look now. The look itself comes in T-076
- R28, R30: Look, never copy. The reference stays outside the repo
- R8: Client logic is plain C# compiled and tested by `dotnet` too. Unity runs after the merge

**Borrows:** Parts and tokens of T-040, the net code of T-007

**Owns:** `client/Assets/Game/Units/` `client/Assets/Game/Equip/`

**Stays out of:** `client/Assets/Game/Menu/`

**Blocked by:** T-077

**Done when:**
1. Team page: four figures, teams by swipe, Auto team, save and load → `TeamScreenTests.Teams`
2. Equipment in the four columns of the fight, Auto equip, Reset, Finish → `EquipScreenTests.Columns`
3. List with five a row, filters, search, favourites, 1,000 units without a stutter → `UnitListTests.Filters`, `UnitListTests.Thousand`
4. Unit page with art, values, kit → `UnitPageTests.Kit`
5. Enhance, evolve, limit break, Luck, and enhancing items: material grid, old and new values, the button says what is missing, then the values run up → `GrowScreenTests.EveryStep`
6. Selling and using up ask first and cannot take what is locked or worn → `GrowScreenTests.NothingByMistake`
7. Captures, each beside its second of the recording, outside the repo: every part has its partner in the same place, and no picture, frame or word is theirs → `client/Assets/Game/Units/README.md`

**Must-hold:** none

**Notes:** Selling is `Selling/` of T-084, items only (R61). Texts in a file of its own, see T-077. "Use what I have" fills the places for material and changes nothing before the main button. Everything of value is decided by the server; the screen asks and shows (law 1). Words only from `/strings`. A feature that is switched off or not unlocked says so in the words of the server. A thing of the recording that we do not have gets no button, its place stays free.
