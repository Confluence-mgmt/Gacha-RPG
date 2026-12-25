# Equipment: wear, enhance, limit break, craft

`ItemWorkshop` holds the rules, without a database. `EquipmentBook` has them with the items and units of the live config, and works out a whole step as a `Plan`: its mark, why it cannot be done, what the player is shown, what to save. `EquipmentReader` reads and asks for the plan. `EquipmentService` either shows it (preview) or saves it (step). A rule stands only in `ItemWorkshop`.

## For the app

1. Load a screen: `GetUnitEquipment`, `GetItem` or `GetRecipes`.
2. The player picks something: make the request once and send it to its preview, `Get<Step>Preview`. It answers with all that the step will answer, or with `Refused`, the code why not, and `Missing`, what is short. The form is that of growth (ruling R51). The app needs no rule of its own.
3. The player says yes: put the `Seen` of that preview into the same request and send it to the step. The mark stands for the step and all that it touches: the item, each copy, both units and what they wear, the rules and prices. The way of ETag and If-Match (RFC 9110, 13.1.1).
4. `equipment_changed`: something is different by now. Nothing was charged. Ask for the preview again and let the player decide anew, never tap for them.
5. Any refused step brings `EquipmentRefused.Of(refusal)`: what is missing, and the unit, item or recipe as it is now. After `Equip` the other items of the list are not in it, they are too many: load `GetUnitEquipment` again.

- An item that another unit wears: ask for the preview with `TakeFromOther`. `Step.TakenFrom` is the unit that would lose it. Ask the player, then send it.
- To empty a slot: `Equip` with item 0.
- No answer came? Send the same object again (server/README.md). A second tap is another request with the same mark, so it is refused and never a second step. For crafting, `crafting` counts how often a player used a recipe, only for that.

## For other features

- **Battles (T-052):** `EquipmentBook.Of(config).Rules` is the `ItemWorkshop`. `NumbersOf` gives what an item is worth. The seam `IItemNumbers` wants exactly that.
- **The story (T-058):** register an `IChaptersWon`. Until then nobody has won a chapter, and recipes that wait for one stay closed. The unlock `EquipmentUpgrade` is not asked for yet: nothing saves unlocks.

## Until the config has the numbers (T-055)

`EquipmentTerms.From` is the one place. The spec has the slots, 10 breaks and the 3%, ruling R42 the rest of the wearing. Missing, and so closed with an error in the log when the config has items: the levels with their prices (enhancing), a material for each stone (breaking with stones), and the recipes (crafting). A recipe also needs the moment from which players may hear of it, and there must be a limit for how many are crafted at once.

The server does not start when a price names an unknown item, when a unit has slots that do not fit, or when `growth.json` has `steps`, because no code of equipment reads them yet.
