## T-021 Battle controls and overlay

**User:** Taps, flicks and drags, and always knows what is ready

**Lane:** serial

**Read:** Ruling R58 (`docs/RULINGS.md`): a plain look now. This file is enough. The spec sections 14.3, 14.4, 6.1, 6.3, 6.7, 4.2 and the laws are copied below. Rulings that apply:

- R6: A solo cut-in is a pause of the display. The sim does not tick during it, so length and skipping never change a result or a replay
- R8: Client logic is plain C# compiled and tested by `dotnet` too. Unity builds run in their own GitHub workflow, so the fast check stays under 5 minutes (19.1)

**Borrows:** The layout of `01_battle_gs_and_ours.png` and `02_battle_states.png`. uGUI (C5). Only parts and tokens of T-040

**Owns:** `client/Assets/Game/BattleOverlay/` `docs/style/battle-score.md`

**Stays out of:** `client/Assets/Scenes/` (T-020 owns Battle.unity), `client/Assets/Game/BattleView/`

**Blocked by:** T-020, T-040

**Done when:**
1. Tap a card for Skill. Flick up once, twice, three times for the Arts levels → `GestureTests.AllActions`
2. A flick that is let go too early does nothing → `GestureTests.EarlyRelease`
3. Tap an item to use it, drag it onto a column to choose the ally, hold it to read it. Valid columns light up, the rest dims → `GestureTests.ItemTapDragHold`
4. Solo: the display pauses while the text of an item is open, not during a quick drag. Co-op never pauses. The battle hash does not change → `OverlayTests.HoldPausesSoloOnly`
5. Boss strip, cards, items and Auto stand where the table of the fight in `docs/REFERENCE_TOUR.md` says, on small phone, tall phone and tablet; nothing overlaps or is cut off → `ScreenshotTests.Battle`
6. The boss strip marks the health where the boss changes, and shows its active rules in at most two short lines above the strip, from config. Each smaller enemy has a small name and bar. A miss says so → `OverlayTests.BossRulesAndMarks`
7. Cards as in 6.3: status row under the face with at most 5 and "+n", three rings, ready, low health, dead → `OverlayTests.CardStates`
8. At most 8 numbers on screen, hits within 0.3 s join. Critical, weak, resisted and healing differ by shape or sign, not only by color → `OverlayTests.NumbersStayReadable`
9. Results over the frozen field, defeat and Continue. Results and Pause show damage, damage taken, healing and Break for each unit, taken from the events of the sim → `OverlayTests.EndScreens`
10. A new player casts Arts within 60 seconds with no help, captures are attached. The score for looks waits for T-076 (R58) → `docs/style/battle-score.md`

**Must-hold:** 3

**Notes:** **R59 (new, wins over the layouts below):** Places, sizes, ways and times follow `docs/REFERENCE_TOUR.md` one to one. Our own pictures, frames, names. A super critical carries both flags, `Critical` and `SuperCritical`: check super first. Look at the real screenshots first: `docs/REFERENCE_SCREENS.md` says where they are and what to see. Texts come from `/strings`.

**Tags in the spec:** [GS] build as written. [OURS] build it, the number may be tuned in config. [CHECK] build it behind a config value.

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

##### 14.3 Battle overlay

- Bottom: four unit cards. Each shows health, gauge in 100-point segments, skill ring, three equipment buttons, status icons.
- Boss strip directly above the unit cards, under the field: element, name, health with number of bars left, 5 orbs, break bar, status icons (add-on C3).
- A ready Arts card pulses. The swipe has a clear pull and release feel.
- Top right: speed, pause. Auto at the right edge above the boss strip (add-on 6.1).
- Big damage numbers. Critical, super critical, weak and resisted each look different, not by color alone.

##### 14.4 Comfort settings

Text size, reduced flashes, reduced shake, color-blind safe element shapes, battery saver at 30 frames, separate volume for music, effects and voice.

**Done when:** every screen is captured by the screenshot test on a small phone, a large phone and a tablet in all five states, and nothing overlaps or cuts off.

##### 6.1 Shape

- Real time, side view. On screen: enemies on the left, the party on the right, facing left [GS] (add-on C2). The sim keeps its own coordinates, the client mirrors the view.
- **4 units, all yours.** There is no borrowed fifth unit [GS].
- Usually 3 waves, with the boss in the last [GS]. Config allows 1 to 5.
- Skills are fully charged at the start of every wave [GS].
- Defeat offers Continue: 5 crystals, full heal, price never rises. Continuing fails the stage's bonus goals.

##### 6.3 What a unit can do

| Action | Cost | Input | Typical power |
|---|---|---|---|
| Basic attack | None | Automatic | 100% |
| Skill | Cooldown, 10 to 18 s | Tap | 1,800 to 3,500% [GS] |
| Arts | 100 gauge | Swipe up | 15,000 to 30,000% [GS] |
| True Arts, Awoken units | 200 gauge | Swipe up twice | 30,000 to 100,000% [GS] |
| Super Arts, Ascended units | 300 gauge | Swipe up three times | 100,000 to 180,000% [OURS] |
| Equipment 1 to 3 | Own cooldown, 20 to 60 s | Tap the item, or drag it onto the column of an ally. Hold to read it (add-on C4) | Varies |

- Using a skill cancels the unit's basic attack in progress.
- Arts play a cut-in of 0.8 s. True Arts 1.2 s. Super Arts 2.0 s. In solo play the battle pauses for the cut-in. In co-op it does not pause, and only the caster sees the full cut-in.
- Cut-ins can be shortened or turned off in settings.

##### 6.7 Break and the boss gauge

- Bosses have a **break bar** separate from health. Every action has its own break value: skills 600 to 1,800, Arts 1,000 to 3,000, True Arts 2,000 to 4,000, equipment 0 to 1,500 [GS].
- At zero the boss is **Broken for 10 seconds**, cannot act, and takes more damage. The bar then refills.
- Bosses also fill **5 orbs** over time. At 5 orbs they cast their big attack [GS]. Breaking the boss or hitting it with Paralysis, Freeze or Faint cancels the cast and empties the orbs.
- Base orb time is 5 seconds each. The big attack shows a 2-second warning.
- Some bosses take damage only while Broken, or only from one kind of damage. This is how bosses become puzzles.

##### 4.2 Unity rules for parallel agents

- Force Text serialization and Visible Meta Files are on. Every `.meta` file is committed with its asset.
- One git worktree per agent. `Library/` is never committed.
- **Scenes, prefabs and shared assets have one owner at a time.** Only integration tickets touch them.
- There are four scenes: Boot, Home, Battle, ArtLab. Everything else is built from code, UI files and config, so most tickets only add new files.
- Each feature folder has its own `.asmdef`.
- Logic lives in plain C# classes with tests. MonoBehaviours stay thin.
- Use Unity's official command line tool and its built-in MCP mode only. No community bridge (add-on C8).


---

# Copied from docs/DESIGN_ADDON.md, version 1.1

It wins over the spec text above in the eight points of its section 1. Pictures named here are in `docs/design-reference/`: position, size, order and time only, never their look.

#### 1. Corrections to the spec that apply here

| # | Spec section | The spec says | Correct version |
|---|---|---|---|
| C1 | 14.1 | Battle is landscape | **Battle is portrait** [GS]. The whole app is locked to portrait |
| C3 | 14.3 | Boss bar at the top of the screen | **Boss bar sits under the field, directly above the unit cards** [GS]. Layout in section 6 |
| C4 | 6.3 | Tap an equipment item to use it | Tap still works. Also **drag an item onto an ally's column to choose who gets it, and hold an item to read what it does** [GS]. In solo, the fight pauses while the text is open. A quick drag does not pause it. Co-op never pauses. The existing `targetSlot` input carries the choice |
| C5 | 3.2 | UI Toolkit for all menus, uGUI for the battle | Keep UI Toolkit for ordinary menus. Build **battle, summon reveal, results, and level-up or evolve celebrations in uGUI**. Unity's 6.3 manual recommends uGUI for in-game UI and lists animation clips and Timeline as supported there and not in UI Toolkit |

##### 6.1 Layout, on a 1080 x 2340 canvas

GS gives about half the screen to the fight and the lower half to the thumbs [GS]. We keep that.

| Area | From | To | Content |
|---|---|---|---|
| Field | 0 | 1190 | The fight. The background runs under the notch |
| Top strip, over the field | 140 | 220 | Loot count left. Speed and pause right. In co-op, connection state |
| Boss strip | 1190 | 1330 | Element, name, health with bars left, five orbs, Break bar. **Auto** sits at the right edge above it |
| Unit cards | 1340 | 1700 | Four cards, 249 wide, 12 apart |
| Equipment | 1710 | 2202 | 3 rows of 4. Each button 249 x 156. Each column belongs to the card above it |
| Safe area | 2210 | 2340 | Empty |

**Short phones, 1080 x 1920:** the field shrinks to 870. Cards and equipment keep their size. **Tablets:** the controls keep their width and sit centred, and the field fills the sides.

##### 6.3 Unit card

- The face is always visible. **Status icons go in one row of at most 5 below the face,** with "+3" if there are more. Hold the card to read them all.
- Gauge: three bell rings fill one after another for 100, 200 and 300.
- Skill ready: the card's lower edge lights. Arts ready: the whole card lifts 8 px and one ring pulses each second. True and Super Arts add a second and third ring and their own word.
- Low health: the frame cracks and the card edge turns to Alarm. Not only a color change.
- Dead: the card drops, turns grey and shows the revive time.

##### 6.4 Equipment button

Picture on the left, cooldown fills from the bottom, small target sign in the corner. Names appear on hold, because twelve names at this size cannot be read. While dragging, valid columns light up and the rest dim, as GS does [GS].

##### 6.5 Numbers and words

- Normal hits small and quick. Critical larger with a jagged edge. Weak and Resisted carry their own sign. Healing rises, damage falls.
- Hits on the same target within 0.3 s join into one growing total. **At most 8 numbers on screen.** GS lets them pile up until none can be read, and we do not.
- Total damage of an Arts appears once at the end, big.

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

##### 4.2 The rule that keeps it from looking cheap

**Rich material is allowed in only four places:** the main button of a screen, rarity frames, the bottom bar, and reward moments. Everything else is flat, quiet and precise. If everything shines, nothing does.

##### 4.4 Parts to build once

Main button, second button, danger button, icon button, tab, panel, pop-up, bottom bar, top bar, unit card (small, medium, battle), item card, currency chip, progress ring, progress bar, star row, element badge, timer flag, banner card, list row, slider, switch, toast, empty state, speech box, sticker, number roller.

Each part has these states: normal, pressed, disabled, loading, selected, new. Each is shown in one gallery scene inside the app. **No screen may draw its own version of a part.** A script fails the build if a screen file uses a color, size or font that is not in the token file.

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
