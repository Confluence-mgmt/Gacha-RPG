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

- `UiKit/Logic/Parts.cs`: a look may bring a plate painted for one color or one sign. Banners and portraits cover their place instead of being stretched. A banner takes `[picture]-banner` if the look has one.
- `UiKit/Resources/UiKit/battle.layout.json`, the sample of the kit: the tank is 1.4 times a normal hero (R77), the healer is light, two numbers leave the boss's head free and are no longer those of the reference.
- The other samples of the kit: each element shows a hero of that element (`face` fire, `face2` water, `face3` earth, `face4` light, `face5` dark, `fighter` the same).
- `ShopScreens/Logic/ShopPage.cs`, one word: the Shop asks for its own top bar, because its two lines of text lie where Home has gold lines.
- Tests that named colors, sizes or the font of the old look name those of this one. No limit was changed.

## Measured

- Contrast (`tools/ui`): both samples and the real Home pass on all three glasses. In the real fight one damage number is reported (2.85 to 1). It is half faded out at that moment.
- Flashes: the first version broke the limit for large flashes, because its element colors were white and the light of every hit uses them. Now they are real colors, and the limit holds.
- Seen by eye on the tall phone, in the preview and not in Unity: 23 other screens. After the last changes only Shop, Missions, Guild, Quests, the paused fight and the team page again.
- `tools/ui` reports one fault on the paused fight and on its results. It is one of the capture and older than this change: the picture shows the 41 words of the fight behind the dark layer, and `layout.json` does not list them. The player sees nothing wrong.

## Portraits

Each hero has a face point: the middle of the head and its height. The head always stands at the same place in the same size, so on every card it is whole, also under the
Arts band. Checked for all ten heroes on the battle card, a tall card and a square one. A new hero needs one line in `faces.json`.

## Stand-ins and open points

- Healer and witch in the battle sample, and the water hero in the real fight, are scaled down paintings until their battle figures are drawn (T-030). Kaeda and the tank are real pixel figures.
- The real fight screen still places the figures small and close together, and shrinks the tank: `FieldLayout`, T-137.
- A look that brings its own `button` still inherits the painted `button-heal` and so on from Plain. It has to bring those too.
- Not begun: a touch that the phone takes away reaches the buttons as a click; there is no crown sign.
- Up to five state signs lie over the lower part of the face: `BattleOverlay/Logic/CardPanel.cs:54`. The portraits now sit higher and smaller, so the chin is clear.
- "True Arts" and "Super Arts" are plain words on a gold band. An emblem of metal and glow needs code: `CardPanel.cs:119` and `:126` set picture and color themselves. For T-098.
- Menus and units have only these five stand-in faces, by number and not by hero: `Menu/Logic/Things.cs:58` and `:61`.

What the judge would still like, not done here: a darker strip under the yellow lines of the battle, two items that share a picture, the unit list that ends above "Back", a dark
ground behind the numbers of the unit page, a plus on the empty third place of a team, a bigger hero on Enhance, more room at the edges of the screen, names for "Reeds" and "Lamps" (T-140).
The judge's words: `docs/style/judge.md`.
