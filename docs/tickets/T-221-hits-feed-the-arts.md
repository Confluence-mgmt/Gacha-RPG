## T-221 I see that my hits feed the Arts

**User:** Gold balls fly from the enemy to my heroes, each hit has its number, and I see what an item did

**Lane:** serial

**Read:** This file, `docs/REFERENCE_TOUR.md` (battle), `client/Assets/Game/BattleOverlay/README.md`, R59, R85, R107

**Borrows:** What is there: the kit, the players, the show of hits

**Owns:** `client/Assets/Game/BattleOverlay/`

**Stays out of:** any purchase, the rules of the fight, the server

**Blocked by:** T-219, T-230, T-236, T-257

**Done when:**
1. `EachDropGivesABall`: on `EtherDropped` gold balls leave the enemy, hang a moment and stream to the hero's card, all there within .5 to 1 s; a red ball flies to the boss's portrait when its orb fills. The count has a cap, and nothing is made anew in each frame
2. Digits of a damage number appear one after another (about .3 s in all), one number for each hit, stacked, about 1 s; hits are joined only where the limit of R59 would break
3. Green words over each hero for about 1 s for healing, strengthening and shield, at most two lines, and a stronger burst on all four cards
4. Victory: about eight slow gold rays and two rings, about 1.2 s; no white screen (R85, R87)
5. Nothing covers a number (the test of T-219 stays green)
6. Two fresh blind judges: at least 12 of 14

**Must-hold:** 1, 2, 4

**Notes:** Free. Measured by the tester "Feel" at film seconds 159, 185, 224.9 and 244.
