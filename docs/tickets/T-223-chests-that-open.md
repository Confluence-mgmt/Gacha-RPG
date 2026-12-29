## T-223 Chests that open

**User:** Opening chests and taking rewards is a small celebration

**Lane:** serial

**Read:** This file, `docs/REFERENCE_TOUR.md` (results), R59, R85

**Borrows:** What is there: the kit, the players, the show of hits

**Owns:** `client/Assets/Game/Results/`, `client/Assets/Game/Menu/Logic/RewardFlight.cs`

**Stays out of:** any purchase, the rules of the fight, the server

**Blocked by:** T-206, T-235

**Done when:**
1. `ChestsBounceAndFlash`: chests fall .1 s apart with a small bounce, open with a small flash, then show what was in them
2. Reward icons fly one after another (.05 s apart) in a bow, and the counter lights up as each arrives and counts up
3. A tap still skips all of it, and nothing waits longer than before
4. The light limits of R85 hold
5. A defeat leads somewhere: next to the reason stands a button to the page that helps (Units, Equipment)

**Must-hold:** 1, 3

**Notes:** Free. Film seconds 160.5 and 256.8 to 258.7.

From T-238 (29 December): a fight during an event brings event goods (Rope Strands), and neither page of the result says so: show them.
