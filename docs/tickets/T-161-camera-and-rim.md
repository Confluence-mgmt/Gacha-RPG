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

**Notes:** In a fight together nothing stops (R6). From the review of T-155: "ok" of `tools/motion/check.py` does not mean that a sheet fits the app: there no PLACE outside the core (12% of the field) may be covered by more than 35%. Of the sheets of film 6 above that: skill 8 of 83 pictures, arts 22 of 111, true 14 of 116, super 41 of 206; and up to half of the field flickers more than three times a second. Calm them before they go into the app.
