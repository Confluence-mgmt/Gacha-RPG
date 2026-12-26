## T-039 Three directions in the engine (D02)

**User:** Picks how the whole game looks, on his phone

**Lane:** serial

**Read:** This file is enough. The laws and the sections of the design add-on it needs are copied below. Rulings that apply:

- R8: Client logic is plain C# compiled and tested by `dotnet` too. Unity builds run in their own GitHub workflow
- R24: No third-party skill, agent plugin, prompt pack or community MCP server or bridge. Ordinary well-known libraries from the official package source, pinned, are allowed

**Borrows:** The layouts `01`, `02` and `03` in `docs/design-reference/`. One shipped screen as the quality bar, described in words (12, step 2)

**Owns:** `client/Assets/Game/StyleLab/` `client/Assets/Art/StyleLab/` `docs/style/`

**Stays out of:** `client/Assets/Game/BattleView/`, `client/Assets/Scenes/`

**Blocked by:** T-006, T-038, T-054

**Done when:**
1. Home and Battle in A Bell Foundry, B Sky Chart and C Island Festival, in Unity, with the same placeholder character, in the exact layout of 5.3 and 6.1 → `ScreenshotTests.StyleLab`
2. At least six real candidates for the heading face, shown in both screens, with licences. None of Cinzel, Inter, Roboto, Poppins → `docs/style/fonts.md`
3. Tapping works: press, release, the ring, the Play bell; a 3-second clip of each direction → `docs/style/options.md`
4. Every check of `tools/ui` passes → `scripts/check.d/63-ui.sh`
5. A fresh judge scores each with 12.1 and names no existing game → `docs/style/judge.md`
6. The person picks one, seen on his phone → `QUESTIONS.md, answered`
7. The capture writer takes the ink of the glyphs (glyph metrics of TextMeshPro, not the advance) for `lines`, and time stands still between the two pictures → `CaptureTests.LinesAreInk`

**Must-hold:** 2

**Notes:** PARKED on 2026-12-26 by ruling R58: none of the three was liked, the look comes back in T-076. PR 76 is closed without a merge, its branch stays. Look at the real screenshots first: `docs/REFERENCE_SCREENS.md` says where they are and what to see. A is the default until the person picks. Icons are our own drawings: stock icons fail 12.2, so nothing from Phosphor or another icon set. The placeholder character is called a stand-in. Pictures and clips can be shown to the person in the chat first; the pick is confirmed in the app when the first phone build exists. Lessons from the parked T-025: a light edge around figures, a quiet ground behind the fight, no burst over the boss's head.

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

#### 1. Corrections to the spec that apply here

| # | Spec section | The spec says | Correct version |
|---|---|---|---|
| C1 | 14.1 | Battle is landscape | **Battle is portrait** [GS]. The whole app is locked to portrait |
| C2 | 6.1 | Players' units on the left, enemies on the right | **Enemies on the left, the party on the right, facing left** [GS]. This is a drawing change only. `Game.Sim` keeps its coordinates and the client mirrors the view. No combat test changes |
| C3 | 14.3 | Boss bar at the top of the screen | **Boss bar sits under the field, directly above the unit cards** [GS]. Layout in section 6 |
| C5 | 3.2 | UI Toolkit for all menus, uGUI for the battle | Keep UI Toolkit for ordinary menus. Build **battle, summon reveal, results, and level-up or evolve celebrations in uGUI**. Unity's 6.3 manual recommends uGUI for in-game UI and lists animation clips and Timeline as supported there and not in UI Toolkit |
| C7 | 2, law 7 | No GS screenshots in the repo, prompts or reference images | Law 7 stands for the repo and for every image or video generator. One clarification: a design or review agent may **look at** public GS screenshots, or ones the founder supplies, to study layout and flow. Rules in section 11. The drawings in `/docs/design-reference/` are our own work, so they may be committed and shown to any tool |

#### 2. What GS does on every screen

Pictures: `01_battle_gs_and_ours.png`, `03_home_gs_and_ours.png`, `04_prepare_unit_growth.png`.

"Keep" means our version does the same job in the same place. "Beat" is where we do better.

| Screen | What GS shows [GS] | Keep | Beat |
|---|---|---|---|
| **Frame around menus** | Fixed top bar: name, rank and XP, gold, crystals, energy, a crest in the centre with five gems. Fixed bottom bar with six illustrated buttons: Home, Units, Equip, Shop, Summon, Menu | A few stable places, always visible | Smaller top bar. Show only what the current screen spends |
| **Home** | The chosen character full height behind everything. Banner carousel. Small icons for gifts, mail and items. Round buttons floating on both sides. A big round Quests button in the centre, with Arena, Exploring, Town and Join Multi around it | Character as the star. One big centre button. Co-op one tap from home | GS shows about 17 things to tap, plus the bottom bar. Ours shows 11, plus the bottom bar |
| **Missions** | Four tabs, rows with a reward picture, a progress count and a GO button that jumps to the right place | GO button. Reward picture first | Claim all. Finished rows rise to the top |
| **Units hub** | Four figures on glowing platforms with level and Luck, a large Manage Equipment button, then about eight more buttons | Figures alive and moving on the team screen | Eleven buttons become three: Team, Collection, Grow |
| **Unit list** | Five-column grid of square portraits, colored by element. Filters for rarity and element | Five columns, element color, saved filters | Search, "good with this boss" filter, compare two units |
| **Unit detail** | Parchment page, full character art, stars, race, voice button, story, a switch to view the battle figure | Switch between art and battle figure. Voice lines | Stats, kit and growth on the same page, one swipe apart |
| **Growth** | Before and after figures side by side with old and new stats. Slots for materials below | Before and after side by side | One button: "Use what I have". Missing materials link to where they drop |
| **Manage party** | Four columns, one per unit: figure, stats, three equipment slots. Auto Equip, Reset, Finish Equipping | The four columns. They match the battle layout exactly, which teaches it | Show team totals: gauge per second, break, healing |
| **World map** | A sky-high painted map with chapter emblems on it, plus and minus zoom, its own small bottom bar | The map as a place you travel | Ours is floating islands. A chapter you finish lifts its island back into the sky |
| **Quest lists** | A stack of wide banner pictures with a timer flag and NEW or COMPLETE, under tabs with counts | Timers and state on the card | Same card layout every time, so the eye can compare. Text is never part of the picture |
| **Stage detail** | Boss picture, stars, energy cost, Practice, Battle, Stage Info, and a page with resistances and boss moves | Practice mode. Boss page with resistances and moves | The three facts that matter appear on the main card: weakness, what it resists, its big attack |
| **Prepare** | Party, then equipment, then food, then Battle, over several screens | Last-second equipment changes | One screen. From stage to battle in two taps |
| **Room, host** | Party, a room note, quick tags such as Anyone Welcome and Experts Needed, Ready, sticker setup | Quick tags. Stickers | Invite friends or guild from the same screen |
| **Room chat** | Speech bubbles over the party screen, with a sticker drawer below | Stickers first, words second | Quick phrases only at launch (spec 13.1) |
| **Arena** | Weekly ranking with gold, silver and bronze plates and the player's portrait. A crossed VS screen with both names, ranks and power, then Battle Start | A real entrance before the fight | Both teams line up and strike a pose, 1.5 s, skippable |
| **Clear records** | Other players' teams and clear times for the same stage | Shows what works | "Copy this team" button |
| **Battle** | Section 6 | Section 6 | Section 6 |
| **Results** | Spinning gold Quest Clear letters over the frozen fight, then a list of chests and drops | Celebrate over the fight itself, not on a new screen | Best moment for each player, then Again |
| **Summon list** | A stack of wide banners with end dates, different art and lettering on each | End date always visible | Our odds, chance and guarantee counter on the card itself |
| **Banner page** | Banner art, dates, tickets, a paid button, single and eleven-pull buttons, an exchange counter, Details | Single and multi in fixed places | Counter is a shape that fills, readable at a glance |
| **Summon reveal** | Section 8 | Section 8 | Section 8 |
| **Town, craft, shops** | A painted town, and rooms for the blacksmith, alchemist, cook and guild, each with a large shopkeeper who talks. Shop rows: picture, name, one line, stock left, Exchange | Places feel like places. Characters run them | Buy several at once. Show how many you own |
| **Pop-ups** | Blue frame, title in a glowing pill, blue Cancel, orange Confirm | Confirm and cancel always look different and stay in the same place | Only ask when something is spent or lost |

**What makes GS feel expensive:** the character is always large, the figures move even in menus, buttons have weight, and every reward gets a moment.

**What makes GS feel old:** too many buttons with equal weight, a red mark on everything, long text inside pictures, truncated item names, and buff icons that cover the characters' faces.

#### 3. What we take from other games

One lesson from each. Nobody copies their look.

| Game | Lesson |
|---|---|
| **NIKKE**, inside screens (portrait, 4.8 on the US App Store) | Grids and panels are flat white, grey or black. Only a few pieces are richly made: one round button, one badge, the character cards. That contrast is what looks expensive |
| **NIKKE**, lobby | The character fills the phone. The main buttons are a few tilted plates in the lower third, so they feel like objects in the scene. Its many small side icons are the part to avoid |
| **NIKKE**, events | **One stage-list layout, completely different material each event:** ice bars on a beach, chainsaw blades, torn blue tape, black steel. Same structure, new feeling. We do this for every event |
| **Umamusume** (portrait) | **The tabs are places.** Players noticed that the home screens are rooms in one connected building, and moving between tabs moves you through it. A game UI designer who studied it also praises: main controls at the bottom for one hand, bottom icons set on a slight curve, painted icons instead of plain symbols, one calm base color with small bright accents on every screen, and characters who answer when tapped |
| **Epic Seven** | Skills get a short film-like cut, and the interface gets out of the way while it plays |
| **Dragon Ball Legends** (portrait) | Diagonal shapes and heavy lettering make a flat screen feel fast. Good for battle words, wrong for menus |
| **Honkai: Star Rail** | One strong type system and lots of empty space can carry a whole game |

| **Fire Emblem Heroes** (portrait) | A flat blue and gold frame with small figures walking around the home castle. Simple parts, clear identity, still recognizable after years |

**Conclusion:** GS's structure and weight, NIKKE's contrast between plain and rich, Umamusume's connected places, our own world.

#### 4. Our look

##### 4.1 Where it comes from

The story is about great bells that hold the sky in place, falling islands, and a bell-keeper's apprentice (spec 21). That is our visual identity. No reference game studied here owns it.

**Direction A, "Bell Foundry". Recommended, and the default until the founder picks.**

- **Material:** cast bronze and dark night-blue enamel, with blue-green age marks where metal would really age: edges, corners, screw heads.
- **Shape:** the bell curve and the ring. Buttons have a slightly wider base, like a bell lip. Progress is shown as rings. Dividers are thin engraved lines with maker's marks.
- **Motion:** strike, then ring. A tap lands hard, then one thin ring spreads and fades.
- **Sound:** every interface sound is struck metal, wood or rope. Small buttons ring high, large ones low.
- **Break:** when a boss Breaks, the bar cracks like a bell.

**Direction B, "Sky Chart".** Navigator's maps: fine ink lines, wind marks, stamps, pale sky colors. Light and elegant. Risk: battle may feel weak.

**Direction C, "Island Festival".** Bold printed posters, cloth flags, thick shapes, bright flat color. Fun and loud. Risk: looks casual beside dark bosses.

Ticket D02 builds Home and Battle in all three, in the engine, with the same placeholder character. The founder picks one on his phone.

##### 4.2 The rule that keeps it from looking cheap

**Rich material is allowed in only four places:** the main button of a screen, rarity frames, the bottom bar, and reward moments. Everything else is flat, quiet and precise. If everything shines, nothing does.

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

#### 6. Battle screen

Pictures: `01_battle_gs_and_ours.png` for layout, `02_battle_states.png` for the four key moments.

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

##### 6.2 The field

- Enemies left, party right, in a loose two by two group. The four depth rows of the field become a ground band about 420 px tall.
- A normal figure stands about 180 to 220 px tall on this canvas. GS figures measure about one sixth of the screen width [GS]. A giant boss fills up to half the field's width and may be cut by the edge, which makes it feel huge.
- The frames from spec 15.6 stay at 384 with a 260 px figure. That is slightly larger than needed, so they stay sharp.
- Backgrounds are quieter than characters: less contrast, softer edges, no pure white, no saturated color behind the party.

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

##### 6.6 Co-op

Picture: `05_raid_room_fight_results.png`.

Your card has a clear frame and is larger by 6%. Other players' cards show their name and whether they are ready to cast. The Arts Chain counter sits in the middle of the field's upper edge and grows with each link. Stickers pop above the sender's card for 2 seconds.

##### 11.4 Rules for any screenshot of another game

- Kept in a folder named `gs-reference` **outside the repo**, and listed in `.gitignore`.
- Opened only by design and review agents, to study layout, order, size and density.
- Never uploaded to an image or video generator, traced, cropped, color-picked, committed or shown in the store.
- **Final check:** our screen beside theirs. Same job and equal quality, clearly different look. If a GS player could mistake ours for GS, it fails.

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
