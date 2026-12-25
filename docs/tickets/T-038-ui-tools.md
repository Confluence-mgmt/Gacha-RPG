## T-038 Screen capture and check tools

**User:** (Builders) Every screen is measured before anybody judges it

**Lane:** parallel

**Read:** This file is enough. The laws and the sections of the design add-on it needs are copied below. Rulings that apply:

- R7: Each ticket adds its own file in `scripts/check.d/`. Nobody edits `scripts/check.sh`
- R24: No third-party skill, agent plugin, prompt pack or community MCP server or bridge. Ordinary well-known libraries from the official package source, pinned, are allowed
- R19: Look the standard answer up first and name the source

**Borrows:** WCAG 2.2 for contrast, Apple Human Interface Guidelines for sizes. Pillow and NumPy

**Owns:** `tools/ui/` `scripts/check.d/63-ui.sh`

**Stays out of:** `client/`: Unity code that writes the captures comes with T-039

**Blocked by:** none

**Done when:**
1. One documented format: a capture folder holds the picture, and `layout.json` with every element (kind, rectangle, hit area, text size, text color, part name, token names) and the safe area → `ui_format_documented`
2. Red for: text under 30 px on the 1080 canvas, contrast under 4.5 to 1 measured in the picture, also with dimmed text, tap areas under 124 px, anything outside the safe area, overlaps, cut-off text, a color, size or font that is no token → `ui_check_catches_each_fault`
3. Each good example passes, each broken example fails for its own reason only → `ui_check_no_false_alarm`
4. It asks for small, tall and tablet, and the five states, and names what is missing → `ui_check_wants_every_capture`
5. It builds the folder for the judge: neutral names, the brief and the table of 12.1, nothing else → `ui_judge_folder`

**Must-hold:** 2

**Notes:** Our own measuring code from the parked T-025 may be reused: `git show 7bab51c312d6c5497f223b8d07f68997f6e46403:art-src/style/lib/measure.js` and its text cases. Capture sizes: 1080 x 1920, 1080 x 2340, a tablet. Test with pictures you draw by code. The five states are normal, loading, empty, error and locked with the reason (spec 14.2). Named exceptions need a reason in the file.

**Levels in the add-on:** [GS] and [STD] build as written. [GS~] allow a few percent. [OURS] build it, keep the value in a token or config file.

---

# Copied from docs/GACHA_RPG_SPEC.md, version 3.0

#### 2. Laws

Breaking one of these makes the game wrong, not just unfinished. Each has an automated test.

1. **The server decides everything of value.** Rolls, drops, currency, ownership, battle results. The phone shows and asks.
2. **Combat code exists once.** `Game.Sim` runs in the app and on the server. Nobody writes a second version.
3. **Same input, same result.** The same seed and the same player inputs give the same battle on every device.
4. **No balance number in code.** Every tunable number lives in `/config` and is checked by a validator.
5. **Nothing is granted or charged twice.** Every request that changes something carries a request id. A repeat returns the first answer.
6. **The odds shown are the odds rolled.** The odds screen and the roller read the same config. A test proves it.
7. **No GS files, ever.** No GS art, sound, story text, screenshots or extracted data in the repo, in AI prompts, or as AI reference images. GS terms are allowed only in the strings file, until Phase 9.
8. **Every generated asset has a record.** Tool, model, prompt, date, licence terms, and what a person changed (15.8).


---

# Copied from docs/DESIGN_ADDON.md, version 1.1

It wins over the spec text above in the eight points of its section 1. Pictures named here are in `docs/design-reference/`: position, size, order and time only, never their look.

##### 4.3 Starting values for direction A [OURS]

| Name | Value | Use |
|---|---|---|
| Night | #101B26 | Screen background |
| Enamel | #1B2C3A | Panels |
| Chalk | #EEF2EC | Main text |
| Mist | #A3B6BC | Secondary text |
| Bronze | #E2A25B | Rewards and rarity only |
| Verdigris | #5DB5A4 | Selected, progress, positive |
| Molten | #F27A45 | The one main action, with Night-colored text |
| Alarm | #FF6B5E | Danger and loss |

Elements keep GS's familiar logic of red, blue, green, yellow and purple [GS], and each also has its own shape. Element colors never appear on ordinary buttons.

**Type.** Two families: one with character for headings and battle words, one plain and narrow for text and numbers. Candidates for text: Barlow Semi Condensed, Saira Condensed. The heading face is chosen in D02 from at least six real candidates. Avoid Cinzel, Inter, Roboto and Poppins, which make a game look like a template. Licences are recorded. Numbers use equal-width digits so they do not jump.

**Sizes,** on a design canvas 1080 wide:

| Use | Size |
|---|---|
| Smallest text allowed anywhere | 30 px |
| Body | 40 px |
| Button | 46 px |
| Section title | 56 px |
| Screen title | 72 px |
| Battle words such as Broken | 150 px and up |

**Spacing:** steps of 8, 16, 24, 40, 64. **Tap targets:** at least 124 px in both directions, about 44 points [STD]. **Corners:** 6 px on panels, never large pills except for a counter.

##### 4.4 Parts to build once

Main button, second button, danger button, icon button, tab, panel, pop-up, bottom bar, top bar, unit card (small, medium, battle), item card, currency chip, progress ring, progress bar, star row, element badge, timer flag, banner card, list row, slider, switch, toast, empty state, speech box, sticker, number roller.

Each part has these states: normal, pressed, disabled, loading, selected, new. Each is shown in one gallery scene inside the app. **No screen may draw its own version of a part.** A script fails the build if a screen file uses a color, size or font that is not in the token file.

#### 5. Rules for every menu screen

1. **One main action.** One Molten button at most, always bottom right or bottom centre, always within thumb reach.
2. **Three-second test.** A new person can say what the screen is for and what to do next.
3. **The character is never a decoration.** If a character is on screen, it is large, or it is a clear card. No half-hidden figures.
4. **Something is alive.** Every main screen has one slow movement: a figure breathing, cloth, clouds, light. One, not five.
5. **Red marks mean action.** A mark appears only when something can be claimed or will expire today. Opening the screen clears it.
6. **Text is text.** No words inside pictures, ever. This also makes translation possible.
7. **Numbers show change.** Any stat that changes shows old, new and the difference.
8. **Back is always bottom left.** Swipe back works too.
9. **No dead ends.** Missing something links to where to get it.
10. **Waiting is designed.** Shapes of the coming content appear at once. A spinner alone is not allowed.

##### 5.1 The menus are one island

Picture: `09_island_tabs_and_events.png`.

The five main tabs are places on the apprentice's island, joined left to right: **Guild hall, Forge (Equip), Bell tower (Home), Barracks (Units), Summoning cliff.** Changing tab slides the view along the island in 300 ms with near and far layers moving at different speeds. The time of day follows the player's clock. Each place has one person who works there.

Cost control: one wide painting cut into five views with 3 depth layers. Screens deeper than the first level use a plain blurred still of that place, so lists stay easy to read.

##### 5.2 Events are a new skin on the same bones

An event changes four things only: background, stage-bar material, one accent color, and the music. Layout, buttons and text sizes never change. One event skin is one art ticket, no code.

##### 5.3 Home layout, on a 1080 x 2340 canvas

Picture: `03_home_gs_and_ours.png`.

| Area | Height from top | Content |
|---|---|---|
| Top bar | 140 to 250 | Name and rank, energy, crystals |
| Character | Full screen behind | The chosen unit, breathing, reacts to a tap with a voice line |
| Upper left | 280 to 460 | One event card |
| Upper right | 280 to 620 | Mail, Missions, News |
| Centre bottom | 1500 to 1980 | **Play**, a large bell. **Raid** on its left with the number of open friend rooms. **Arena** on its right |
| Bottom bar | 2040 to 2240 | Guild, Equip, Home, Units, Summon, in island order, on a slight curve with Home raised |

Menu is the button at the far right of the top bar and holds shop, friends, settings and help. Shop also opens from the crystal counter. Striking the Play bell swings it and rings the whole screen once.

#### 12. How agents build a screen

**The maker is never the judge.** This section is our own workflow. Save it as a skill or rule file inside our own repo if that helps the loop. Nothing here needs a download.

1. **Brief.** One page: what the player wants here, the one main action, the two facts needed first, the five states from spec 14.2.
2. **Anchor.** Pick one shipped screen as the quality bar. Write its anatomy in words. Up to two more games may lend one named idea each.
3. **Grey version.** Layout only, no color, on the real phone size. Fix order and size now.
4. **Build** from the parts in 4.4, with real data, including the longest names.
5. **Capture** from the running game: small, tall and tablet, five states, and a 3-second clip of opening and pressing.
6. **Check by script:** text size, contrast of at least 4.5 to 1 for text, tap size, safe areas, tokens only, no overlaps.
7. **Judge.** A fresh agent sees only the brief, the captures and the table below. It did not see the build.
8. **Fix the top three problems.** Go back to step 5. At most three rounds. Then the founder sees it with the judge's notes.

##### 12.1 Score, 0 to 2 for each row

| Row | 0 | 2 |
|---|---|---|
| Order | The main action is lost | The next step is obvious in three seconds |
| Surfaces | Unrelated boxes | One material and one edge rule |
| Type | Hard to read | Clear roles, steady numbers |
| Controls | States look the same | State is shown by shape or word, not only color |
| Icons | Could be swapped | Different shapes at real size |
| Character | Decoration | The reason you look at the screen |
| Life | A still picture | One good movement, instant touch answer |
| Ours | Could be any game | Could only be this world |

**Pass: 14 of 16, with no zero.** "Ours" must be 2 for Home, Battle, Summon and Results.

##### 12.2 Instant fail

Any one of these sends it back, whatever the score.

- Purple to blue gradient background, glass blur panels, or glow on everything.
- Gold frames on black used as a shortcut for "premium".
- A grid of identical rounded cards used because nothing better was designed.
- Emoji or stock icons. Icons from two different families.
- Words inside a generated image.
- A default engine button or font.
- Broken hands, straps that end nowhere, unreadable symbols, light from two directions.
- A particle effect with no cause.
- Everything fades in the same way.
- Placeholder text or a claim the game does not support.

##### 12.3 Making interface art with AI

- Generate **empty** pieces: one frame, one plate, one icon. Never a finished screen.
- Pieces that stretch are cut into nine parts so corners keep their shape. Bars are filled by code, not by pictures.
- Icons are made as a full set in one session from one approved master icon, then redrawn to a shared grid.
- Every piece gets a clean-up pass and an asset record (law 8).
