## T-215 The painted heroes in the menus

**User:** I see my heroes painted, large and as themselves, wherever I choose, raise or summon them

**Lane:** parallel

**Read:** This file, `docs/ART_NORTH_STAR.md`, `client/Assets/Game/Menu/Logic/Things.cs`, R70, R86, R90, R95, R96

**Borrows:** What is there: the kit, the players, the pictures we own

**Owns:** `client/Assets/Art/Heroes/`, `client/Assets/Game/Menu/Logic/Things.cs`, `client/Assets/Game/Menu/Logic/HeroArt/`

**Stays out of:** any purchase, the server's rules, the Unity picture list and its limits

**Blocked by:** none

**Done when:**
1. The painted pictures of the nine others that we own (`art-src/units/u01/still/`: key_u02, key_u03, key_u04d, key_u05b, key_b4b for u07, key_u08c, key_u10, key_u14, key_u15c) are cut out clean, with no light edge, and laid beside the approved figure of `art-src/units/<unit>/still/pixels/`: same person, same weapon
2. Each is looked at by the list of `docs/ART_NORTH_STAR.md` first; a fault of eyes, hands or legs is named in the report, and that hero is shown only from the hip up, or only the face
3. From each come: whole figure, bust, face. Eyes at the same height and size for all ten
4. Home, unit page, unit list, team, equipment, growing, banner, reveal, results, ranking and friends show the hero's own picture; no hero ever wears another one's -> `EveryHeroIsItself`
5. A hero without a painting keeps the plain picture, and nothing breaks
6. The app grows by at most 25 MB, and Home still opens in time

**Must-hold:** 2, 4, 5

**Notes:** Free: nothing is bought, nothing is generated anew. In the fight the pixel figures of T-212 stand; the menus show painted ones, as in the tour. From round 1 of the test team.

**Exception, 28 December, coordinator:** approved at `64c00a8b`; the pictures themselves are good, the pages around them get 8 to 10 of 14 for layout and missing ground. That is T-216, which must reach 12. Open: Tamsin's own head and bust for the ranking (picture list), the straight tip of u07's left boot.
