## T-045 Equipment: wear, enhance, craft

**User:** I equip, strengthen and craft items

**Lane:** parallel

**Read:** This file is enough, with `server/README.md`. The spec sections 8 are copied below. Rulings that apply:

- R9: Server and sim work of Phases 2 to 4 may start before the art gate
- R11: Strict mode: a reviewer and an attacker, both fresh. A real Postgres in the tests

**Borrows:** What is there: the change handler, sessions and test server of T-004, the config types of T-002. Look up how it is usually done before you write it (R19)

**Owns:** `server/Game.Server/Equipment/` `server/Game.Server.Tests/Equipment/` `shared/Game.Contracts/Equipment/` `server/Game.Server/Migrations/0005_*.sql`

**Stays out of:** `config/`, `sim/`, `client/`, the folders of other features. `server/Game.Server/Hosting/` and `Data/`: a feature registers itself

**Blocked by:** T-043

**Done when:**
1. An item goes only into a slot of its type with enough stars → `EquipRulesTests.TypeAndStars`
2. Slots change with breaks as in the example of section 8 → `EquipRulesTests.SlotsGrow`
3. Enhance to 10 and ten breaks: stats, power and cooldown (30% shorter at most) match the config → `EquipRulesTests.Numbers`
4. One item is worn by one unit at a time; two phones at once cannot double it → `EquipmentTests.OneOwner`
5. Craft, enhance and break charge once and give once → `EquipmentTests.ChargesOnce`
6. Worn or locked items are never used up → `EquipmentTests.BlockedItems`

**Already on main (PR 27):** the pure rules in `server/Game.Server/Equipment/` with their tests. What is left: contract, service, storage and the attack review. `Equip` throws when the item and the list of owned items disagree, so read both under the same lock.

**Must-hold:** 4, 5

**Notes:** Read `server/README.md` first: it is the way every call that changes something works here (one change, one transaction, request ids, lock order, migrations). Every price, chance and limit comes from `/config`; is a value missing there, use it behind the config type and name it in the report, do not edit `config/`. Rules are pure C# without a database where possible, tested alone; the service around them is thin. Take the migration number given here. Migration number: 0005. Calls: `Equip`, `Enhance`, `LimitBreakItem`, `Craft`.

**Tags in the spec:** [GS] build as written. [OURS] build it, the number may be tuned in config. [CHECK] build it behind a config value.

---

# Copied from docs/GACHA_RPG_SPEC.md, version 3.0

#### 2. Laws

Breaking one of these makes the game wrong, not just unfinished. Each has an automated test.

1. **The server decides everything of value.** Rolls, drops, currency, ownership, battle results. The phone shows and asks.
2. **Combat code exists once.** `Game.Sim` runs in the app and on the server. Nobody writes a second version.
3. **Same input, same result.** The same seed and the same player inputs give the same battle on every device.
4. **No balance number in code.** Every tunable number lives in `/config` and is checked by a validator.
5. **Nothing is granted or charged twice.** Every request that changes something carries a request id. A repeat returns the first answer.
6. **The odds shown are the odds rolled.** The odds screen and the roller read the same config. A test proves it.
7. **No GS files, ever.** No GS art, sound, story text, screenshots or extracted data in the repo, in AI prompts, or as AI reference images. GS terms are allowed only in the strings file, until Phase 9.
8. **Every generated asset has a record.** Tool, model, prompt, date, licence terms, and what a person changed (15.8).

#### 8. Equipment

- 3 slots per unit. **Each slot has a type and a star limit** [GS]. Types: Physical, Magic, Defense, Heal, Support.
- Example [GS]: starts Magic 5★, Heal 3★, Support 2★. At full Limit Break: Magic 5★, Heal 5★, Support 4★.
- An item goes only in a slot of its type with enough stars.
- Every item has an active ability with a cooldown, and small stats.
- Enhance to **level 10** with daily materials [GS]. Raises stats and the ability's strength.
- **Limit Break an item 10 times** with copies, or with a stone of its type [GS]. Only the cooldown changes: down 3% per break, so 30% at most [OURS].
- Get items from the equipment banner, Giant Bosses, events, and crafting after Chapter 1.
- Rarity power: 3★ is 60% of 5★, 4★ is 80%.

**5★ budget:** one of: 6,000 to 9,000% damage, a 25% team heal, 30% protection for 10 s, 10 gauge to all, or a strong 15 s debuff. Cooldown 30 to 40 s.

True Weapons, fused items and crests come after launch.

#### 23. Edge cases that apply

**Growth.** Fusing a locked, equipped or team unit: blocked with the reason. Level overflow: extra XP is returned as XP items. Double tap: one upgrade.
