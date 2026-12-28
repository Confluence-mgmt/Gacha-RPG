# AutoSettings: what Auto does with a hero

Reached by Auto on the page of the hero (`UnitPlaces.Auto`). The server keeps it: `server/Game.Server/AutoSettings/README.md`. How a screen is made: `Menu/README.md`.

- **`AutoBook`** says what there is to choose, all out of the config and the hero: never an item that is not worn, Arts that are not there yet, a wave or an
  ailment that no fight has. A new condition of the sim needs `auto.if.[name]`, `auto.pick.[name]`, and a line each in `Values` and `ValueWords`.
- **`AutoPlan`** is all that is set. As it is with a new hero, null goes to the server, so that such a hero follows when the config changes.
- **Every tap is sent at once** and shows when the server took it. A new rule is sent only when both halves are chosen: one with half a condition would hold its action back.
- **The page says what the fight does:** what has a rule waits for it, Off stops rules too, and a rule for something the hero cannot do rests and says why (`AutoModule`).

## Where it counts

- **A stage:** `KeptAutos` is the place that `Quests/` asks (`QuestFight.Settings`): it loads when the page with Battle comes up, and the start only reads.
- **The Arena and a raid room:** the app sends no settings, and the server takes those of the player. A defense keeps those of the moment in which it was saved, and the page says so.
- **Two phones:** each change brings the `Seen` of the look before it. When another phone was faster the page says so and shows how it is.

## Looked at

No screen of the reference shows this page, so there is nothing to lay beside it. The hero stands behind the list and answers to what is set (`Answer`).
Four blind judges gave 7, 10, 9 and 10 of 14, the last one with nothing broken (R106). What is missing: painted signs of our own for skill, Arts, a spear and an empty place, a face
of the hero for each answer, and a line that says what each kind of Arts is. The soft ends of the list are the two pictures of `MoneyShop/Resources`; the preview does not look into that folder yet.
Preview without Unity: `--filter FullyQualifiedName~AutoSettings`, then `Units/README.md`. Screens `Auto-new`, `Auto-when`, `Auto`, `Auto-foot`.
Unity draws no picture of it yet: `NoPictureIsLeftOut` allows 1078 s for all of them, main is at 1070 and a screen costs 9. With room there: a line `unit-auto` in
`ci/screens.txt`, and a test with `Captures.Of("unit-auto", ...)` along the way of `TheHeroLeadsHere`.
