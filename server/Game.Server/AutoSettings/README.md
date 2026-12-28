# What Auto does with each unit (spec 6.9)

One row in `auto_settings` for each unit whose player changed something: On, Boss only or Off for the skill, the Arts and the three items, which Arts Auto
saves for, and up to five rules in their order. No row: as a new unit has it (`combat.auto`, ruling R48).

- **What may be saved** is what a start takes: `Fighters.Allows`, the same question in both places. Behind it is `AutoCheck` of the sim, and the conditions that the config offers.
- **The app** asks `GetAutoSettings` before a fight, for all units at once, and puts the answers into `StartBattleRequest.Auto`, `SetDefenseRequest.Auto` and their like, as they are.
- **On the server**, `IUnitAuto.OfAsync(change, units)` gives the same to a feature that has no phone to ask.
- **A config that offers less than before** stops no start: what does not fit any more counts as not saved, until it fits again or is saved anew.
- **A unit that is used up** takes its settings along (`ON DELETE CASCADE`: they have no history and mean nothing alone).

## The hook in the Arena

Not there yet. In `ArenaService.TeamAsync`, with `IUnitAuto autos` in the constructor, so that a team that is sent without settings fights with those of its player:

```csharp
var each = auto is { Length: > 0 } ? auto : await autos.OfAsync(change, units);
```

The app sends no `Auto` there then. The copy of a defense is fixed when it is saved, as its equipment is: other settings count from the next `SetDefense` on.
