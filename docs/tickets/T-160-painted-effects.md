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

**Notes:** Other elements use recoloured series until they have their own. From the review of T-155: "ok" of `tools/motion/check.py` does not mean that a sheet fits the app: there no PLACE outside the core (12% of the field) may be covered by more than 35%. Of the sheets of film 6 above that: skill 8 of 83 pictures, arts 22 of 111, true 14 of 116, super 41 of 206; and up to half of the field flickers more than three times a second. Calm them before they go into the app. From T-157 (its README has the way to use it): ask `play.Shows(line, out age)`, never compare `At`; ask `show.Of(i)` anew in each picture; what `show.Leaving(i)` returns is only for painted things; melee heroes walk home in the sim right after `ActionFinished`, so hold the body's place until `tail` (`play.IsFinished`); `pose: "none"` has no drawing; when a wave falls in the middle of an ability its sheet stands up to 3 s: look at it. `gives` for abilities without hits: wording in docs/MOTION.md on claude/T-158-paid (7bd21b5); the reader gets it from a1c603e76a5f1dbe0 after T-157.
