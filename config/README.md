# Config: every number in the game

20 files, one schema each in `schemas/`. Code never holds a balance number: it reads one from here.

**Check it:** `dotnet run --project tools/validator` (also part of `scripts/check.sh`). It names the file, the row and the
reason. Add `-- config --final-art` to refuse placeholder art too (Phase 8).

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
| Movement | `combat.movement`, `skills.area` |
| Damage | `combat.damage`, `combat.elements`, `skills.powerBp`, `skills.element` |
| Gauge | `combat.gauge`, `combat.ether`, `actions.*.gaugeCost`, effects `gauge_per_second` and `gauge_gift` |
| Break | `bosses.rules`, one boss in `bosses.bosses`, `skills.breakValue`. The bonus on a Broken target is `combat.damage.brokenBp` |
| Status | `status.rules`, `status.effects`, `effects` |
| Auto | `combat.auto` |
| Battle | `combat.battle`, `combat.actions`, `stages`. `combat.cutIn` is for the display only |

- `combat.actions.*.powerBp`, `cooldownMs` and `breakValue` are the span a row in `skills` must stay in. The validator
  uses them, not the battle. A row with no damage or no break is always fine.
- `combat.gauge.targetMilliPerSecond` is a goal for the balance bot, not a rule of the battle.
- Status on a boss: `bossCasterAttackPerSecondBp` takes the place of `maxHealthPerSecondBp`.
- `durationMs: null` in `status` lasts until cleansed. An effect without `durationMs` uses the time in `status`, happens at
  once, or lasts as long as its passive.
- `healingReceivedBp` is what is left of a heal. `damageTakenByLevelBp` is added to the "damage taken" bucket.

## Numbers the spec's sections 6.1 to 6.9 do not give

- `battle.timeLimitMs`: 10 minutes, from the edge cases (section 23).
- `damage.contentBp`: 10,000, no change, until a stage sets its own.
- `movement.meleeReachMilli`, `walkMilliPerSecond`, `dashMilliPerSecond`: **start values of ours, not from the spec.**
  Movement needs some number. T-019 tunes them.

Left out on purpose, because they only compare with another game: 1.3 for a Broken target, 20 auto rules, 8 to 10 gauge a second.

## Adding things

- A row: write it in its file. An action needs `"art": { "placeholder": true }` until its picture exists. Something nobody can
  get yet needs `"unearnable": "why"`. A unit that leaves the banners gets that too, never delete it.
- A new key: the schema, the record in `shared/Game.Config`, and, if a fight reads it, `CombatNumbersMatchSpec`. A key that is in
  the file but in no record is refused.
- Later systems have only small schemas. Each grows in the ticket that builds it.
- **Old battles:** a version is made from the content and stays readable. So never remove or rename a key or a word that a live
  version used, and give a new key a meaning for "not there" (`int?`).

In code: `ConfigStore.Upload` checks and goes live, `Current` is the live version, `Get(version)` the one of a battle,
`Restore` brings an older one back from the database.
