## T-143 The launch ends at Awakened

**User:** Grows a hero from normal to Awakened and has all three Arts then; nothing in the app speaks of a step that does not exist yet

**Lane:** serial

**Read:** This file, rulings R52, R73, R79, R82, `docs/POWER_PLAN.md` parts 1 and 8, spec 7.2 and 7.3, `config/README.md` on growth, unlocks and the first session

**Borrows:** `closed` with a reason, as banners and events have it; "Awakened is grown, not pulled" in the validator and in the summon

**Owns:** `server/Game.Server/Growth/`, `shared/Game.Contracts/Progress/IProgressService.cs`, `tools/economy/`, `tools/balance/Game.Balance/Party.cs`, `config/units.json`, `config/growth.json`, `config/stages.json`, `config/arena.json`, `config/combat.json`, `config/banners.json`, `config/schemas/stages.schema.json`, `config/README.md`, `shared/Game.Config/Content.cs`, `shared/Game.Config/Enums.cs`, `shared/Game.Config/CombatRules.cs`, `shared/Game.Config/Economy.cs`, `shared/Game.Config/Goods.cs`, `shared/Game.Config/Story.cs`, `sim/Game.Sim.FromConfig/`, `tools/validator/`, `server/Game.Server/Progress/`, `tools/balance/party.json`, `client/Assets/Game/Units/Logic/`, `client/Assets/Game/Menu/Logic/` and the tests of these

**Stays out of:** `sim/Game.Sim/`, kits and names of heroes, chances and prices of banners (T-144), what growing costs (T-145)

**Blocked by:** none

**Done when:**
1. An awakened hero has Super Arts and a gauge of 300 in a fight from config; one that is not awakened has neither → `ConfigToSimTests.AwakenedHasSuperArts`
2. The validator allows `superArts` from Awakened on, and wants it there → `ConfigValidatorTests.AwakenedNeedsSuperArts`
3. All units of the config, the free draw, the reference party and the house teams of the arena end at Awakened, level 90 and 5 breaks → `ConfigValidatorTests.NobodyAboveTheLaunch`
4. The unlock `ascension` stays in the file and is `closed` with a reason; the server refuses the step with a clear code and the app does not show it → `UnlockTests.AscensionIsClosed`
5. The tier, the step, its cost, the saved value 4 in the tables and the slot in the messages still exist: a test grows a hero to Ascended with a config that opens it → `GrowthTests.AscendedStillWorks`
6. An account that already holds an ascended hero loses nothing and can still fight → `GrowthTests.OldAscendedHero`
7. The balance tool holds its limits again, its party ends at Awakened → `scripts/check.sh`

**Must-hold:** 1, 4, 5, 6

**Notes:** Serial and first, because T-128 edits the same places. Rules and config go together: one without the other is not a valid config. In `SetupFromConfig` the Super Arts hang on `Tier.Ascended`, in `LinkCheck` three lines do.
