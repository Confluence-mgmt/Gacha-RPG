## T-160 Painted effects for abilities

**User:** Fire that looks painted, not made of little shapes

**Lane:** serial

**Read:** This file, `docs/MOTION.md` ("Into the app"), `docs/ABILITIES.md`, rulings R6, R86, R87, R88, R91, R92, `client/Assets/Game/Effects/README.md`

**Borrows:** The effects, pools and limits of T-029

**Owns:** `client/Assets/Game/Effects/`

**Stays out of:** `sim/`, `config/`

**Blocked by:** T-029, T-157, T-158

**Done when:**
1. The painted series stand in for the small shapes where a sheet names them, before and behind the figures → `PaintedTests.Layers`
2. All measured limits of T-029, R87 and R91 hold with all five elements at once → `LightLimitsTests`
3. Draw calls and memory stay in the budget with four heroes and a boss → `PaintedTests.Budget`

**Must-hold:** 2, 3

**Notes:** Other elements use recoloured series until they have their own.
