# AutoSettings: what Auto does with a hero

Reached by Auto on the page of the hero (`UnitPlaces.Auto`). The server keeps it: `server/Game.Server/AutoSettings/README.md`. How a screen is made: `Menu/README.md`.

- **`AutoBook`** says what there is to choose, all out of the config and the hero: never an item that is not worn, Arts that are not there yet, a wave or an
  ailment that no fight has. A new condition of the sim needs `auto.if.[name]`, `auto.pick.[name]`, and a line each in `Values` and `ValueWords`.
- **`AutoPlan`** is all that is set. As it is with a new hero, null goes to the server, so that such a hero follows when the config changes.
- **Every tap is sent at once** and shows when the server took it. A new rule is sent only when both halves are chosen: one with half a condition would hold its action back.
- **The page says what the fight does:** what has a rule waits for it, Off stops rules too, and a rule for something the hero cannot do rests and says why (`AutoModule`).

## For whoever begins a fight

`KeptAutos`: `LoadAsync(desk)` when the page comes up, `Of(unit)` for each unit at the start, ready for `StartBattleRequest.Auto`, `SetDefenseRequest.Auto` and
their like. Null is a new hero's. With the tick for Auto taken away everything stays Off as before, and nobody needs to ask.

It has the two methods of `IAutoSettings` in `Quests/` (T-190). When both are on main, `Game.Quests` goes into the references of the asmdef, and into `AutoSettingsFeature`:

```csharp
private sealed class ForQuests : KeptAutos, IAutoSettings { }
// in Register:
QuestFight.Settings = new ForQuests();
```

The team page of the Arena and the room of a raid send `Auto` too, and can use it in the same way.

## Looked at

No screen of the reference shows this page, so there is nothing to lay beside it. The plate, the rows and the buttons are those of the page of the hero.
Preview without Unity: `--filter FullyQualifiedName~AutoSettings`, then `Units/README.md`. Screens `Auto-new`, `Auto-when`, `Auto`, `Auto-foot`; in Unity `unit-auto`.
