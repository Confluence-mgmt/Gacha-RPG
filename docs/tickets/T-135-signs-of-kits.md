## T-135 The fight shows what the kits do

**User:** I see at one look that the tank takes the hits, that Kaeda burns and that a boss has three wounds

**Lane:** parallel

**Read:** This file, `docs/tickets/first-ten.md`, `client/Assets/Game/BattleOverlay/README.md`, design add-on on battle, rulings R59 (5 signs a card, two lines), R25

**Borrows:** The signs of the overlay of today

**Owns:** `client/Assets/Game/BattleOverlay/`

**Stays out of:** `sim/`, `config/`, `client/Assets/Game/BattleView/`

**Blocked by:** T-131, T-133

**Done when:**
1. Signs for cover, barrier with its rest, state with stage and rest, wounds 1 to 3, item speed, resistance down with layers → `OverlayTests.SignOfEveryKind`
2. More than 5 signs: the most important 5, always in the same order → `OverlayTests.FiveSigns`
3. A kind without a sign turns the check red → `OverlayTests.NoKindForgotten`
4. Captures, and a fresh judge names what each sign means (R25) → `docs/style/judge.md`

**Must-hold:** none

**From the last look at T-159 (28 December), take along:** `NoDashGoesBackwards` plays every fourth stage though comment and README say "every stage": play all and leave out blows that a wave change interrupts; a test for the place of the plain sparks (`HitShow.Throw`); arena on a tablet: a blow at an enemy near the edge puts her at x 1296 of 1300 for .4 s (`d_gold_3`); 8 mirror flickers in 240 fights are left.

**From the last review of T-161, tests still missing:** camera and heaviest blow aim at where the enemy is seen, not where he waits; the side is chosen by where she waits; the reset of `_red` in `Clear`.

**From the review of T-132:** `ItemsReady` has no test for its battle text (without its line in `FightWords` it would read "Skill ready 0 s sooner").
