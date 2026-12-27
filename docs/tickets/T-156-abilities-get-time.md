## T-156 Abilities get the time they need

**User:** Sees a great ability unfold blow by blow, and each blow counts

**Lane:** serial

**Read:** This file, `docs/MOTION.md` ("Into the app"), `docs/ABILITIES.md`, rulings R6, R86, R87, R88, R91, R92, `tools/balance/README.md`, `docs/POWER_PLAN.md`

**Borrows:** Lengths and rhythm measured from the recordings; `hits` with shares, which the sim knows already

**Owns:** `config/skills.json`, `config/combat.json`, `config/schemas/combat.schema.json`, `tools/balance/`

**Stays out of:** `sim/`, `server/`, `client/`, the strength of an ability

**Blocked by:** T-128, T-155

**Done when:**
1. Spans for length and number of hits by kind of ability stand in the config, first values: basic 15 ticks and 1 hit, Skill 45 and 1 to 3, Arts 80 and 3 to 8, True Arts 80 and 2 to 6, Super Arts 150 and 6 to 12; outside of them the validator refuses → `ConfigValidatorTests.TimesOfAbilities`
2. u01 has exactly the ticks and shares of `docs/MOTION.md`; every other unit of today gets a rhythm of its own by role (light hands many small, heavy ones few large) → `ConfigValidatorTests.ShippedConfigIsValid`
3. The shares add up to 10000 and an ability does the same whole damage as before when nothing interrupts it → `SkillTimeTests.SameWhole`
4. What a hit gives (gauge, break, effects that count hits) does not grow with the number of hits: shared out, or given once → `SkillTimeTests.NoGiftForManyHits`
5. Measured before and after, written down: length of fights, use of Skill and Arts, hits lost to stun and death, share of each role; all limits of the balance tool hold again → `scripts/check.sh`
6. A fight against a usual boss is won in the same span of time as before, within a tenth; if not, the length gives way first and the strength last → `BalanceTests.PaceStays`

**Must-hold:** 3, 4, 5

**Notes:** No code of the sim. If one point cannot be met with config alone, stop and report with numbers. The economy report is written anew when an income changes.
