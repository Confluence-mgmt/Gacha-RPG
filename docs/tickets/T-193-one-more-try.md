## T-193 One more try after a defeat

**User:** I lost by a hair, pay 5 crystals, and my team stands up again

**Lane:** serial

**Read:** This file, spec 6.1 (Continue: 5 crystals, full heal, the price never rises, the bonus goals fail), `server/Game.Server/Battles/README.md` line 170, T-021, T-052, R11, `server/README.md`

**Borrows:** The page exists in the overlay (`AskToContinue`), nobody answers it

**Owns:** `server/Game.Server/Battles/`, `shared/Game.Contracts/Battles/`, `client/Assets/Game/BattleOverlay/`, `client/Assets/Game/Quests/`, the rule in `sim/` if the sim cannot do it yet

**Stays out of:** fights together and the arena: there is no continuing

**Blocked by:** T-074, T-188, T-190, T-198, T-199, T-201, T-208, T-210, T-216, T-219, T-221, T-236, T-246, T-252, T-258, T-261, T-267, T-273, T-274

**Done when:**
1. The server takes the crystals once, writes the continuing into the inputs, and its check of the fight comes to the same end → `ContinueTests.PaidOnceAndChecked`
2. Killed at any point: paid means continued, never paid without it → `ContinueTests.KilledAnywhere`
3. The price, what one has and "no" stand equally clear; no countdown that pushes → `ContinuePageTests`
4. Only where the spec allows it, and only as often → `ContinueTests.WhereAndHowOften`

**Must-hold:** none

**Notes:** Found on 28 December 2026 by comparing the spec with the app: nothing covered it. Strict (R11): it costs crystals. T-148 comes after it.

**From the reviews of T-074:** rooms and the line check `RoomsVersion` before `SimVersion`, though `Battles/README.md` says the sim goes first: an old app then reads "close and restart" and not "update". A defeat cut by an update reads "We came to another end than your phone", which is not true there; an Arena fight taken back after its time ran out says nothing to the player.
