# Config: every number in the game

One schema for each file in `schemas/`. Code never holds a balance number: it reads one from here.

**Check it:** `dotnet run --project tools/validator` (also part of `scripts/check.sh`). It names the file, the row and the
reason. Add `-- config --final-art` to refuse placeholder art too (Phase 8).

**Changed a number?** Write `tools/economy/REPORT.md` again too: `tools/economy/README.md` says how.

## Units: the end of the name says it

| Name ends in | Means | Example |
|---|---|---|
| `Bp` | Basis points, 10,000 = 100%. A multiplier is the whole factor: x1.25 is 12,500 | `criticalBp` |
| `Ms` | Milliseconds, in steps of 100 so that they are whole ticks. Ticks = ms x 30 / 1,000 | `orbMs` |
| `Tick`, `Ticks` | Ticks of the battle, 30 in a second. For the moment of a hit | `atTick` |
| `Milli` | 1/1,000 of a field unit. The field is 20,000 wide and 4,000 deep | `xMilli` |
| `MilliPerSecond` | 1/1,000 per second: of a field unit when moving, of a gauge point for generators (1,500 = 1.5 a second) | `gaugeMilliPerSecond` |
| nothing | A plain count: gauge points, health, attack, break value, crystals | `gaugeCost` |

Ids and fixed words are plain `snake_case` that no player sees (`true_arts`, `no_ailment`). Names for players are in `/strings`.

## Who reads what in a battle

| Module | Reads |
|---|---|
| Movement | `combat.movement`, `skills.area`, `skills.reachMilli`, `enemies.halfWidthMilli`, `battle.partyPlaces` |
| Damage | `combat.damage`, `combat.elements`, `skills.powerBp`, `skills.element` |
| Gauge | `combat.gauge`, `combat.ether`, `actions.*.gaugeCost`, effects `gauge_per_second` and `gauge_gift` |
| Break | `bosses.rules`, one boss in `bosses.bosses`, `skills.breakValue`. The bonus on a Broken target is `combat.damage.brokenBp` |
| Status | `status.rules`, `status.effects`, `effects` |
| Auto | `combat.auto` |
| Battle | `combat.battle`, `combat.actions`, `stages`. `combat.cutIn` is for the display only |

- `combat.actions.*.powerBp`, `cooldownMs` and `breakValue` are the span a row in `skills` must stay in. The validator
  uses them, not the battle. A row with no damage or no break is always fine.
- `combat.gauge.targetMilliPerSecond` is a goal for the balance bot, not a rule of the battle. It is what generators and
  passives give one unit in a second, without orbs and gifts (ruling R49). `difficulty.points.gauge` says which goal holds at which level.
- `combat.actions.healBp` is the span of every `heal` that comes at once, also for the validator only. One with `durationMs`
  pays each second, and on a passive also one without: that goes on for the whole fight. For both `combat.actions.healPerSecondBp` holds, and what one with
  `durationMs` pays in all may not be more than the most of `healBp`. An enemy may be at most as wide as the field.
- The validator also makes every unit, item, enemy, boss and stage once with the code of the battle (`SetupFromConfig.Refusals`). So a
  rule that stands there needs no second one in the validator.
- `combat.difficulty`, `skills.healthShareBp`, `enemies.kind`, `enemies.level` and `stages.level` are for the balance tool only.
- Status on a boss: `bossCasterAttackPerSecondBp` takes the place of `maxHealthPerSecondBp`.
- `durationMs: null` in `status` lasts until cleansed. An effect without `durationMs` uses the time in `status`, happens at
  once, or lasts as long as its passive.
- `effects.onlyElement`, `onlyRace`: only units of that element or race get it (ruling R33). `element` and `race` say what it is against
  or for which hits, these two say who has it.
- **`effects` that need a certain place.** `taunt` needs `durationMs` like a buff, and like `cooldown_cut` it is for allies or `self`. `revive` is for allies.
  `spend_health` is for `self`. `break_damage` is for `hit` or `enemies`, and one alone never empties the smallest `breakBar` of a boss. These, without `taunt`, cannot stand on a passive that is always there. `break_bar_cut` can stand
  only there, for `enemies`. `break_damage_taken_up` is for `hit` or `enemies`, `break_damage_up`, `healing_up`, `heal` and `atk_up` for the own side. Enemies have none
  of the three for break: units have no bar. The loading refuses the rest, because it would do nothing and nobody would be told.
- **A passive with a moment** (`skills.when`, for the kind `passive` only): `ally_fell`, `self_fell` or `was_hit`. All its effects come then, not at the start
  of the fight, so a passive that is partly always there is two rows. They are written like those of an action: a buff needs `durationMs`, a heal without it is at
  once, `revive`, `spend_health` and `break_damage` may stand there. `oncePerFight`: once in a fight. `revive` needs it, or the team would never fall. With `self_fell` nothing
  is for `self`, `cover` does nothing, and `revive` is for `other_allies`. No `cooldown_cut`. `was_hit` pays once for each action of an enemy. What counts as which moment: `sim/README.md`.
- **`onlyIf`** on an entry of `skills.effects` (T-129): it comes, or counts, only if this holds. `when` is something else: the moment of a passive. One question for each entry, `is`:
  `own_health_at_least`, `own_health_under`, `enemy_health_under` with `healthBp`; `enemy_has_status` with `status` and, if it has levels, `level` or above; `no_ailment`, `enemy_broken`,
  `critical` (a hit of this action was) and `first_use` (of this ability in the fight; the one in `inStance` has a first use of its own). "Own" is always the unit whose ability it is, also when the team gets the bonus. The same words in `auto.conditions` mean the same.
  A bonus (every kind that raises or lowers a value while it lasts, such as `atk_up`, `mitigation`, `status_resistance_up`) with a question about oneself counts while it holds; one for the own side with a question about the enemy counts against such enemies only, and must be one
  that makes hits stronger. Everything else is asked once, when it comes. "At half health or less" is `enemy_health_under` 5001. A bonus that asks adds to one that does not, also when neither stacks.
  Refused: on `revive`, `stance` and `stance_up`; a question about oneself with `self_fell`; anything but a bonus on a passive that is always there; `critical` and `first_use` on a passive.
- **The state of a unit** (T-131), such as Kaeda's burning blade. An effect `stance` with `durationMs`, for `self`, brings the unit into it, and `stance_up` lifts it to stage 2 on the
  same clock. Both stand on an ability or on a passive with a moment. `skills.inStance` names the row that takes the place of this one while the state runs: of the same kind, so on the same
  button for the same gauge. `stage` (1 or 2) on an entry of `skills.effects`: it comes only in the state, at this stage or above. On a passive that is always there it is for `self` and holds as
  long as the state. An ability that begins a state may do without hits, also where its kind always has some; give it hits and `powerBp` and the first use does damage too. Its effects come halfway
  through then. Items and enemies have no state. Refused: whatever asks for a state or a stage that the unit has no way to reach. An example: `ConfigValidatorTests.AStateOfAUnit`.
- `combat.actions.*.durationTicks` and `hits` say how long an ability of the kind lasts and how many hits it has, if it has any (ruling R92, measured in
  `docs/MOTION.md`; 30 ticks are a second). Items and enemies have no such spans. `effectsAtTick`: when an ability without hits brings its effects; 12 and 19 are the
  ticks from before the abilities got longer, so a heal comes as early as then. A kind without this key always hits.
- What an action brings besides damage, for whoever is hit and for all others, comes **with its last hit**. Whoever falls or is stunned before it brings nothing.
- `cooldown_cut` is for a skill, Arts or an item, not for a basic attack and not for enemies. **All that the worst team can cut together is at most half of
  the cooldown** of each skill (`tools/validator/CooldownCheck.cs`): four units, each with its skill, one kind of Arts and three items, each once. So
  skills of the same length come at most twice as often as written on average. A slow one with a big cut of its own beside three fast ones comes up to about 2.5 times as
  often, reckoned with cooldowns from 10 to 18 s (about 2.2 times with 13 to 16 s) and with Arts and items once in each cooldown.
- **Faster items** (T-132). `equipment_speed_up` with `amountBp`: the cooldowns of all items of whoever gets it run so much faster, with `equipmentType` only those of items of that type. It works on items
  that wait already and ends with its time. All that a unit has adds up to `combat.actions.equipmentSpeedUpMaxBp` at most, and one alone may not be above it. `equipment_ready`: all items of the unit are
  ready again, for `self`, **once in a fight** however often it comes; a use in which no item was waiting does not count. It stands on an ability or on a passive with a moment. Neither touches the skill, and
  enemies have neither. Where an effect makes items faster, an item with `cooldown_cut` counts above as often as it can be used in that time at the highest speed.
- **A bonus that grows** (T-133). `mostAtHealthBp` on a bonus: it is worth nothing while the unit it comes from is unhurt and `amountBp` when that has this share of its health left, or less, in a
  straight line. 7500 with 3000 is "up to 75%, all of it at 30% health". It adds to a bonus that does not grow; two that grow do not add, the larger one counts. Not for `super_critical`.
- **Layers.** `maxStacks` with `stacks: true`: so many of this row on one unit, whoever brings them; one more takes the place of the oldest. For bonuses, barriers and what is healed or paid each second.
  With `onlyIf` each question has its own layers.
- **`thisAction: true`** on a bonus: it counts for every hit of the ability it stands on, from the first, and for nothing else. For `self`, without `durationMs`, with `chanceBp` 10000, on an ability or item with
  damage. Only bonuses that make hits stronger, and `onlyIf` only about the enemy. It adds to what the unit has. "Surely critical" is `critical_up` 10000; critical resistance is taken off, so give more to beat it.
- **`heal_by_damage`**: that share of the damage a unit does comes back as its health, at most `combat.actions.healByDamageMaxBp` of its health for one action, however many hits and enemies. What a barrier
  swallows is no damage done. With `onlyIf` about the enemy it counts against such enemies only.
- **`spend_health` with `durationMs`** is a price each second: `amountBp` of the most health, never the last point. Like the one at once it is for `self` and not for a passive that is always there.
- Target `other_allies`: all allies but the one who acts. `ally` of a `revive` is one who is down.
- `break_bar_cut`: every enemy with a break bar arrives with a shorter one, **once in a fight for each boss**, whoever brings it: two units
  with it do not add up, the first one in the team counts. Never the last point. When the bar comes back after Broken it is whole. `raidAmountBp` holds in place of `amountBp`
  in a stage with a boss of the kind `weekly_raid`.
- `skills.reachMilli`: how far the action reaches. Without it: `meleeReachMilli`, or `rangedHoldMaxMilli` for ranged and floating ones.
  Those keep `rangedHoldMinMilli` away, so a shorter reach is refused, also on an item, because anybody may wear it.
- `enemies.halfWidthMilli`: half the width of the body. **Reach goes from edge to edge, but an area lies around the middle of its
  target.** So beside a wide giant a box never reaches the others: a giant stands alone in its wave. Units of players are points.
- An enemy has at most one skill without `cooldownMs` (its normal attack) and four with one. The big attack stands in `bosses`.
- `battle.partyPlaces`: where the units start, in the order of the party. `battle.passivesBeforeAwakening`: a 5-star copy has that many
  of its passives, all of them from awakening on.
- `damage.artsDamageUpOn`, `damage.criticalDamageUpOnSuper`: which Arts "Arts damage up" counts for, and whether critical damage up
  counts for a super critical too (ruling R29).
- `movement.depthMatters: false`: the row is ignored. An area then hits everything its width reaches, at any depth.
- `damage.criticalDamageUpAdds`: true adds the bonus to the critical value (1.25 + 0.30 = 1.55). False multiplies them
  (1.25 x 1.30 = 1.625).
- A row in `skills` with hits always states `element`, `damageType` and `powerBp`. 0 power is allowed.
- `unit.criticalChanceBp` is the chance to land one, `combat.damage.criticalBp` what one multiplies by. Critical resistance is no
  stat of a unit or enemy: it exists only as the effect `critical_resistance_up`.
- `category` on the gauge effect is what counts in battle. `unit.gauge` is only a summary for menus, and the validator refuses a
  unit whose effects say something else.
- `healingReceivedBp` is what is left of a heal. `damageTakenByLevelBp` is added to the "damage taken" bucket.

## `amountBp` in `effects`: a share of what

| Kind | 10,000 is |
|---|---|
| `heal` | The target's max health |
| `barrier` | The caster's max health, fixed at the moment of casting |
| `atk_up`, `atk_down` | The base attack of the unit that has it. All are summed first |
| `def_up`, `def_down` | The base defense of the unit that has it. All are summed first |
| `ignore_def` | The target's defense after buffs |
| `damage_up`, `physical_damage_up`, `magic_damage_up`, `element_damage_up`, `arts_damage_up` | +1.0 in the "damage dealt" bucket, for hits of that kind |
| `killer` | +1.0 in the bucket `damage.killerBucket`, against that `race`. Never against an element: the validator and the loading refuse it |
| `damage_taken_up`, `resistance_down` | +1.0 in the "damage taken" bucket. With `element`: only for hits of it. `resistance_down` may name `damageType` instead, never both |
| `mitigation`, `resistance_up` | -1.0 in the "damage taken" bucket. With `element`: only for hits of it. `resistance_up` may name `damageType` instead, never both |
| `critical_up` | 100 points of critical chance, added to the unit's own |
| `critical_resistance_up` | 100 points taken from the attacker's critical chance |
| `critical_damage_up` | +1.0 on the critical value, see `criticalDamageUpAdds` |
| `status_resistance_up` | 100 points taken from the chance of that `status` to land |
| `revive` | The most health of whoever stands up |
| `spend_health` | The most health of the unit that pays, with `durationMs` each second. It always keeps 1 |
| `break_damage_up` | +1.0 on all break damage that the unit does |
| `break_damage_taken_up` | +1.0 on all break damage that the target takes, times the one above |
| `break_bar_cut` | The whole break bar |
| `healing_up` | +1.0 on every heal that the unit gives, not on those it gets, and not on `heal_by_damage` |
| `heal_by_damage` | All of the damage that goes through |
| `status` | Not read. Damage over time and the rest have their strength in `status.json` |
| `gauge_per_second`, `gauge_gift` | Not read. They use `gaugeMilliPerSecond` and `gauge` |
| `equipment_speed_up` | +1.0 on the speed at which cooldowns of items run: 3,500 lets 1.35 seconds pass in one |
| `cooldown_cut`, `break_damage` | Not read. They use `cooldownMs` and `breakValue`. The first is for the skill, never for items |
| `cleanse`, `cover`, `taunt`, `super_critical`, `equipment_ready` | Not read. They have no strength |

## Numbers the spec's sections 6.1 to 6.9 do not give

- `difficulty.limits`: the 20% on time are from section 6.10, the 2 points on hits, the 40% of stuns and the work of a tick from ticket
  T-019. How often the bot must win (70% on auto, 95% when it plays well), and may win ten levels lower
  (70%), is **ours**. `difficulty.points.gauge`: the words are from section 6.4, which level has which is **ours**.
- `actions.healBp`: 5% to 50%, **ours**. Less nobody sees, and more makes a fight nobody can lose.
- `actions.healPerSecondBp`: 0.1% to 2%, **ours**. The most is what the healer of `docs/tickets/first-ten.md` gives.
- `actions.equipmentSpeedUpMaxBp`: 10,000, so twice as fast at most, from ticket T-132.
- `actions.healByDamageMaxBp`: 500, so 5% of the health, from Garrick in `docs/tickets/first-ten.md`.
- The most of `effects.amountBp` and of `breakValue`, 100,000, is **ours**: far above all we need, and a thousand of them can still be multiplied.
- `actions.superArts.breakValue`: 2,000 to 6,000, **ours**. From the least of the step below to half as much again as its most.
- `auto.newUnitSlots`: what a new unit does on auto, for each kind of slot (ruling R48, measured: `tools/balance/README.md`). It goes
  before `newUnitSetting`, which is the word of the spec for all slots and holds only in versions without this key.
- `auto.conditions`: the last two, `own_health_at_least` and `enemy_has_status`, are **ours** (T-129). The second for whoever saves the great blow for a target with wounds.
- `battle.partyPlaces`: ours. The two at the front stand 9 units from the first enemies.
- `battle.timeLimitMs`: 10 minutes, from the edge cases (section 23).
- `damage.contentBp`: 10,000, no change, until a stage sets its own.
- `auto.newUnitArts`: which Arts auto play saves gauge for on a new unit (ruling R38). `arts` since T-237: while it was `true_arts`, some heroes were weaker awake than asleep, because they gave nothing while they saved. A unit without it takes the next lower one.
- `movement.meleeReachMilli`, `walkMilliPerSecond`, `dashMilliPerSecond`: **start values of ours, not from the spec
  (ruling R17).** T-019 kept them: the first fight fits with them.

## Goods, growth and equipment

- `shop.currencies` and `growth.materials`: everything that a player has a number of. `kind` is what it is for, and the validator holds each use
  to it. `limit`: a shop sells nobody more. What is won or given back may go above it, so nothing is ever lost.
- Everything must have a source and a use. If one is missing on purpose, `unearnable` or `unspendable` says why. A test takes each of these
  marks away once, so a mark that is not true any more is found.
- A price line names what it costs in one way: `id`, `byElement` or `ofUnit` (`units.fragment`) for steps of units, `id` or `byType` for equipment.
  `orCosts` are other whole prices for the same step.
- `growth.rules.xp.items`: the sizes of those without an element must divide each other, because XP that does not fit is given back in them.
- `equipment.rules.stars`: one table of levels for each number of stars. The numbers of an item are those at its last level. `powerBp` is the share
  that a `smallerOf` item has of its 5-star one: stats, power, break value and effects. The validator works it out.
  Cooldown, time, chance and target are those of the big one. An item with fewer stars that is no smaller copy says why in `ownPower`.
- A line of `stars` has 10 levels (spec 8), or 1 as long as enhancing is closed. The last one gives 10,000 of both, and no price falls.
- `units.fragment`, `materials.boss`: ruling R54. There are three Giant Bosses. A unit takes the fragment of the boss of its element, one of Earth
  that of the Water boss, one of Light that of the Dark boss.
- `slots.startAwakened`, `maxAwakened`: instead of `start` and `max` from awakening on. Without them nothing changes.

**From the spec** (7.2 to 7.5, 8): levels, breaks, bonuses, prices of the steps, the XP curve, one and a half times the XP for the same element, boosts,
tokens, 3 slots, 10 breaks of 3%, 10 levels, 60% and 80%. From ruling R42: slots full at 5 breaks, no two of a kind, a used copy is one break.

**Ours, start values:**

| Where | What |
|---|---|
| `growth.box` | 1,000 units, 1,000 items, 20 things in a mail, 10 teams |
| `xp.items` | 100, 1,000, and 1,000 for each element |
| `slots.startAwakened` | one star more than `start`, at most `max`. The spec says only "better slots" |
| `limit` | 999,999 of everything, 999,999,999 gold |
| `equipment.rules.stars` levels | level 1 has 55% of the stats and 73% of the strength, each level 5 and 3 points more |
| their prices, for level L with 3, 4 or 5 stars (n = L - 1, times 1, 2 or 3) | n `enhance_small`, 500 x n gold, from level 7 on also n - 5 `enhance_large` |
| `equipment.rules.stars` `sellGold` | 100, 300 and 1,000 gold for 3, 4 and 5 stars, whatever its level. Never less with more stars, and below the gold for which the same item can be made or bought. `SellTests.NoGoldMine` holds it against the gold stage |
| `mostCraftedAtOnce` | 1 |
| the five `eq_worn_...` and their recipes | smaller copies of our own items, 10 `enhance_small` and 5,000 gold each. After chapter 1: spec 8 |

## Story, daily stages and the first session

- `stages.story`: `chapter` and `number` are its place, `hardOf` the Normal stage it is the Hard one of, `after` all stages that have to be won before.
  `goals`: `count` is what is counted (`falls`, `time_ms`, `units`), met with `most` or less, paid once.
- `stages.daily`: an `element` that is open on its days (`rules.week`), or none: every day. `rules.unlocks`: all that stands in a row is needed.
- `stages.luckTable`: what a Luck slot rolls. `mainItem`: what comes for sure after enough clears without it. It has to be on one line of `drops`.
- **Never use the id of a stage again, or within a stage that of a goal:** players have won it and were paid for it.
- The validator refuses a story with a hole: a number, chapter or stage before that is missing, a circle, a feature that never opens, a day without a
  stage, a first session in which a player would stand without XP, without an item for each starter, or before a closed stage.
- `regions.ages`: the first year of each band. Never below 13, 16 and 18 (spec 18.4).
- `combat.difficulty.points`: between the rows of section 6.10 stand rows of ours, on the same curve (unit) and on the straight line between two of them (damage).
  **From level 50 on the damage is measured** (T-147, `tools/balance --rows`), because the spec counted without `super_arts`: 16,200, 16,800, 26,500, 28,100 and 29,600
  for 7,570, 8,460, 9,360, 11,200 and 13,700. The step at 70 is the awakening. Since the kits of T-134 level 50 and 55 are measured too (14,900 and 15,500), or the enemies would jump between 55 and 60. The levels below stay on
  the curve of the spec, and `contentBp` makes the difference there.

**From the spec** (5.1, 5.2, 12, 18.4 and `docs/DESIGN_ADDON.md`): 3 chapters of 10 stages, Normal and Hard, three
goals of one crystal, what opens when, a choice of three, a free 10+1 that can be drawn again 10 times,
one element each weekday and all on the weekend, gold, XP and items every day, 13, 16 and 18.

**Ours, start values:**

| Where | What |
|---|---|
| Fights | Stages of a chapter with the same level are the same fight for now, only 1-1, 1-2 and each tenth one differ |
| `level` | chapter 1 from 1 to 15, 2 from 20 to 35, 3 from 40 to 60. Hard 30 and 35, 45 and 50, 65 and 70. Daily 15, 35 and 60 |
| `energy` | Normal 5 to 10, Hard 10 to 12, daily 10 |
| `after` for Hard | the last Normal stage of its chapter and the Hard one before it |
| `goals` | nobody falls, the target time of the fight, at most 3 units |
| `week` | Monday fire, water, earth, light, Friday dark |
| `contentBp` | one for each level, found with the balance tool: the kits are strong for low levels, and those of T-134 the more so at 50 and above. It weakens both sides, and the tool makes up for it in the power of the enemies |
| Health shares, breaks and bodies of the new enemies | those of the first fight, the story bosses with 24,000 break and a big attack of 35% (spec 6.10) |
| `drops` | XP: half a level band for one unit each win. Gold 500 + 100 for each level, twice as much in one of five. One `eq_worn_...` in one of ten wins, on each tenth stage it is the `mainItem`. Luck slots give half of it |
| 1-1 | surely XP, a Old Breach Spear and a Old Storm Glass, so that each starter can grow and wear something: Garrick in his first place, Dorrin and Pell in their second |
| Daily | XP: 2.5 to 2.6 times that of a story stage of its level. Gold: 2.75 times at I, 3.4 at II, 5.6 at III. Items: 8 times the `enhance_small` at I, 16 at II and III, at III with `enhance_large` as well. A Luck slot gives a fifth. Or 3 to 5 materials of the element and `xp_...` of it |
| Starters | `u07`, `u08`, `u10` (`docs/tickets/first-ten.md`): a tank, a debuffer and a fighter, and one of each damage type at least |
| `freeSummon` | the seven units of the standard banner with the same chance. An Awakened one is pulled as 5 stars |
| `ages.oldest` | 120. Above it is a typing mistake |

Left out on purpose, because they only compare with another game: 1.3 for a Broken target, 20 auto rules, 8 to 10 gauge a second.

## Luck, banners, shops and events

- `drops.rules.luck`: slots for the highest Luck of a party, for host and guests, and the caps. `units.farmed`: the other cap (5-star: 120, not 300).
  A farmed unit is no starter, in no banner and in no free summon. A unit that comes only from drops or shops must be `farmed`.
- `stages.unitXp`: XP for each unit of the team for a win.
- Times are UTC and written in one way: `2027-03-01T04:00:00Z`. The first is the first moment, the last the first moment after it.
- `closed` at the line `ascension` of `stages.rules.unlocks`, and at no other: why nobody can have it yet, whatever else the line says. The server
  refuses it and does not tell the app of it, and what a player had open before waits. The validator refuses `closed` at every other line, because
  the Arena and friends of the server read their own part of the line and would stay open. It is closed because at the launch every hero ends at
  Awakened, level 75 and 5 breaks (R79, R82). While it is closed the validator lets no unit, growth type or house team be Ascended, and what only that
  step costs needs an `unspendable`. To open it, take the line out: the tier, its step and its price are all still there.
- `closed` at a banner or event: why nobody can have it now. It may still lack what it needs, the log of the server says the reason, and it counts
  as no source. Its shop and stages are closed too, so it names neither a shop for every day nor the shop of another event. Its stages may
  have drops: nobody sees them.
- An event that is over stays in the file as it is and is never marked `closed`: its shop and what is left of its currency still count. The rules
  for unit events (`unitLevels`, `unitBosses`) are for events that have not ended yet.
- `banners.ratesBp.hero`: the hero of a limited banner alone, on a line before the other 5-star units. The count, the rise and the guarantee are for him, so
  `featuredShareBp` is 10000 and nobody gets another best one (ruling R83). He has 5 stars and awakens like all others: the validator refuses a banner
  that promises Ascended, open or closed. Whoever opens a limited banner gives it `startsAt`, `endsAt`, somebody for each chance in the pool, and its hero a `standardFrom`.
- `units.standardFrom`: from that moment on every standard banner has the unit, without a new config. At most `banners.rules.standardAfterDays` (182) after
  the end of its limited banner. Players see the day, so it never moves later. The free draw of the first session has only units of the standard banner.
- `banners.promisedFrom`: the same day once more in the row of the limited banner, as players were told it. As long as the banner is open both are the same.
  **When it is over, the row stays in the file for ever as it is**, never marked `closed`, never used again for another run (that gets a row of its own):
  the hero may then come earlier, never later. The validator compares the two days, and the server refuses a config that changes or drops both.
- An open limited banner needs a standard banner that is open from its first day on and has no end. For each chance above 0 a standard banner has somebody
  in its own `pool`: whoever joins by a date does not count, because nobody could be pulled before that day.
- `banners.hardAt`: without it nothing is guaranteed (the standard banner). `choiceAfter`: after so many pulls one of the pool by choice.
- `shop.shops`: `lines` in the order of the screen, `gives` and `price` with one or more things each. `stock` is for each player, new each `day`,
  `week` or `month`, once for the `event`, or once for `ever`. `unit_places` and `item_places` have no id: they are space in the box.
- **The id of a line is never used again for something else:** purchases are kept under it.
- An event has a shop and a currency of its own, never used by another one. `collection`: currency from every stage of the game, and the last line
  of its shop is gold without end. `unit`: a unit, its own stages and a co-op boss.
- **Two checks.** The validator says most of it. The server then builds the rules of all its features from the files
  (`ServerConfig.Usable`) and refuses what does not work: gold or a price above what a call can hold, and longer ways to buy and sell in a loop,
  also over sold items (ruling R61). It does so before a config goes live and at the start, and its tests do it with these files.
- `events.rules.goldWorthPerEnergy`: what an event gives for a point of energy may be worth so much gold at most. The validator holds it below what
  the poorest stage of the story gives, so nobody farms an event for gold.
- **The events begin by themselves**, one after the other from 4 January to 26 April 2027. Their dates are examples. An event that has begun cannot be taken back (ruling R52). To move it, change it before.

**From the spec** (9.2, 9.3, 9.4, 10.2, 10.3, 11.1, 11.3, 12.1, 12.2): all of `drops.rules`, all chances, guarantees and prices of the banners, a floor of
one 5-star in 11 for units, 700 medals for a Bond Stone, 30 crystals an event, 14 days, shop open 7 days more, 4 levels and a boss, 6 copies, last line gold.
Abilities of items take 30 to 40 s, the healing one gives 25%.

**Ours, start values:**

| Where | What |
|---|---|
| `ba_equipment_01` | always open, half of the 5-star ones are the Breach Spear, one 4-star in 11 is sure. Without the Yoke Hammer, which only the Fire Giant gives |
| the five `eq_polished_...` | 4-star copies of our own items with 80% (spec 8), so that the chance of 20% for four stars gives something |
| Cooldown of the spear and the glass | 30 s, the shortest that the spec allows. It was 20 s |
| `bosses.orbMs` | 2.3 s for the Fire Giant with a bar of 60,000, 2.0 s for the easier one (32,000), 2.5 s for the bosses of the story (2.0 s for the first one, for the new teams have weakened him before he strikes), 5.3 s for the bosses of the Weekly Raid (5.2 s at level 70, bar 40,000). Found with the balance tool for the kits of T-134, which break and stun more: with fewer orbs no boss got to his big attack, with more of them auto play lost |
| `fire_giant_first` | the same fight at level 60, for whoever needs the fragments for his first awakening: 14 energy, less XP, no Yoke Hammer. By hand the first team wins it always, on auto 98% (T-134; 34% was what free daily players won at the strong one, T-147) |
| `eq_worn_mend`, `eq_polished_mend` | 15% and 20%: 60% and 80% of 25% |
| `fire_giant_advanced` | surely 1 soul (2.6 on average before T-145: see "Growth that lasts"), a fragment in half of the wins (every tenth of these two), the Yoke Hammer in 3%, surely after 20 clears without it, else stones for enhancing. Luck: gold, `enhance_small`, seeds |
| `unitXp` | 50 and a tenth of the XP that a level takes at the level of the stage |
| `sh_smith` | For gold, from the first visit on (T-267): 3 Smith's Powder or 10 Training Notes for 1,000, each three times a day |
| `sh_tokens` | Bond Stone 50 tokens, whetstones 20 each, 8 souls for 20 (twice a week). No choice ticket: it needs 5-star units |
| `sh_arena` | 5 souls for 200 medals (10 times a month), whetstones 250 (one of each a month), large seeds 100 (5 of each a month) |
| `sh_guild` | 5 souls for 100 marks (twice a week), whetstones 150 (one of each a week), 5 `enhance_large` for 50 (5 times a week) |
| `sh_weekly_raid`, `sh_garden`, `sh_shrine` | below, "Growth that lasts" |
| `sh_supplies` | 50 places for units or items for 3 crystals, at most 1,000 more of each |
| the eight events and their shops | 14 days each, two a month without a gap, one of its currency for each point of energy. All lines with a stock cost 5,200 together, about 370 energy a day. The War Market also sells a Bond Stone, so there it is 6,000 and about 430. After the last one the crystals of a free player fall: `tools/economy/README.md` |
| `leftoverGold`, last line | 50 gold for one left over, 100 gold for one in the shop |
| `goldWorthPerEnergy` | 100. 1-1 gives 144 |
| `mostAtOnce`, `unitLuck` | 100 pieces in one purchase, a bought unit has 1 Luck |

**Hero banners (T-134):** one limited hero after the other, four weeks each: `u01`, `u03`, `u02`. Each comes to the standard banner 182 days after his end, and the row says it. `ba_standard_01` is open for good with
`u04`, `u05`, `u07`, `u08`, `u10`, `u14` and `u15`. `u06` is number eleven and in no banner (`unearnable`).

**There is no 4-star hero yet**, and a chance needs somebody who can come. So the 93% that the spec has for four stars go to the 5-star line: on a limited banner 1% the hero and 99% another 5-star unit,
on the standard banner 100%. The hero of a limited banner has the chance, the rise and the guarantee of the spec. When the first 4-star heroes come, the rates go back to those of 10.2 in a **new** row.

**Closed for now:** the Water and Dark Giants do not exist, so their fragments have no source. The 5-star choice ticket for the mission list of day 1 (spec 5.3) is not there, so the four missions of the first two days
(`first_stages`, `first_summon`, `first_growth`, `first_return`) have no list with a prize yet.

**The first steps (T-267):** the missions that are there once and count something a player does are the page "Starter missions". Each gives a little gold, books or powder, never crystals: the crystals of the first month
are counted out (`tools/economy`). `first_second_summon` wants 12, because the free summon of the first session counts 11. Days of play (`first_return` and the two of weeks) stand under Missions alone.

**`first` at a stage** is for its first win, whatever goals it met, once for each player. Only 1-5 has one: it opens "Enhance equipment", and gives what the first step costs for a piece of five stars, the dearest.

### Growth that lasts (T-145)

Before T-145 a free daily player had everything at its end after a month, and gold, souls and XP came 20 to 100 times faster than he used them. Two things changed: the Giant gives fewer souls, and
what is left over buys something that helps. All measured with `tools/economy`. Rules we took over, with their sources:

- **Each source gets a sink, and the sink is checked before it ships.** "Without enough of them, players stockpile rewards until nothing feels worth earning" and it is "far easier to loosen an economy that's too tight than
  to tighten one": [Unity, game economy design guide](https://unity.com/resources/game-economy-design-guide). So the souls went down now, before the launch, and never after it. Gold and XP of the stages stay on
  their formula (`ProgressConfigTests`): the prices carry them, so nobody gets less than before. A daily player uses about 40% of his gold and a quarter of his XP in month 3.
- **A currency must always be wanted, or spending it is no choice any more**: [Mobile Free to Play, Building a lasting economy](https://mobilefreetoplay.com/bible/building-lasting-free-play-economy/).
- **Simulate the sink before choosing its price**: [Lehdonvirta, GDC 2014, Clever sink design](https://gdcvault.com/play/1020524/Economic-Balancing-and-Improved-Monetization) (only its summary can be read freely).
- Ours: no sink takes away what a player has (no upkeep, no loss, no chance of failing), none costs crystals, and a stock by week or month is the same for all, so whoever plays less does not fall behind for it.
  How other games stock such shops we could not read: their wikis refuse programs.

| Number | Why |
|---|---|
| `awakened.levelCap` 75 | The table of `docs/POWER_PLAN.md`, part 1: 75 at the launch, 77, 78, 79, 80, 81, 82, 84, 86, 88 and 90 with the chapters. **Whoever brings a chapter raises it here.** The Arena house teams are at most as high, so they can follow |
| `dr_giant_fire_soul` 1 | Spec 9.4 wants a soul for sure, so one is the least. 2.6 gave 1,470 a month, and all ten heroes together need about 1,500 once |
| `dr_giant_fire_item`, `dr_giant_fire_luck` | 2 `enhance_large` and 6 `enhance_small` for 3 and 12, `enhance_small` in place of the soul: a daily player used one in ten |
| `sh_weekly_raid`: Bond Stone 10 cores (2 a month), each best item 25 (1 a month) | Level 5 gives 39 cores a month: an item and a stone, or a choice between them. Twelve best items for four heroes are then ready on about day 180 to 200. Without the Yoke Hammer: only the Giant gives it |
| `sh_garden`: 5 seeds for 10 souls and 50,000 gold, or 300 `xp_big` and 40,000 gold (1 a week of each kind) | 40,000 to 50,000 gold is about one run of the third gold stage (44,000). All seeds for ten heroes are about 3,900. With those of the events that is enough for nine months. Lines that take two things keep gold in use without a price that hurts whoever plays little |
| a great seed for 10 fire fragments and 40,000 gold (1 a week of each kind) | 130 of the 280 fragments that a daily player finds in a month. The rest is for a hero who comes later |
| three great seeds for a Bond Stone (2 a week) | For whoever has every break. A Bond Stone is worth far more while one is missing |
| 20 `enhance_small` for 3 souls, 5 `enhance_large` for 5 (2 a week each) | What one or two runs of the item stage give: only for whoever is short of them |
| `tokens_soul`: 8 souls for 20 tokens (2 a week) | Gives back to whoever plays now and then what the Giant gives less: his first awakened hero comes on day 30, as before (31). With 5 souls it was day 37. With 15 the daily player has four heroes sooner |
| `sh_shrine`: a whetstone for 5 heartstones, 10 prisms, 100 books of the element and 30,000 gold (3 a week) | About four runs of the third shrine stage. Each best item takes ten, so this lasts longest of all. Fire physical, Water heal, Earth defense, Light support, Dark magic: ours |
| 6 `enhance_large` for 10 prisms, 12 `enhance_small` for 10 shards | A little over half of what the item stages give for the same energy, for whoever has some left. When heroes with 3 or 4 stars come, evolving is the better use |

No line gives gold, so none can be a gold mine; items from `sh_weekly_raid` sell for 1,000 gold and cost 25 cores.

## Every day, friends, rooms, Arena and raids

- `missions.rules`: when a day and a week begin. The Arena season, the goal of guilds and the Weekly Raid use the same hour, nothing says it twice.
- `missions.missions`: `counts` is what the server reports, `rewards` go to whoever takes them. **The id of a mission is never used again for something else.**
- `energy.rules`: one point each `regenMs`, the cap by rank, and what a refill costs.
- `social.json`: limits of friends and guilds, the steps of the weekly goal, letters of names and texts. The bad words are in `words/`. `rooms.json`: a room and what it does with idle players.
- `regions.privacy.access`: which feature opens in which band, `closed` says why not at all. A feature without a row is closed. `regions.regions`: countries in which
  something random may be bought. Empty is none, until a lawyer has filled it (ruling R46).
- `arena.json`: `ranks` from the lowest one up with their badges and rewards, `places` for the season (the first line that fits), `expected` is the table of FIDE for the
  distance of two ratings, `house` our own teams.
- `raids.json`: `raids` is all that a room can be opened for. With `always`, `full` and `crystals` it is a level of the Weekly Raid. `bosses` has the levels of each and its
  rules, `bossRules` what a rule does (rows of `effects.json`), `weeks` whose turn it is. **A raid never leaves the file**, only `weeks`: somebody may still be owed something.
- `matching.json`: raids with strangers. The longer a player waits, the wider the `steps`. How many play stands in `combat.battle.unitsPerParty`, what a stat adds to the
  power in `arena.rules.power`, and how many somebody can block in `social.friends.mostBlocked`. `regions` are places with a server, and the app measures how far each is.

**From the spec** (5.2, 11.1, 11.3, 12.1, 13.1 to 13.6, 18.4, 23, rulings R43 to R46, R50, R55): 60 to 160 energy, one in 3 minutes, 3 refills a day for 3 crystals,
the login track, the crystals of the missions and of the friends, 100 friends, 30 members, the steps of 20, 50 and 100 wins, 3 s countdown, 3 idle wins in full and then half,
the Arts Chain, 13, 16 and 18 years, 14 and 3 days before a deletion, 5 tries with one back in 30 minutes, 10 wins, H to SS, 80% healing,
five levels and three rules of a raid, 3 full wins and 7 crystals a week, 25% difference in power and an offer after 20 s.

**Ours, start values:**

| Where | What |
|---|---|
| `missions` | how often each one counts (3 stages a day, 20 a week, 5 logins), 500 gold where the spec names no reward, 30 crystals once after 14 days of play and once after 28 |
| Login week, day 7 | 7 crystals, the spec says 2. The 5 more stand in for new story and mail and go away when those exist |
| `social.friends` | 30 requests sent and 50 waiting at once, 14 days each, 200 blocked, 5 minutes "online", 20 people met in the last 24 h |
| `social.guilds` | invites 30 sent and 20 waiting, requests 50 for a guild and 5 for a player, 24 h wait after leaving, 5 removed a day, one own win to take part in the goal, 50, 100 and 150 marks |
| `rooms` | a seat is held for 60 s, an idle room closes after 15 minutes, 2 times leaving, 1 s delay, 5 taps a second and 10 at once |
| `regions.privacy` | an export every 24 h, a device remembers a deleted account for 365 days |
| `arena.rules` | a list of 5, new after 5 minutes, the same opponent once a day, fair is 80 to 125% of the power or 200 points of rating, 5 lost defenses a day, 5 wins for a reward, half of the distance to 1,500 stays after a season |
| `arena.rules.damageBp` | 1.9% and not the 60% of the spec, so that a fight lasts 40 to 90 s (rulings R63, R64). Measured with defenders who play by their own auto rules (T-070), and again with the kits of T-134 (with `healingBp` 50%): the attacker wins 53% of fair fights on auto. It was 2% until the level cap came down to 75 (T-145), see `server/Game.Server/Arena/README.md` |
| `arena.rules.power` | health and defense once, attack twice |
| Medals of the Arena | 4, 5 and 6 for a win as Beginner, Fighter and Master, none for a win that is too easy. 50 to 275 once for a new rank, 100 to 280 for a season by rank, 300 to 700 by place, 500 once for the first time as a Master |
| Crystals of the Arena | 10 to 30 for a season, 20 in the middle (spec 11.3) |
| `arena.house` | 21 teams of the ten and the items there are, from level 5 up to the end of growth. The first is Garrick, Pell, Rusk and Halden since the kits of T-134: with Dorrin and Oriel instead of the last two, a fight against its own mirror ran into the 600 s. With Arts for new units (T-237) the same became of the 17th and of the 15th against the 16th: Rusk stands in the 17th for Dorrin, and Garrick in the 16th for Halden |
| Weekly Raid | levels 50, 55, 60, 65 and 70, 20 energy, 2,000 to 5,000 gold and 1 to 3 `enhance_large` with each win, 1 to 3 cores with a full one, a Bond Stone from the fourth level on, 3 crystals with each full win until the 7 of the week |
| Its bosses | the Dawn Herald (light: takes less damage of light, fewer criticals that hit harder, plates that shine) and the Hollow Mountain (earth: a hard hide, weak to fire, heavy steps). The plates give 2.5% more magic damage: with 5% the big attack took 88% of health, and it should take 85% (seen when the balance tool counted right, T-156). Orbs, breaks and cooldowns are found with the balance tool. `en_hollow_mountain_l50_crust` comes every 13 s and not every 14 like that of the higher levels: with 14 a good player at level 50 needs 140 s, and the 180 s of a raid allow 144 at least |
| `mostRiseBp`, `mostCutBp` | one change of a rule adds at most 100%, the rules of a week together take at most half off a hit |
| `weeks` | the two bosses in turn, from 21 December 2026 on. A boss stands in a week, or says in `closed` why not |
| `matching` | 10, 15 and 25% power with 50, 100 and 150 ms after 0, 5 and 10 s. A borrowed unit is within 25% and from the last 7 days. 5 times leaving and 8 lost connections in 5 minutes are free, then 30 s pause. 10 s to come into the room. One region |

**Closed for now:** buying with real money and paid pulls (R46), and every country.

**Bad words** are not in `social.json` but in `words/`, for the server only: `words/README.md`. `social.badWords` and `social.allowedWords` are used
beside them and stay empty, because this file goes to every phone. While `social.badWordsMissing` gives a reason why the words are only a sample, the
server says it at each start.

## Player ranks

`player_ranks.json` has one line for each stretch of ranks: `from`, `to`, the XP of its `first` step, and how much `more` each step after that needs.
`{ "from": 10, "to": 15, "first": 1800, "more": 300 }`: rank 10 to 11 takes 1,800, 11 to 12 takes 2,100, up to 14 to 15.

- **Faster or slower:** change `first` and `more` of one line. A stretch of n steps takes n x `first` + `more` x n x (n - 1) / 2. Divided by 4,000 (400 energy
  a day, 10 XP each) that is days. Ruling R56 says how many, and `RankConfigTests.Pace` holds it.
- Each line begins where the one before it ends, the first at 1. The last `to` is the last rank. No step may need less than the one before it, and no
  unlock may wait for a rank after the last.
- More ranks later: add a line. Nobody loses a rank or XP by any change here: what a player has counts from the next win on.
- Ours: how the XP of R56 is spread over the ranks between its days.

| Rank | Reached after | XP from rank 1 | The step before it |
|---|---|---|---|
| 10 | 2.0 days | 7,920 | 1,560 |
| 15 | 5.0 days | 19,920 | 3,000 |
| 20 | 11.0 days | 43,920 | 6,200 |
| 50 | 152 days | 607,995 | 29,605 |
| 100 | 548 days | 2,193,745 | 33,430 |

## Names of players

`player_names.json`: a name has 2 to 12 letters. The first one is free, and so is one after support took a name away. After each change it takes `changeDays`
until the next one. `reserved` are words that no name can have in it as a whole word, also not with digits or letters that look like its own ("Pl4yer 12", "Piayer 1",
"Playerlll", "Playerl2E4S"): a player without a name is shown as "Player" and the number, and nobody shall pass for us. "Players" and "Observer" are fine. Those in
`reservedInside` are refused inside a longer word too ("gameadmin", "Moderators"), but for the ordinary words in `harmless`, such as "Ecosystem" and "MadMind".
Both have our words in English, Spanish, French, German and Portuguese.
Put a good name there when it is refused for one of these. A name has
at least `leastLetters` real letters and at most `mostDigits` digits in all, so a telephone number is none: "Kai2015" is fine, "0171 2345678" is not, and neither is "12345 onetwo". The words that are refused are those for guilds (`words/`, and `social.badWords` beside them).

`reports`: a player can report the names of `perDay` others in 24 hours. The same name of the same player again does not count. Support looks at them on the page "Names".
A report stays `keepDays` after support closed it, because until then support is not asked again about a name that was fine. An open one stays until somebody has looked at it.

## Power: how strong a hero may be

`power.json` holds the limits of `docs/POWER_PLAN.md` (ruling R82) and one line for each hero of `units.json`. No fight reads it. The limits are typed in
from the plan once more in `ConfigValidatorTests.PowerFile`.

**A kit was changed or a hero is new?** `dotnet run --project tools/validator -- config --power` prints all lines with the counted numbers, and with an entry in `over` for each
limit that is passed. Copy the line. What only a person can say is empty in it, and the check refuses an empty place: the reason of a new entry or of a new value, and, when the kit is not the one that
`kit` stands for, the four columns that are not counted. Beneath each line stand the old values and every effect that is in neither of the two counted columns.

**How damage and break are counted** (`tools/validator/PowerCounter.cs`, `PowerClock.cs`). Damage is counted on a clock: one hero alone against a wall for twenty minutes, tick by tick in the order of the
sim, 3 gauge a second (`count.gaugeMilliPerSecond`), no orbs, no items, and a critical hit counts for as much as it brings on average. He does what auto play does: his skill as soon as it is ready, always the
one kind of Arts that brings most, and his basic attack when nothing else runs. `PowerTests.CountedAsFought` holds it against the sim itself. **Allowed distance: 1 point and 2%.**

- **Damage:** one point is 33% of what the **standard attack** does in a second, for all heroes the same. Attack counts along the curve of the damage formula, a / (a + `attackHalf`): 100% more attack is 36% more
  damage. The standard is 3,400, **ours**: with it the counter comes near to the column "Damage" in `docs/tickets/first-ten.md`, although the plan reckoned without the curve.
- Only bonuses for `self` count. What allies get, and what makes the enemy weaker, is in the column support.
- A bonus counts for the hits that come while it is there. What an ability brings for the hero himself comes with its last hit, and that hit has it already.
- Of those that do not stack one counts, as in a fight (R39): with an end the newest, also a weaker one; of two passives without an end the later one; of one with and one without an end the larger one.
- **A state** costs what lights it, and counts for the time in which it is there. Whoever does more without it is counted without it, and `--power` says so: Kaeda as she stands in `first-ten.md` comes to 68 that way,
  not to 79. Her light takes 200 gauge every 180 s and does no damage.
- `cooldown_cut` for `self` makes the skill come sooner, on whichever ability it stands.
- A bonus counts half (`count.partlyBp`, **ours**) if it is against one race or grows with lost health. `enemy_health_under` counts for that share of the time. `first_use` and `critical` are asked as in a fight.
  Any other question counts in full; what it costs to get the answer yes is in the column price. A passive with a moment counts as if the moment came all the time.
- What comes only **once in a fight** (a first use, a passive with `durationMs` or `oncePerFight`) is worth nearly nothing in twenty minutes. `--power` names it: it belongs in the columns by hand.
- **Real fights last 45 to 180 s and bring less damage a second than the count:** the gauge begins empty, so the first `super_arts` comes after 100 s. The points compare heroes, they do not foretell a fight.
- Critical hits and `ignore_def` are counted with the numbers of `combat.damage` against an enemy with 1,000 defense (`count.standardDefense`).
- 8 more if every button hits all enemies.
- **Break:** one point is 10 a second, from the skill and the best button for the bar, plus what `break_damage` adds; and 0.45 for each percent of `break_bar_cut`. It meets all ten numbers in `first-ten.md`.
  `break_damage_up` has no point there: it belongs in support. With a state or a `cooldown_cut` the clock counts the break too.
- **Not seen:** two kinds of Arts in turn, such as a long bonus from `true_arts` before `super_arts`, ailments, and faster items. The fights of T-147 see them.

**How effects are counted:** every line of `skills.effects` in the kit, also in the rows of a state. `stance_up` belongs to its `stance`, and `status_resistance_up` against several ailments in one place is one.

- `role`: what the hero does in a team. `roles.of` says which roles of `units.json` may have it.
- `budgetVersion`: the limits he was made with. New limits are a new line in `budgets`, so they never turn an old hero red.
- `releasedAt`, `raisedAt` give the year, from `rules.launchedAt` on. Sum and columns rise by 3% of year 0 each year, the effects by one, and the later of the two days counts. As long as there is no launch day all is year 0.
  The tops of the spans do not rise by themselves.
- `best`: no other hero of the role may have the same less than a year before or after.
- `replaces`: the older hero of his role in whose place he mostly stands. One at most: a hero who does what two old ones do is how old ones die.
- `over`: a limit that is passed on purpose, with the value of today, the era and the reason. It excuses the one `row` it names: an ability for effects and power of a button, an effect for layers. Without
  `row` it is for the whole hero: sum, columns, effects of the kit. Another value needs another look, and an entry that is not needed is refused.
- `kit`: the fingerprint of the kit that the columns by hand were written for. Pictures, hits and lengths are not in it.
- `leastPrice`: -15, **ours**. The most that the plan gives is -13. Without an end any strength would fit under the sum.
- A generator of the kind `independent` adds up with itself. It may stand only on a passive that is always there (or once in a fight). `maxStacks` would be the other way, but the sim has no
  layers for gauge yet and refuses it.

## Impact: hits and cut-ins on the screen

`impact.json` says how a hit and a cut-in look and sound. No fight reads it and the server does not either, so nothing in it can change a result.

- `Ms` here are steps of 1, not of 100: they are times of the screen, not ticks. Those of a hit pass with the clock of the fight, so 2x halves them.
  Flashes and cut-ins run on a real clock. `Size` is in units of the canvas, 1080 wide.
- `strikes`: one line for each row of add-on 7.2. `arts` is the heaviest hit of an Arts or of the big attack of a boss: the one with the largest share, and of equals the last. The great light and the shake
  belong to it (film 7, ruling R98). All its other hits are `skill` or `critical`. What the ability brings besides damage still comes with its last hit.
- How long a cut-in is stands in `combat.cutIn`. `cutIns` has its steps, and the still beat after it (`stillMs`).
- `flashes.perSecond`, `wholePerSecond` and `screenLayers` can be lower than 3, 2 and 2, never higher: the schema refuses it (spec 15.5, WCAG 2.3.1).
- Where each number comes from, and what was measured: `client/Assets/Game/Impact/README.md`.

## Adding things

- A row: write it in its file. An action needs `"art": { "placeholder": true }` until its picture exists. Something nobody can
  get yet needs `"unearnable": "why"`. It needs a name in `strings/names.en.json` too, under `item.` and its id (units come later), a stage under `stage.`, a chapter under `chapter.`. A unit that leaves the banners gets that too.
- **Never delete a row that a live version had, and never use its id for something else:** no unit, item, material, currency or recipe. Players own
  them and have paid with them. Without the row of a unit or an item the server cannot show the box of anybody who has one, a material or
  currency would lie in the wallet without a use, and the first deliveries of a recipe could not be repeated. Mark it `unearnable` or `unspendable`
  instead. For a recipe that must end there is no key yet.
- An enemy: write `"stats": { "hp": 1, "atk": 1, "def": 1000 }` and `"powerBp": 1`, give it `kind` and `level` and its skills a
  `healthShareBp`. Then `dotnet run -c Release --project tools/balance/Game.Balance -- config --write` fills in the real numbers, and
  the same command without `--write` plays every stage and says what is out of balance. See `tools/balance/README.md`.
- A new file: with its schema it is known everywhere, there is no list or count to change. What it is and where its numbers come from stands in the
  `description` of the schema, not here, so that two new files never meet in this page. Its links to other files are checked in a new
  `tools/validator/<Name>Check.cs`: a method with `[Check]` is found by itself.
- A new key: the schema, the record in `shared/Game.Config`, and, if a fight reads it, `CombatNumbersMatchSpec`. A key that is in
  the file but in no record is refused.
- Later systems have only small schemas. Each grows in the ticket that builds it.
- **Old battles:** a version is made from the content and stays readable. So never remove or rename a key or a word that a live
  version used, and give a new key a meaning for "not there" (`int?`).

In code: `ConfigStore.Upload` checks and goes live, `Current` is the live version, `Get(version)` the one of a battle,
`Restore` brings an older one back from the database.
