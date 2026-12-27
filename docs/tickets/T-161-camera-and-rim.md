## T-161 Camera, darkness and the dark enemy at a hit

**User:** Feels the great blow and always sees whom it hits

**Lane:** serial

**Read:** This file, `docs/MOTION.md` ("Into the app"), `docs/ABILITIES.md`, rulings R6, R86, R87, R88, R91, R92, `client/Assets/Game/Impact/README.md`

**Borrows:** Impact and the last gate for light (R85)

**Owns:** `client/Assets/Game/Impact/`

**Stays out of:** `sim/`, `config/`

**Blocked by:** T-029, T-098, T-157, T-167

**Done when:**
1. At a hit the enemy is a dark shape with a cool rim, what burns behind him is darker → `RimTests.StandsOut`
2. R91 holds in the crowded fight and in every sheet there is → `LightLimitsTests`
3. Zoom, flood and dark only for the player's own Arts and above, one at a time; every change asks the gate → `CameraTests.OneAtATime`
4. Fewer flashes and less movement in the settings hold here too → `CameraTests.Comfort`

**Must-hold:** 1, 2, 4

**Notes:** In a fight together nothing stops (R6).
