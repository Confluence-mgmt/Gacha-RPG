## T-156 Abilities get the time they need

**User:** Sees a great ability unfold blow by blow, and each blow counts

**Lane:** serial

**Read:** This file, `docs/MOTION.md` ("Into the app"), `docs/ABILITIES.md`, rulings R6, R86, R87, R88, R91, R92, `tools/balance/README.md`, `docs/POWER_PLAN.md`

**Borrows:** Lengths and rhythm measured from the recordings; `hits` with shares, which the sim knows already

**Owns:** `config/skills.json`, `config/combat.json`, `config/schemas/combat.schema.json`, `tools/balance/`, `sim/Game.Sim.FromConfig/`, `shared/Game.Config/CombatRules.cs`, `tools/validator/LinkCheck.cs`, `shared/Game.Config.Tests/WholeConfigTests.cs`, `shared/Game.Config.Tests/ConfigValidatorTests.cs`, `sim/Game.Sim.Tests/`

**Stays out of:** the rest of `sim/`, `server/`, `client/`, the strength of an ability

**Blocked by:** T-128, T-155

**Done when:**
1. Spans for length and number of hits by kind of ability stand in the config, first values: basic 15 ticks and 1 hit, Skill 45 and 0 to 3, Arts 80 and 0 or 3 to 8, True Arts 80 and 2 to 6, Super Arts 150 and 6 to 12; outside of them the validator refuses → `ConfigValidatorTests.TimesOfAbilities`
2. u01 has exactly the ticks and shares of `docs/MOTION.md`; every other unit of today gets a rhythm of its own by role (light hands many small, heavy ones few large) → `ConfigValidatorTests.ShippedConfigIsValid`
3. The shares add up to 10000 and an ability does the same whole damage as before when nothing interrupts it → `SkillTimeTests.SameWhole`
4. What a hit gives (gauge, break, effects that count hits) does not grow with the number of hits: shared out, or given once → `SkillTimeTests.NoGiftForManyHits`
5. Measured before and after, written down: length of fights, use of Skill and Arts, hits lost to stun and death, share of each role; all limits of the balance tool hold again → `scripts/check.sh`
6. A fight against a usual boss is won in the same span of time as before, within a tenth; if not, the length gives way first and the strength last → `BalanceTests.PaceStays`
7. What an ability brings besides damage lands with its LAST hit, so that no ability strengthens its own later hits; an ability without hits (heal, shield, revive) brings it at the same tick as before the change, whatever its new length → `SkillTimeTests.EffectsWithTheLastHit`
8. A hero who falls or is stunned before the last hit brings no effect, and that is told in the report with a number: how often it happens in the fights of the balance tool → `SkillTimeTests.CutOffBringsNothing`
9. Left over from the review of PR 165: a fallen unit counts as served while somebody's revive for it is on its way, so two healers never waste one (`sim/Game.Sim/` only there); a fixed fingerprint in a test notices when `OnlyRevives` or another word is always put in; the fallen of the other side never set off a revive; `break_damage_up` on enemies from a skill is refused; the sentence about "twice as often" in `config/README.md` says "on average" → `SkillTimeTests.LeftFrom165`

**Must-hold:** 3, 4, 5, 7

**Notes:** In the sim only the tick at which effects land. Items and enemies get no spans. Recorded fights of an older version are told apart by the version as always. Point 8 replaces nothing: if it happens in more than one of ten uses, stop and report with numbers. The economy report is written anew when an income changes. From T-158: the sim brings the effects of an ability without hits at half of `durationTicks`; when such an ability gets longer, it must still bring them as early as today (R92): a tick of its own, or its length stays. Decided on 27 December: where an ability loses its own buff because that now lands with the last hit, its power is raised so that one whole use does as much as before (within 2 percent). Four rows of `shared/Game.Config.Tests/Sample.cs` granted (lengths and hits only).
