## T-066 Arts Chain in the fight

**User:** In co-op, Arts of different players right after each other hit harder

**Lane:** serial

**Read:** This file, `sim/README.md`, `sim/Game.Sim/Flow/` and `sim/Game.Sim/Damage/`. Rulings that apply:

- R5: Seconds from config become ticks: seconds x 30
- R23: The view is mirrored in the client only

**Borrows:** nothing new

**Owns:** `sim/Game.Sim/` `sim/Game.Sim.Tests/` `sim/README.md`

**Stays out of:** `config/`, `sim/Game.Sim.FromConfig/`, `shared/`, `server/`, `client/`

**Blocked by:** T-018

**Done when:**
1. Arts, True Arts or Super Arts of ANOTHER player at most the window after the last one: one link more; each link adds its step to the damage of all hits of that action, up to the limit → `ArtsChainTests.LinksAddDamage`
2. The same player inside the window: no bonus, and the chain stays as it was, neither longer nor renewed → `ArtsChainTests.SamePlayerChangesNothing`
3. After the window a new chain begins with no link → `ArtsChainTests.TooLate`, on the last tick inside and the first one outside
4. An Arts counts when it begins to perform, not when it is asked for or while the unit still walks; one that is cancelled before never counted → `ArtsChainTests.CancelledNeverCounts`
5. All three values 0: every fight is the same as before, tick by tick → `ArtsChainTests.OffChangesNothing`, against the stored hashes that are there already
6. The state of the chain is in the hash and in a copy of the battle, and a replay gives the same → `ArtsChainTests.SameHash`
7. An event for the screen with the unit, the number of links and the bonus → `ArtsChainTests.TellsTheScreen`

**Must-hold:** 1, 5, 6

**Notes:** Asked for by the builder of the raid room (T-050), spec 13.3: "Arts from different players within 3 seconds add 10% damage per link, up to 30%". `FlowRules.ArtsChainTicks`, `ArtsChainStepBp`, `ArtsChainMaxBp`. The state holds the player slot, the tick and the links of the last one that counted, and the action keeps its own bonus from the moment it begins to perform. The bonus is one more factor in the ONE damage rule, in whole numbers, and applies to damage only, not to healing or gauge. Two that begin in the same tick: in the fixed order in which the sim goes through the units. Waves, continues and the death of a unit do not break a chain, only time does. The names in config (T-055): `combat.battle.artsChainMs` 3000, `artsChainStepBp` 1000, `artsChainMaxBp` 3000, and `Game.Sim.FromConfig` reads them there.
