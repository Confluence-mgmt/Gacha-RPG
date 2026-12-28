## T-214 A place in every fight

**User:** I fight on painted ground under a painted sky, not on grey

**Lane:** parallel

**Read:** This file, `docs/REFERENCE_TOUR.md` (battle), `client/Assets/Game/BattleView/BattleStage.cs`, R67, R74, R87, R91

**Borrows:** What is there: the kit, the players, the pictures we own

**Owns:** `client/Assets/Game/BattleView/Logic/Places/`, `client/Assets/Art/Places/`

**Stays out of:** any purchase, the server's rules, the Unity picture list and its limits

**Blocked by:** none

**Done when:**
1. Every fight stands on a painted place out of what we own (`art-src/units/menu/still/`: field_a_far2, field_a_mid2, field_a_ground at dusk; field_b_far, field_b_ground by day; not field_a_mid and field_b_mid, they show bells, R74). Which one comes from the stage's data; an unknown one gets a safe default
2. Heroes and enemies stand with their feet on the ground, with shadows, and stay clearer than the place: the measure of R91 holds on each place
3. Far, middle and ground move a little against each other when the camera moves; nothing shimmers
4. A black card with the name of the stage and its stars before the fight, as in the tour, never over the figures
5. The boss without an own figure yet stands as the giant we own (`boss_giant2`), cut out clean, moving by code; other enemies keep their shapes until T-142
6. Memory and size stay inside 19.3 of the spec
7. Two fresh blind judges on three fights: at least 12 of 14, or only enemies' pictures missing

**Must-hold:** 1, 2

**Notes:** Free: nothing is bought. The change in `BattleStage.cs` stays a few lines, because T-179 (PR 274) works in the same file. The tester "Look" gave the fight 2 of 10 and expects 7 from this. From round 1 of the test team.
