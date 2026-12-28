# Equipment: wear, enhance, limit break, craft

`ItemWorkshop` holds the rules, without a database. `EquipmentBook` has them with the items and units of the live config, and works out a whole step as a `Plan`: its mark, why it cannot be done, what the player is shown, what to save. `EquipmentReader` reads and asks for the plan. `EquipmentService` either shows it (preview) or saves it (step). A rule stands only in `ItemWorkshop`.

## For the app

1. Load a screen: `GetUnitEquipment`, `GetItem` or `GetRecipes`.
2. The player picks something: make the request once and send it to its preview, `Get<Step>Preview`. It answers with all that the step will answer, or with `Refused`, the code why not, and `Missing`, what is short. The form is that of growth (ruling R51). The app needs no rule of its own.
3. The player says yes: put the `Seen` of that preview into the same request and send it to the step. The mark stands for the step and all that it touches: the item, each copy, both units and what they wear, the rules and prices. The way of ETag and If-Match (RFC 9110, 13.1.1).
4. `equipment_changed`: something is different by now. Nothing was charged. Ask for the preview again and let the player decide anew, never tap for them.
5. Any refused step brings `EquipmentRefused.Of(refusal)`: what is missing, and the unit, item or recipe as it is now. After `Equip` the other items of the list are not in it, they are too many: load `GetUnitEquipment` again.

- An item that another unit wears: ask for the preview with `TakeFromOther`. `Step.TakenFrom` is the unit that would lose it. Ask the player, then send it.
- Several breaks in one tap: `LimitBreakItem` takes `Copies` or `Breaks` with stones, not both. All or nothing. As many as the item has breaks left (`GetItemReply.MaxBreaks`), so ten at most. `Blocked` of the preview names each copy that may not be used. Each break counts for the missions.
- To empty a slot: `Equip` with item 0.
- No answer came? Send the same object again (server/README.md). A second tap is another request with the same mark, so it is refused and never a second step. For crafting, `crafting` counts how often a player used a recipe, only for that.

## For other features

- **Battles (T-052):** `EquipmentBook.Of(config).Rules` is the `ItemWorkshop`. `NumbersOf` gives what an item is worth. The seam `IItemNumbers` wants exactly that.
- **The story:** `Progress/StoryAnswers.cs` registers its `IChaptersWon`, so a recipe opens once its chapter is won. Enhancing and limit breaks also need the unlock `EquipmentUpgrade`: the step and its preview ask in the same place (`EquipmentReader.OrLockedAsync`).

## The numbers

All in `config/equipment.json`: `rules` (slots, breaks, stones, one table of levels with prices for each number of stars) and `recipes`. What is ours and not from the spec stands in `config/README.md`. `EquipmentTerms.From` reads them, and `EconomyIsReadTests` changes each once to see that it counts. The server does not start when a price, a stone or a unit's slots do not fit. A recipe with `startsAt` is unknown to everybody before that moment. From awakening on `startAwakened` and `maxAwakened` of a slot count.

The recipes of today open when chapter 1 is won.
