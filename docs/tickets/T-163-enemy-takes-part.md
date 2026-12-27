## T-163 The enemy takes part

**User:** Sees the giant raise his fist, strike, reel and go down

**Lane:** parallel

**Read:** This file, `docs/MOTION.md` ("Into the app"), `docs/ABILITIES.md`, rulings R6, R86, R87, R88, R91, R92

**Borrows:** The body of T-159

**Owns:** `client/Assets/Game/Motion/Enemy/`

**Stays out of:** `sim/`, `config/`

**Blocked by:** T-159

**Done when:**
1. Stand, struck, on his knee, beaten, wind-up and strike follow the events of the sim; never from one drawing to another without one between → `EnemyTests.Between`
2. Struck by two at once the stronger drawing wins → `EnemyTests.StrongerWins`
3. The warning before a great blow is his wind-up, as long as the sim gives → `EnemyTests.Warning`

**Must-hold:** 1, 3

**Notes:** Drawings of the giant come with T-033.
