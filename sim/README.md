# The combat library

`Game.Sim` runs in the app and on the server. netstandard2.1, C# 9, no packages, whole numbers only.

```csharp
Battle battle = Battle.Create(config, setup, seed);   // tick 0, first wave in the field
battle.Step(inputs);                                  // one tick, 1/30 s. inputs: those with Tick == State.Tick + 1
battle.Events;                                        // what happened in that Step, in order. Read before the next Step
battle.State;                                         // for drawing: positions, health, gauge, bars
battle.StateHash();                                   // equal on every device, and stands for all ticks so far
```

Seed + setup + config + inputs = a replay. `State.Outcome` leaves `Running` at the end; after that `Step` changes nothing, with
one exception: a `Continue` after a defeat (below).

**From the config.** `Game.Sim.FromConfig` makes both halves: `RulesFromConfig.Make(gameConfig)` the rules, and
`SetupFromConfig.Make(gameConfig, stageId, party)` the stage and the party. `Game.Sim` itself does not know `Game.Config`. Something the
sim cannot do is refused with a `ConfigToSimException`, never left out in silence. A new key in the config: add its line there.
`ConfigToSimTests.EveryValueArrives` changes every value once and goes red for one that nobody reads.
`WholeConfigTests` compares all rules with other numbers in every field, so two that change places show, and `TheSampleHasEveryKey` goes red
for a key that the sample in `ConfigKit` lacks. An effect without `durationMs` lasts as long as its passive; on anything else a buff, barrier,
cover or gauge per second needs one.
`RaidSetup` and `ArenaSetup` make what is special about a raid of the week and a fight of the Arena: once, for the server and for the phone.

## A new version of the sim

`SimInfo.Version` says which rules of the fight a build plays by. The app sends it before every fight, and a server with another number refuses with `update_needed` before anything is taken (`Battles/README.md`, "An app that is too old").

**Raise it by one** when the same start and the same taps can end in another way, or when `Game.Sim.FromConfig` makes another start of the same config. `SimVersionTests` turns red for the first, in the fights that it plays: whole ones,
and small ones that stand right at the border of a rule (`Core/EdgeFight.cs`). A new rule gets one there. It turns red for the second too, with a config that never changes (`Core/SampleConfig.json`, `SampleStarts`): a new key of the
fight needs a row there. What none of them meets nobody notices: think of it. Do not raise it for new numbers in `/config` (they have `config_hash`), or for work that leaves every fight as it was. Several changes between two releases of the app need one new number together.

**What it costs the players:** whoever has the old app cannot fight until the store has given them the new one. So bring such changes together and seldom. How it is released:

1. **The app first gets its approval, and is held back** in both stores: "Manually release this version" at Apple, "Managed publishing" at Google. A review can take a week, so nothing else moves before both have said yes. No phased or staged release for this one: everybody needs it.
2. **In a quiet hour, all servers in one go.** Start the new ones (their migrations run first), send all players to them at once, stop the old ones. Raid rooms end as at every restart: cancelled, and the host gets the energy back.
3. **At once after that, release the app in both stores.** Google says minutes, Apple up to 24 hours. Not the app before the servers: whoever has the new app in the middle of a fight of the Arena while the servers are still old cannot play it to its end, and loses it.
4. **Until a store has it**, an old app does everything but fight, and reads that it should look in the store and try again later. If it takes long, say why with a switch on the admin page: its text is read before `update_needed`. It closes the fights for the new apps too.
5. **Going back** to the old servers makes every updated app one that is "too old". Better forward, with a repair.

While old and new servers run side by side, no app fights by rules other than its server's, and an open fight that is ended at a server of the other version costs nobody anything. But a win can be lost that way, so keep it to minutes.
**The first time is another matter:** servers from before T-074 do not know the number. They let every app in, and call a fight of the Arena that began at a new server "differs", which is a loss. Stop all of them before a new one gets its first player.

Looked up: Unity's Netcode does the same with a `ProtocolVersion` that both sides must share (docs.unity3d.com, `NetworkConfig.ProtocolVersion`). The stores: developer.apple.com/help/app-store-connect, "Select an App Store version release option"; support.google.com/googleplay/android-developer/answer/9859654.

## Who owns what

| Folder | Holds | Ticket |
|---|---|---|
| `Core` | Battle, context, random, hash, events, inputs | T-003, then T-018 |
| `Config`, `State`, `Seams` | Types everybody shares | T-003, then T-018 |
| `Moments` | Passives that come with a moment. Called by `Flow` | T-130 |
| `Conditions` | What an effect asks ("only if"), and what auto play asks in the same words. Called by `Flow`, `Status`, `Damage` and `Auto` | T-129 |
| `Stance` | The state of a unit: its clock and its two stages. Called by `Flow` | T-131 |
| `Flow` | Steps 1, 3, 5, 6, 8, 10, 11, 12; starting actions; routing effects; Continue | T-003, then T-018 |
| `Movement` `Damage` `Gauge` `Break` `Status` `Auto` | One module each | T-012 to T-017, side by side |

**Building a module.** Everything you change is in your folder and in the test folder of the same name:

- `XModule.cs`: replace the body. The class name and the interface (`Seams/IX.cs`) stay. Every other file there is yours too.
- `XTypes.cs`: add your numbers to `XRules`, your per-unit numbers to `XSpec` and your fields to `XState`. The fields that
  are there now are read by others: keep their names and meaning.
- `Game.Sim.Tests/X/XTestRules.cs`: the spec's numbers for tests, used by every test battle.
- Need something in a shared file? Say so in your report; do not edit it.

**Testing a module alone.** `Kit.Context(Kit.Fakes(damage: new DamageModule()))` gives four players and a boss with fakes
for all other modules. Set the rest by writing state: `boss.Break.IsBroken = true`, `unit.Status.Set(StatusKind.Freeze, true)`,
`unit.Stats[StatKind.AttackUp] = 5_000`, `ctx.LandedHits.Add(...)`. `ctx.NextTick()` moves on by one tick.

## Rules the tests enforce

- No `float`, `double`, `decimal`, time, `System.Random`, LINQ, `Dictionary`, `HashSet`, threads, `GetHashCode` or `Sort`,
  `[ThreadStatic]` or text in the language of the device: the build fails (`BannedSymbols.txt`, `Game.Sim.Analyzers`).
- **Modules remember nothing.** What must last until the next tick is a field of your `XState`, and is added in its `AddTo`.
  `HashCoverageTests` fails for a forgotten field. Lists of running effects: `RefList<T>` of a struct that is `IHashed`, added
  with `hash.AddAll(list)`. A config object inside such a struct is hashed by its `Id`.
- No number of the game's balance in code. A rule that is not set is 0.

## The 12 steps

| # | Step | Done by |
|---|---|---|
| 1 | Inputs | `InputStep` → `IActions.TryStart`, `IAuto.SetMode`, `SetArts` |
| 2 | Auto rules, of the players and of a team on the other side | `IAuto.ApplyAutoRules` → `IActions` |
| 3 | Enemy choices | `EnemyStep`: `IBreak.AdvanceBossGauge`, then enemy skills |
| 4 | Movement | `IMovement.MoveUnits` |
| 5 | Actions reach their hit tick | `ActionStep` → `IMovement.InReach`, `CollectTargets`; writes `ctx.PendingHits`, applies nothing |
| 6 | Damage and break | `ResolveStep`, see below; writes `ctx.LandedHits`. Then the moment `WasHit` |
| 7 | Ether orbs | `IGauge.DropEther`, reads `ctx.LandedHits` |
| 8 | Timers | `TimerStep`: the states of the units, `IStatus.AdvanceStatusTimers` (last in it: bonuses that ask about their giver go on or off), then `IBreak.AdvanceBreakTimers`, then cooldown events |
| 9 | Gauge per second | `IGauge.GainPerSecond` |
| 10 | Deaths, revives | `DeathStep` → `OnDeath`, `OnRevive`. Then the moments `SelfFell` and `AllyFell` |
| 11 | Wave or battle end | `WaveStep` → `OnWaveStart`. Last of all `ItemClock`: what the next tick is worth to the cooldown of an item |
| 12 | Hash | `HashStep` |

**One hit in step 6:** `IStatus.RollMiss` → `IStatus.RedirectHit` (cover) → `IBreak.AllowsDamage` → `IDamage.Calculate` →
`IStatus.AbsorbWithBarrier` → health down → `LandedHit` → `IBreak.AddBreakDamage` → effects of the hit through `IEffects`.
The `Effects` of an action stand in the same queue, before the hits of the same tick, and go straight to `IEffects`.
Only an effect that asks for a critical hit waits until all hits of the tick have landed.

**Ties:** go through `State.Units` from front to back. That order is players first, then slot. Never sort by anything else
without falling back to `Index`.

## What a tick costs

`ReplayCostTests` counts it. Most of it is asked again in every tick, so what is asked there has to be cheap (T-178):

- **The state hash is a third to a half of it.** Several numbers at once go through `StateHasher.AddEach`, which gives the same as `Add` for each. Never put a number elsewhere: the order is the hash.
- **Actions** come from `UnitState.ActionIn` or `UnitState.Actions.In`, which look in a table. `UnitConfig.ActionIn` searches.
- **Ask first what is one look and mostly the answer:** is it busy (`ActionState.StopsAll`), is the wait over, is there enough gauge. Only then the rest. That is allowed because a refusal changes nothing.
- **A loop over a `RefList`** that adds and removes nothing goes over `Items` up to `Count`.

## Who reads whose state

Each part of a unit is written by one module. Everybody may read all of it.

| State | Written by | Read by |
|---|---|---|
| `Health`, `Alive`, `Present` | Flow, `LoseHealth`; healing: Status | Everybody. Gauge: category `Hp50` |
| `Stats` (sum of base and buffs, without those against some enemies only: `StatsAgainst`) | Status | Flow (`ItemSpeedUp` and its kinds), Damage (all buckets), Break (`BreakDamageUp`, `BreakDamageTakenUp`), Gauge (`GaugeGainUp`), Movement (`MoveSpeedUp`) |
| `Status` | Status | Flow (stun, Seal, Curse), Break (a stun empties the orbs), Gauge (`NoAilment`), Movement (taunt, stun) |
| `Break` | Break | Damage (broken factor), Flow (cannot act), Gauge (broken targets drop no orbs), Auto |
| `Gauge` | Gauge | Flow (cost of Arts), Auto |
| `Movement` | Movement | The screen |
| `Stance` | Flow: steps 6, 8 and 10 | Flow (which action a slot has), Status and Gauge (when a passive of the state ends), Auto, the screen |
| `Action` | Flow | Movement: while `Approaching`, bring the unit into reach of `Target`; otherwise follow the style. Damage: `ArtsChainBp` |
| `Auto` | Auto | The screen |

Three words that are easy to mix up: **`Present`** in the field now, dead or alive. **`Alive`** has not fallen; changes only in
step 10. **`Targetable`** present, alive and above 0 health: use this one to choose, hit, heal or count living units.

## Units of the numbers

| What | Unit |
|---|---|
| Percentages, chances, bonuses | Basis points, 10,000 = 100%. "Down" values are positive too: `AttackDown` 3,000 is 30% less |
| Positions, distances | 1/1000 of a field unit. X across, Y depth |
| Gauge, also costs and gains | 1/1000 of a point, `...Milli` |
| Time | Ticks, 30 a second. Tables that say "seconds" are turned into ticks before they get here |

**Durations.** Store the tick at which something ends: `Until = Ticks.After(ctx.Tick, DurationTicks)`, over in step 8 of the
tick `Until` (gauge: step 9). `SimInfo.Forever` never ends, and `Ticks.After` keeps it that way.

**Per second.** An effect that pays every second pays when `Ticks.PaysSecond(ctx.Tick, start, Until)`: 30, 60, 90 ticks after its
start, `Until` included, so 10 seconds pay exactly 10 times. Pay first, then end it. `unit.IsSecond(ctx.Tick)` is only for
what a unit gains by itself, without an effect.

**Random.** `ctx.Rng.Crit`, `.Status`, `.Ether`, `.Enemy`: only for what the name says. Call it on the field, never on a copy.

## Fight rules the spec leaves open (ruling R22)

- **Fall.** `EffectConfig.SurvivesDeath` (duration `Forever`) stays on a unit that falls, does nothing while it is down, and
  works again from `OnRevive` on. Every other effect on it ends in `OnDeath`. Passives are given once, at the start.
- **Damage over time on puzzle bosses.** Ask `IBreak.AllowsDamage(ctx, target, null)` before taking health. "Only while Broken":
  yes only while Broken. "Only one kind of damage": never, because damage over time is of no kind.
- **Chance.** `EffectFlow` rolls `ChanceBp` once for each target, on `Rng.Status`, for every kind but `Ailment`. An ailment is rolled
  by the status module, minus resistance, on the same stream. 10,000 or more is certain and rolls nothing. Not set: 10,000.
- **Taunt.** An enemy skill with the area `Single` goes to a taunting unit. Other areas are aimed as if nobody taunted.
- **Cooldown** runs from the tap. `Forever` means once; a skill is full again at the next wave, as the spec says.
  `CooldownReady` comes only when a cooldown really ends, so never for an action without one, such as Arts.
- **Actions.** While a unit is `Performing` it stays in its action: movement neither sends it home nor to another target until
  `Phase` is `None` again. `ReachMilli` 0 means the reach of the unit's movement style.

## Rules of the whole battle

- **Inputs.** `TargetSlot` -1: the unit chooses. Else it is the slot of an enemy of this wave, or, for an item with an effect on one ally
  (`EffectTarget.LowestHealthAlly`), the slot of that ally. A slot with nobody in it, and an ally the item can do nothing for, is refused
  with `BadTarget`. An enemy who fell a moment ago is not: the nearest one takes its place. A refused input costs nothing.
- **Never began, costs nothing.** An action that ends while it is still `Approaching` gives back its gauge and its cooldown.
- **Reach** goes from the edge of one body to the edge of the other (`MovementSpec.HalfWidthMilli`). Areas are still laid around centres. No
  reach is needed for an area `All`, for an action without anything for the one who is hit, and for the big attack of a boss.
- **Enemies** have up to four skills: `Skill` and `EnemySkill2` to `4`. One of those that are ready is drawn. While all orbs are full a boss
  starts none, and a skill that is still running when the warning is over gives way, so the big attack is never late.
- **Waves.** Passives of players for `AllEnemies` reach the enemies of each wave. What enemies gave without an end leaves with them, except
  ailments: those stay until they are cleansed.
- **End.** The last wave down is a victory, also when the last unit of the players falls in the same tick. Otherwise it is a defeat when all
  are down, or after `FlowRules.TimeLimitTicks`.
- **Arts Chain.** One of the three Arts slots, begun by another player, at most `FlowRules.ArtsChainTicks` after the last ones that counted, is one link
  more. Each link adds `ArtsChainStepBp` to the damage of all hits of that action, up to `ArtsChainMaxBp`; not to healing, gauge or break damage.
  They count when they begin to perform. The same player again within that time gets nothing and changes nothing. After that time a new chain
  begins without a link. Window or step 0: off. A value under 0, or a step above the limit: `Battle.Create` throws.
- **Continue.** `BattleInput.Continue(State.Tick + 1, playerSlot)` in the next `Step` after a defeat, and only there: it counts from
  then on in `State.Continues`, fails the bonus goals (`State.BonusGoalsFailed`), gives everybody full health and starts the time limit anew.
  Wave, enemies and gauge stay as they were. The price, and how often it is allowed, is the business of the server: it writes the input.

## Moments

`UnitConfig.Moments`: passives that are not always there but come when an ally fell, when the unit fell itself, or when it was hit (`MomentFlow`).

- **No action.** A stun, a Seal or an action that runs does not matter. It costs nothing and cancels nothing. What a moment brings makes no
  other moment in the same tick, so nothing calls itself. It is a rule for both sides, so also for the defenders of the Arena.
- **Order in step 10.** Everybody at 0 falls. Whom an action of this tick called back stands up. Then `SelfFell` of all who fell, then `AllyFell`
  of all who stood through this tick, each by the order of the units. Whoever fell in this tick sees nobody else fall in it. Only then step 11 looks for a
  defeat: a whole team that falls together goes on if one of them calls the others back.
- **`AllyFell`** comes once for each ally who fell. An effect for one ally that calls back is for this very one, not for one who lay there before.
  So of two who fell the lowest slot stands up, and of two who can call the second keeps it.
- **Whoever is called back stands at once**, and gets the effects that are written after it.
- **`WasHit`** comes at the end of step 6, once for each action of an enemy, whatever its hits and whoever they were aimed at. A barrier that takes
  everything does not matter. No miss, no hit without damage, no damage over time, and not the hit that brings him to 0.
- **`OncePerFight`** is spent when the moment is of use: one that calls back waits for somebody to call, any other for somebody who gets something.
  A chance that fails is spent. No fall, no wave and no Continue gives it back. `MomentState.Spent` and `HitBy` are in the hash only where they
  say something, and the moments in the start number only where a unit has one: older fights keep both.

## Effects that ask something

`EffectConfig.OnlyIf` is one question (`ConditionKind`). It is no `Moment`: a moment says when a passive comes, a question whether an effect counts.

- **Own** is the unit whose ability it is, never whoever gets the effect. **Enemy** is each one who gets it; for an effect on the own side it is the one the action is aimed
  at. Who has fallen gets "no" to the questions about his health and ailments; whether his hit was critical is asked all the same, because hits of one tick are simultaneous.
- **Asked once, when it comes:** everything but the bonuses below. The effects of an action come before the hits of their tick, those of a hit after the damage of that hit. A "no" rolls no chance
  and does not spend a `OncePerFight`.
- **A stat buff that asks about its giver** (own health, no ailment) counts while the answer is yes. `RunningEffect.Off` changes only at the end of the status timers in step 8, for all units
  together, so nobody's place matters, and hits of one tick all count the same. Whoever stands up in step 10 has it again from the next step 8 on.
- **A stat buff for the own side that asks about the enemy** counts only against those for whom the answer is yes, at the moment of each hit, like the Broken factor. It is in `StatsAgainst`, not in `Stats`; a heal, a
  burn or a barrier is against nobody. Only the damage formula reads it.
- **Each question is a bonus of its own:** it adds to one without a question or with another one, and by R39 only the same question replaces or waits. Two givers who are asked about themselves are
  rivals: the larger one that is on counts, and neither takes the other away.
- **`Critical`:** any hit of this action so far, whoever took it, asked when all hits of the tick have landed. **`FirstUse`:** the first use of the action that comes to its effects (two actions on one button, T-131, each have their own); one that was
  stopped before is none, and no fall, wave or Continue gives it back.
- **Old fights** keep their numbers: `Off`, `Against`, `WasCritical` and `FirstUse` are in the hash, and `OnlyIf` in the start number, only where they say something.
## The state of a unit

`EffectKind.Stance` brings a unit into its state for a time, `StanceUp` lifts it to the second stage (`StanceFlow`). Kaeda burns; the sim knows no fire.

- **One state, one clock.** While it runs, another start does nothing: no new time, no lower stage. The lift keeps the clock, and does nothing without a state or
  at stage 2. `UnitState.Stance`: `Stage` 0 to 2, and `Until`, the tick in whose step 8 it ends. It runs on through the waves. A cut-in is a pause of the display (R6),
  so no time passes in it. A fall ends it, whoever is called back stands without it. After a defeat by time a Continue finds it as it was.
- **Another action on the same button.** An action with `InStance` takes the place of the one in its slot while the state runs: `UnitState.ActionIn(slot)` is what the
  slot does now. What a unit is doing stays what it was at the tap, also when the state begins or ends in the middle of it or on the way: `UnitState.RunningAction`.
  `UnitConfig.ActionIn(slot)` is always the first of the two.
- **`EffectConfig.Stage`** asks for the state of the unit that gives it, at this stage or above, at the moment the effect comes. An effect of an action runs for its own time then.
  One of the `Passives` comes when the stage is reached and goes with the state. It has no end of its own, so by R39 a weaker timed buff does not switch it off. It
  pays for the last second too: 180 seconds pay 180 times. A moment that has nothing to give without the state keeps its `OncePerFight`.
- **Old fights** keep their numbers: `Stance`, `InStance` and `Stage` are in the hash and in the start number only where they say something.

## Faster items

`ItemClock`. The cooldown of an item runs faster by the sum of `StatKind.ItemSpeedUp` (all items) and the one of its `ItemType`, at most `FlowRules.ItemSpeedUpMaxBp`. 3,500: in one second 1.35
of the cooldown pass. These are stat buffs like all others, so stacking, R39, falls and events are those of the status module. Only `Equip1` to `Equip3`: never the skill, Arts or an enemy's skill.

- **`ReadyAt` is always right for the next tick** and says when the item is ready if nothing makes it faster from now on. At the end of each tick whole ticks come off it, and the rest stays in
  `ActionState.AheadBp`, so nothing drifts: a cooldown of C ticks at speed s ends after exactly C x 10,000 / (10,000 + s) ticks, rounded up once. What is left of a part of a tick when the item is ready is lost.
- **A buff of N ticks counts for N ticks**, whatever step it came in, also for an item that waited already. Whoever falls loses it in that tick.
- **`EffectKind.ItemsReady`**: all three are ready from the next tick on. Once in a fight for each unit, whatever gives it, and spent only if an item was waiting. No fall, wave or Continue gives it
  back. An item with a cooldown of `Forever` stays used.
- **Old fights** keep their numbers: `AheadBp` and `ItemsWereReadied` are in the hash, `ItemType` and `ItemSpeedUpMaxBp` in the start number only where they say something. The config hands over the last
  two only when an effect in it makes items faster (`RulesFromConfig.HasFasterItems`).

## What grows, what lasts for one action, what is paid (T-133)

- **A stat buff with `MostAtHealthBp`** is worth nothing while its giver is unhurt, `RateBp` when he has that share of his health or less, and a straight line in between, rounded down
  (`ConditionFlow.Grown`). `RunningEffect.Amount` holds what it is worth now and changes only at the end of step 8, for all units together, like `Off`. Read it with `RunningEffect.BonusBp`, never
  `RateBp`. For a giver who has fallen it is 0. One that grows adds to one that does not. Among those that grow R39 holds with what each is worth now, also between two givers. `BuffStarted` tells the most.
- **`MaxStacks`** with `CanStack`: so many on one unit, whoever gave them. One more ends the oldest and takes its place with a new time; what pays each second goes on in the same beat. Each question
  (`OnlyIf`) of a row has its own layers.
- **`ActionConfig.Bonuses`** hold for the hits of this very action, the first one too. `StatsAgainst` adds them while the damage is worked out: nothing runs, nothing is in the sheet or the hash, and there
  is no event. Only what the damage of the one who strikes reads can stand there, and it can ask about the enemy.
- **`StatKind.HealByDamage`:** that share of what goes through the barriers comes back, at the end of step 6 when all hits of the tick have landed, so it saves nobody who is at 0 by then. What a blow does
  beyond the health of its target counts, a barrier does not, and neither does damage over time. `ActionState.HealedByDamageBp` adds it up in parts of a point for the whole action, up to
  `StatusRules.HealByDamageMaxBp` of the own health. It is a heal: Disease and `HealingBp` make it smaller, after the most. `HealingUp` does not raise it.
- **`EffectKind.Drain`** takes health each second. A price, no damage: no barrier, no puzzle boss, no cleanse stops it, and it leaves the last point. Each payment is a `HealthSpent`.
- **Old fights** keep their numbers: all of this is in the hash and in the start number only where it says something.

## Auto play

**The state first.** While a unit is not in its state, auto play uses the skill or the cheapest Arts that brings it there, and saves for that, whatever Arts it is set to. Then it
uses the chosen ones. An action that is for the state only, and would change nothing there now, waits (`StanceFlow.IsWasted`), also in a rule and for a defender of the Arena. Off and
"Boss only" hold as always, and a slot with a rule is used by its rules only. Auto play does not go for the second stage by itself: that comes when the Arts that lift are the chosen ones.

An action that can only bring somebody back waits until there is somebody (`ActionConfig.OnlyRevives`, set from the config), also in a rule. It keeps its gauge and its cooldown.
One that does anything besides is used like every other. A tap is never held back.

`UnitSetup.Auto` is how a unit comes in, `SetAuto` and `SetAutoArts` change it in the fight. `AutoCheck.Find` says whether settings are allowed,
for the screen where they are made and for the server.

- **Settings.** One `AutoMode` for each `AutoSlot` (skill, Arts, three items): `On`, `BossOnly` (while a living boss is in the field) or `Off`.
  A new unit gets the modes of `combat.auto.newUnitSlots`, one for each kind of slot (R48): `AutoFromConfig.NewUnitModes`. What the player set goes over
  them. `AutoRules.NewUnitMode` holds for a slot that still has none, as in versions without that key. The numbers of `AutoMode` are not those of the config's `AutoSetting`: `AutoFromConfig.ModeOf`.
- **Arts.** Auto uses one kind of Arts and saves for it: `AutoSetup.Arts`, or `AutoRules.NewUnitArts` when it is null. If the unit cannot use
  it: the next lower one, and with nothing lower the next higher one.
- **Rules.** "If this, do that", from the top; the first one that matches and can start wins. A slot with a rule is used by its rules only.
  `Off` stops them too. An Arts rule that matches and lacks only gauge holds back the Arts rules below it.
- **A status at a level.** `EnemyHasStatus` keeps both in the one number of a rule: `AutoRule.StatusValue(StatusKind.Bleed, 2)` is 902.
- **Targets.** The enemy of the condition for `EnemyBroken`, `BossOrbsAtLeast` and `EnemyHasStatus`, else the living boss, else the nearest enemy. An item for an
  ally goes where its effect says. A tap in the same tick goes before auto.

**A team of another player on the other side** (`WaveSetup.IsTeam`, `UnitState.IsOfTeam`; the Arena, T-070). It plays like the players: step 2 by its own settings, with all its Arts and three items, in the same tick as they do.
"Enemy", "ally", "boss" and the number of enemies in a rule are seen from its side. Step 3 leaves it alone. Its hits drop orbs for it, by the same rule and from the same stream as those of the players. It takes no taps, makes no Arts Chain
and has no Continue. When both sides fall in one tick, or the time is over, it is as everywhere: the first is a victory, the second a defeat of the players. The same team on both sides wins about half (`DefenderTests.Mirror`).
`IsTeam` is in the start number only where it is set, so older fights keep theirs: `GoldenTests` holds some.

## Events

`Source` and `Target` are places in `State.Units`, -1 is nobody. `ActionId` is `ActionConfig.Id`; `ActionSerial` is the same for
everything one use of an action causes. Fields not named here are 0. Modules emit the events of their own part.

| Event | Source > Target | Other fields |
|---|---|---|
| `BattleStarted` | | |
| `WaveStarted`, `WaveCleared` | | Kind: wave from 0. At `WaveStarted` all skills of the players are ready |
| `BattleEnded` | | Kind: `BattleOutcome` |
| `BattleContinued` | | Amount: how many times by now. After it `UnitRevived` or `Healed` of each unit |
| `InputRejected` | unit, -1 for a `Continue` or a unit that is not there | Kind: `ActionRefusal`. Amount: `InputAction` |
| `AutoChanged` | unit | Kind: `AutoSlot`. Amount: `AutoMode` |
| `AutoArtsChanged` | unit | Amount: `AutoArts` |
| `ActionStarted`, `ActionFinished` | unit > aimed at | ActionId, ActionSerial. Kind: `ActionSlot`. Amount: length in ticks |
| `ActionCancelled` | unit > aimed at | ActionId, ActionSerial. Kind: `CancelReason`. Also for one that was still approaching |
| `CooldownReady` | unit | Kind: `ActionSlot` |
| `Hit` | attacker > who took it | ActionId, ActionSerial, HitIndex, Flags. Kind: `Element`. Amount: health taken. Extra: before the barrier |
| `CoverRedirected` | aimed at > defender | ActionId, ActionSerial, HitIndex |
| `BarrierAbsorbed` | > unit | Amount: absorbed. Extra: barrier left |
| `DamageOverTime` | caster > unit | Kind: `StatusKind`. Amount |
| `Healed` | healer > unit | Amount: really healed. Extra: asked for |
| `HealthSpent` | who caused it > who pays | Amount. With a price each second once a second, also 0 |
| `BreakDamaged` | attacker > boss | Amount. Extra: left on the bar. Also right after `WaveStarted`, when it arrives with a shorter one |
| `Broken` | attacker > boss | Amount: length in ticks |
| `BreakRecovered`, `BossOrbsEmptied` | > boss | |
| `BossOrbFilled` | > boss | Amount: full orbs |
| `BossWarning` | > boss | Amount: ticks until the big attack |
| `EtherDropped` | who was hit > ally who gets it | ActionSerial. Amount: gauge of this orb, 1/1000 |
| `GaugeChanged` | cause > unit | Amount: change. Extra: now. In 1/1000. Not needed for orbs |
| `GeneratorStarted`, `GeneratorEnded` | caster > unit | Kind: `GaugeCategory`. Amount: per second, 1/1000 |
| `StatusLanded`, `StatusResisted`, `StatusEnded` | caster > unit | Kind: `StatusKind`. Amount: length in ticks. Extra: level |
| `BuffStarted`, `BuffEnded` | caster > unit | Kind: `StatKind`. Amount: basis points, the most of one that grows. Extra: length in ticks |
| `BarrierStarted`, `BarrierEnded` | caster > unit | Amount: total. Extra: length in ticks |
| `CoverStarted`, `CoverEnded` | defender > covered | Amount: length in ticks |
| `TauntStarted`, `TauntEnded` | caster > unit | Amount: length in ticks |
| `Pushed` | pusher > unit | Amount: distance, 1/1000 |
| `UnitDied` | > unit | |
| `UnitRevived` | > unit | Amount: health |
| `StanceStarted`, `StanceRaised` | unit > itself | Kind: the stage it has now. Amount: ticks until it ends |
| `StanceEnded` | unit > itself | Kind: the stage it had. Before the `BuffEnded` of what goes with it, and before `UnitDied` |
| `ArtsChained` | unit > aimed at | ActionId, ActionSerial. Amount: links. Extra: what they add to the damage, basis points. Right after its `ActionStarted`, only with a link |

`Flow` emits `Hit`, `CoverRedirected`, `HealthSpent` (`Status` those of a `Drain`), everything about actions, waves, inputs, deaths and revives. The rest
comes from the module of its section.
