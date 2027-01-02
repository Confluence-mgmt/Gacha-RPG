## T-252 A boss arrives, an enemy bursts, a wave rolls in

**User:** I feel it when a boss comes, when an enemy falls and when my item works

**Lane:** serial

**Read:** This file, `docs/tickets/round-2-feel.md` (the finds named below, with file, line and numbers), `docs/POLISH_GUIDE.md`, `docs/REFERENCE_TOUR.md`, R59, R85, R87, R107, R110

**Borrows:** The movements the kit and the fight already have

**Owns:** `client/Assets/Game/BattleView/`, `client/Assets/Game/Motion/`, `client/Assets/Game/Effects/`, `client/Assets/Game/BattleOverlay/`

**Stays out of:** any purchase, the calculation of the fight (not one step changes), Kaeda's film (R98)

**Blocked by:** T-241, T-221, T-223, T-253, T-258, T-264, T-274, T-261, T-285

**Done when:**
1. One circle of light, used for the boss's arrival, the user of an item and the heroes at the start (finds 4, 9, 10)
2. A boss stands alone for half a second before his word (find 4); an ordinary enemy is gone within .35 s with a burst of his element, a boss with a star of light and a slow sinking (find 5)
3. The change of wave runs from left to right and the party walks in (find 7); the stage's name wipes in, not on repeats (find 13)
4. R85, R87 and R107 hold in the worst case: four fall at once while Arts hit -> `FlashTests.ManyFallAtOnce`
5. The hash of today's fights stays; a fight does not take longer than before
6. Fresh blind judges on film strips, before and after in changed order: after is better

**Must-hold:** 4, 5

**Notes:** Round 2 of the test team, 1 January 2027. Our side was read from the code, not seen moving: prove each find before repairing it.
