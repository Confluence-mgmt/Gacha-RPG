# The look, second round (T-076)

**Forge at dusk**: black iron and gold round deep glowing enamel, cut corners with leaves and red gems, a violet sunset over floating islands. Picture 2b of the
heroes set the tone. Headings in Grenze, everything small in Barlow Semi Condensed. No bells anywhere; Summon is a portal.

**One proposal, not two.** The ticket asked for two. The person saw the first Home and said it goes the right way, so the orchestrator dropped the second one.

## Where it is

| What | Where |
|---|---|
| Pictures, colors, sizes, letters | `client/Assets/Art/UiKit/Resources/Looks/Plain` |
| How it is put together | `client/Assets/Art/UiKit/Paint~/look.py`, portraits from `faces.json` |
| Paid pictures: model, prompt, terms, cost | `art-src/units/menu` |
| The rule for painted plates | `client/Assets/Game/UiKit/README.md`, "Painted plates" |

## What was changed besides pictures and tokens

- `UiKit/Logic/Parts.cs`: a look may bring a plate painted for one color or one sign. Banners and portraits cover their place instead of being stretched.
- `UiKit/Resources/UiKit/battle.layout.json`, the sample of the kit: the tank is 1.4 times a normal hero (R77), the healer is light, two numbers leave the boss's head free.
- Tests that named colors, sizes or the font of the old look name those of this one. No limit was changed.

## Measured

- Contrast (`tools/ui`): both samples and the real Home pass on all three glasses. In the real fight one damage number is reported (2.85 to 1). It is half faded out at that moment.
- Flashes: the first version broke the limit for large flashes, because its element colors were white and the light of every hit uses them. Now they are real colors, and the limit holds.
- Seen by eye on the tall phone, in the preview and not in Unity: 23 other screens.

## Portraits

Each hero has a face point: the middle of the head and its height. The head always stands at the same place in the same size, so on every card it is whole, also under the
Arts band. Checked for all ten heroes on the battle card, a tall card and a square one. A new hero needs one line in `faces.json`.

## Stand-ins and open points

- Healer and witch in the fight are scaled down paintings until their battle figures are drawn. Kaeda and the tank are real pixel figures.
- The real fight screen still places the figures small and close together, and shrinks the tank: `FieldLayout`, T-137.
- A look that brings its own `button` still inherits the painted `button-heal` and so on from Plain. It has to bring those too.
- Not begun: a touch that the phone takes away reaches the buttons as a click; there is no crown sign.
- The judge has not seen it yet.
