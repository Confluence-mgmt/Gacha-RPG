# Design Add-on: UI, UX, Motion and Character Quality

Version 1.1, 25 December 2026. This file **adds to** `GACHA_RPG_SPEC.md`. It does not replace it. Save it as `/docs/DESIGN_ADDON.md`, with the folder `/docs/design-reference/` beside it.

---

## 0. How to use this file

- The spec stays in force. The only places where this file wins are the eight corrections in section 1.
- Finished work stays finished. Nothing here asks for a restart. Section 14 says which phase each ticket joins.
- Every number has one of the four levels of certainty in 0.1. Read them before treating a number as fixed.
- Every UI, art or animation ticket quotes the sections it uses from this file, and is reviewed with section 12.

### 0.1 How sure we are

| Level | Meaning | What an agent does |
|---|---|---|
| **[GS]** | Seen in real screens or footage of the current game | Build it as written |
| **[GS~]** | Measured from compressed images or video. Close, not exact | Use it. Allow a few percent, or a tenth of a second |
| **[STD]** | A published standard, named beside it | Treat as a rule |
| **[OURS]** | Our own design choice or starting value | Build it, keep it in the token or config file, tune it on a real phone |

**What falls where:**

| Topic | Level |
|---|---|
| Portrait, enemies left, party right, boss strip under the field, four cards, twelve items in columns, tap, flick, drag | [GS] |
| What each GS screen contains (section 2) | [GS]. A few pictures show older versions |
| Solo clock stops during a cut-in | [GS], seen in 4 of 4 cut-ins checked |
| Cut-in length, the still beat after it, field height, figure size | [GS~] |
| Solo clock stops while an item's text is open, but not during a quick drag | [GS~], one example of each |
| Smallest text 11 points, button 44 points by default and never under 28 | [STD] Apple Human Interface Guidelines, Designing for games |
| Text contrast 4.5 to 1. No more than 3 flashes a second | [STD] WCAG |
| uGUI for in-game UI | [STD] Unity 6.3 manual |
| Colors, fonts, the bell theme, the island, home layout, summon steps | [OURS] |
| Menu speeds, hit freeze, shake, sparks | [OURS], started from general game-feel guides. **Not GS numbers** |
| Attack frame split in 9.2 | [OURS]. The method is standard animation practice. The exact frames are ours |
| Pass marks: 14 of 16, 20 of 23 | [OURS] |

**No document can promise GS quality.** These numbers give a strong start. The proof is D02, D04 and the art gate, judged on the founder's phone.

**The goal in one line:** a GS player should know how to play in ten seconds, and never mistake a screenshot of ours for GS or for a template.

---

## 1. Corrections to the spec

Do these first. C1 affects battle UI, backgrounds and camera work already in progress.

| # | Spec section | The spec says | Correct version |
|---|---|---|---|
| C1 | 14.1 | Battle is landscape | **Battle is portrait** [GS]. The whole app is locked to portrait |
| C2 | 6.1 | Players' units on the left, enemies on the right | **Enemies on the left, the party on the right, facing left** [GS]. This is a drawing change only. `Game.Sim` keeps its coordinates and the client mirrors the view. No combat test changes |
| C3 | 14.3 | Boss bar at the top of the screen | **Boss bar sits under the field, directly above the unit cards** [GS]. Layout in section 6 |
| C4 | 6.3 | Tap an equipment item to use it | Tap still works. Also **drag an item onto an ally's column to choose who gets it, and hold an item to read what it does** [GS]. In solo, the fight pauses while the text is open. A quick drag does not pause it. Co-op never pauses. The existing `targetSlot` input carries the choice |
| C5 | 3.2 | UI Toolkit for all menus, uGUI for the battle | Keep UI Toolkit for ordinary menus. Build **battle, summon reveal, results, and level-up or evolve celebrations in uGUI**. Unity's 6.3 manual recommends uGUI for in-game UI and lists animation clips and Timeline as supported there and not in UI Toolkit |
| C6 | 15.3 | No facing direction given | Battle figures are drawn **facing left**. Light comes from above and slightly in front, so a mirrored figure still looks right |
| C7 | 2, law 7 | No GS screenshots in the repo, prompts or reference images | Law 7 stands for the repo and for every image or video generator. One clarification: a design or review agent may **look at** public GS screenshots, or ones the founder supplies, to study layout and flow. Rules in section 11. The drawings in `/docs/design-reference/` are our own work, so they may be committed and shown to any tool |
| C8 | 4.2, 15.3, 15.5 | Start from Agent Sprite Forge. Try `effekseer-vfx-skill`. Community Unity bridges as a fallback | **No third-party skills, agent plugins or community MCP servers. Founder decision.** We write our own. Section 13 has the replacement for each |

**C1 done when:** the Battle scene opens in portrait on a small phone, a tall phone and a tablet; nothing sits under the notch or home bar; every existing combat test passes unchanged.

---

## 2. What GS does on every screen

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

---

## 3. What we take from other games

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

---

## 4. Our look

### 4.1 Where it comes from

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

### 4.2 The rule that keeps it from looking cheap

**Rich material is allowed in only four places:** the main button of a screen, rarity frames, the bottom bar, and reward moments. Everything else is flat, quiet and precise. If everything shines, nothing does.

### 4.3 Starting values for direction A [OURS]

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

### 4.4 Parts to build once

Main button, second button, danger button, icon button, tab, panel, pop-up, bottom bar, top bar, unit card (small, medium, battle), item card, currency chip, progress ring, progress bar, star row, element badge, timer flag, banner card, list row, slider, switch, toast, empty state, speech box, sticker, number roller.

Each part has these states: normal, pressed, disabled, loading, selected, new. Each is shown in one gallery scene inside the app. **No screen may draw its own version of a part.** A script fails the build if a screen file uses a color, size or font that is not in the token file.

---

## 5. Rules for every menu screen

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

### 5.1 The menus are one island

Picture: `09_island_tabs_and_events.png`.

The five main tabs are places on the apprentice's island, joined left to right: **Guild hall, Forge (Equip), Bell tower (Home), Barracks (Units), Summoning cliff.** Changing tab slides the view along the island in 300 ms with near and far layers moving at different speeds. The time of day follows the player's clock. Each place has one person who works there.

Cost control: one wide painting cut into five views with 3 depth layers. Screens deeper than the first level use a plain blurred still of that place, so lists stay easy to read.

### 5.2 Events are a new skin on the same bones

An event changes four things only: background, stage-bar material, one accent color, and the music. Layout, buttons and text sizes never change. One event skin is one art ticket, no code.

### 5.3 Home layout, on a 1080 x 2340 canvas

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

---

## 6. Battle screen

Pictures: `01_battle_gs_and_ours.png` for layout, `02_battle_states.png` for the four key moments.

### 6.1 Layout, on a 1080 x 2340 canvas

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

### 6.2 The field

- Enemies left, party right, in a loose two by two group. The four depth rows of the field become a ground band about 420 px tall.
- A normal figure stands about 180 to 220 px tall on this canvas. GS figures measure about one sixth of the screen width [GS]. A giant boss fills up to half the field's width and may be cut by the edge, which makes it feel huge.
- The frames from spec 15.6 stay at 384 with a 260 px figure. That is slightly larger than needed, so they stay sharp.
- Backgrounds are quieter than characters: less contrast, softer edges, no pure white, no saturated color behind the party.

### 6.3 Unit card

- The face is always visible. **Status icons go in one row of at most 5 below the face,** with "+3" if there are more. Hold the card to read them all.
- Gauge: three bell rings fill one after another for 100, 200 and 300.
- Skill ready: the card's lower edge lights. Arts ready: the whole card lifts 8 px and one ring pulses each second. True and Super Arts add a second and third ring and their own word.
- Low health: the frame cracks and the card edge turns to Alarm. Not only a color change.
- Dead: the card drops, turns grey and shows the revive time.

### 6.4 Equipment button

Picture on the left, cooldown fills from the bottom, small target sign in the corner. Names appear on hold, because twelve names at this size cannot be read. While dragging, valid columns light up and the rest dim, as GS does [GS].

### 6.5 Numbers and words

- Normal hits small and quick. Critical larger with a jagged edge. Weak and Resisted carry their own sign. Healing rises, damage falls.
- Hits on the same target within 0.3 s join into one growing total. **At most 8 numbers on screen.** GS lets them pile up until none can be read, and we do not.
- Total damage of an Arts appears once at the end, big.

### 6.6 Co-op

Picture: `05_raid_room_fight_results.png`.

Your card has a clear frame and is larger by 6%. Other players' cards show their name and whether they are ready to cast. The Arts Chain counter sits in the middle of the field's upper edge and grows with each link. Stickers pop above the sender's card for 2 seconds.

---

## 7. Motion and impact

Everything here is drawing only. It never pauses or changes `Game.Sim`.

### 7.1 Menus [OURS]

| Event | Time | How |
|---|---|---|
| Touch answers | Within 80 ms | Shrinks to 96%, darkens |
| Release | 120 ms | Returns with a small overshoot. One ring spreads |
| Screen opens | 250 ms | Parts arrive in reading order, 30 ms apart. Fast start, soft end |
| Screen closes | 160 ms | Faster than it opened |
| Pop-up | 200 ms | Drops in from 96% size |
| Number rolls up | 400 to 900 ms | Ticks speed up, last digit lands with a tone |
| Reward arrives | 600 ms | Flies in a curve to its counter, which bumps |

The player can always act before an animation ends. Nothing simply fades in when it could arrive from somewhere.

### 7.2 Hits [OURS]

| Hit | Freeze of attacker and target | Shake | Flash | Extra |
|---|---|---|---|---|
| Basic | 40 ms | None | 60 ms | 6 to 10 sparks |
| Skill | 80 ms | Small, 150 ms | 60 ms | 15 to 20 sparks, light push on the target |
| Critical | 100 ms | Medium, 200 ms | 80 ms | Camera moves in 3% |
| Arts final hit | 150 ms | Strong, 280 ms | 100 ms | Background dims for 300 ms, floor light |
| Break | 200 ms | Strong, 300 ms | 120 ms | Bar shatters, sound drops out for 120 ms, then a deep bell |
| Last enemy falls | Slow motion 600 ms | Medium | White edge | Music cuts to the victory sound |

These are starting values, not GS measurements. In the GS footage checked, the battle clock kept running through normal hits, so GS does not stop the whole fight when a hit lands. Fighting games freeze for longer, about 9, 11 and 13 frames at 60 a second (150 to 220 ms), because only one hit lands at a time. We hit far more often, so ours are shorter. Tune them in D04 on a phone.

They replace the "2 to 5 frames" range in spec 15.5. In co-op, only the figures involved freeze, never the screen. Sound pitch varies by 8% so repeated hits do not sound like a machine.

### 7.3 Arts cut-in

Picture: `07_cutin_timing.png`.

**What GS does [GS~],** from four solo cut-ins read in steps of 0.1 to 0.15 s:

- Speed lines flash across the field for 0.1 to 0.2 s.
- The art fills the field. The move's name arrives huge and shrinks into a dark band in about 0.3 s.
- The whole cut-in lasts 1.0 to 1.4 s. The battle clock is stopped. The controls stay visible.
- A still beat of 0.2 to 0.6 s follows with the clock still stopped. Then the damage lands.
- When another cut-in is waiting, the first one is cut to about half a second. Players never wait in a line.

**What we build.** The spec's lengths of 0.8, 1.2 and 2.0 s stay. They sit around the GS range.

1. **Strike, 80 ms.** Field dims, one bell note.
2. **Entry, 160 ms.** Speed lines, then the art slams in from the party's side in three layers moving at different speeds. The name lands large and settles in 0.3 s.
3. **Hold.** Slow push in. Hair, cloth and light keep moving.
4. **Exit, 120 ms.** The art tears toward the enemy and the attack starts from that same direction.
5. **Still beat** of 0.2, 0.3 or 0.4 s, then the hit.
6. **If another cut-in is waiting,** stop at 0.45 s and start the next.

After the tenth time a player sees the same cut-in, it plays at half length unless they turn that off.

---

## 8. Summon reveal

Picture: `06_summon_storyboard.png`.

GS shows a dark sky stage with a round stone pedestal, a beam of light, the small battle figure, a power-up flash, then a diagonal cut that opens to the full art. Results then appear as crystals in a row that turn into portraits [GS].

**Ours is different on purpose: you ring the bell.**

| Step | Length | What happens |
|---|---|---|
| 1 Pull | Player's own speed | The player drags a rope down. The bell above swings. This is the player's act, not a button press followed by a film |
| 2 Strike | 0.4 s | Impact, silence, then the note |
| 3 Rings | 1.2 s | Rings of light spread over the clouds. **Three rings for 3★, four for 4★, five for 5★. An Ascended result makes the sky crack open.** Color and count always tell the truth |
| 4 Arrival | 1.0 s | The battle figure lands from the sky on an island and does its victory pose |
| 5 Art | 1.5 s | Full art, name drawn in, one voice line. New units only. Known units go straight to the next |
| 6 Ten-pull | 0.35 s each | Commons land as a quick run of notes that make a melody. A 5★ stops the run and gets its own strike |
| 7 Summary | Until tapped | All ten, new ones marked, guarantee counter filling, "Again" away from the thumb |

Skip is always visible. Skipping still stops for a new 5★ or Ascended. After a win the first button is **Meet them**, which opens the unit in a short practice fight.

---

## 9. Characters that do not look generated

This adds to spec 15. All its steps and checks remain.

### 9.1 Design

- **Outline test.** All 23 units as black shapes in one row at 120 px. A person who has seen each once must name at least 20. Any two that get confused are redesigned.
- **One big idea each,** taken from the unit's fighting idea, not from decoration. u01 grows stronger while the boss is Broken, so her weapon shows it. u03 spends health, so the costume shows it.
- **Quiet and busy areas.** About 70% of the figure is calm shapes, 30% carries detail. Detail sits at the face, the weapon and one more place. Even detail everywhere is the clearest sign of generated art.
- **Everything connects.** Straps go somewhere. Belts hold something. Armor could be taken off. Hands really hold the weapon.
- **Asymmetry with a reason.**
- **A range of people.** Across the roster: at least 5 body shapes, 4 age groups, 6 face types. If two heads could be swapped, one changes.
- **One light, one line.** Same light direction, line weight and number of shades as the master.
- **Words that produce sameness.** Do not use "epic", "highly detailed", "masterpiece", "trending" or artists' names in prompts. Describe shape, material, use and personality.

### 9.2 Motion: the most important fix

Picture: `08_attack_timing.png`.

Video models make movement that is smooth and even. That floaty look is what gives it away. Great game animation is **uneven**: slow wind-up, almost no frames for the strike, then a held pose. Step 7 of spec 15.3 must retime every clip like this:

| Action, at 24 fps | Wind-up | Held | Smear | Hit | Held | Recover |
|---|---|---|---|---|---|---|
| basic, 12 frames | 1 to 3 | | 4 | **5** | 6 to 7 | 8 to 12 |
| skill, 20 frames | 1 to 6 | 7 | 8 | **9** | 10 to 12 | 13 to 20 |
| arts, 30 frames | 1 to 9 | 10 to 12 | 13 | **14** | 15 to 19 | 20 to 30 |

- The wind-up leans **away** from the enemy.
- The smear frame is drawn on purpose: a stretched weapon arc in the unit's color. It may look strange when paused.
- The held hit pose must read as a statue. If it does not look good as a still, the action fails.
- Hair, cloth and tails arrive 2 to 3 frames after the body.
- Idle has a personality. Two units may not share an idle.
- Heavy units use fewer, longer poses. Light units use more, shorter ones.

### 9.3 Checks added to spec 15.4

1. Held pose judged as a still.
2. Clip watched at quarter speed: no melting, no changing costume parts, no sliding feet.
3. Clip watched in the real battle with three others on a phone: found within one second.
4. Hands, weapon and eyes checked on every frame, by looking and not by sampling.
5. Beside the master figure: a person cannot tell which was made first.

---

## 10. Words

- No generic fantasy. "Embark on an epic journey" fails review.
- Interface text is short and plain: "Not enough gold. Farm some?" with a button.
- Each unit has a voice sheet: how they talk, a habit, a word they overuse, something they never say. Cover the names, read ten lines, and the speaker should be clear.
- Item text says what it does first, then at most one line of flavor.
- One person in the world runs each shop and each has an opinion about the player.

---

## 11. References

### 11.1 Our own drawings, in `/docs/design-reference/`

| File | Use it for |
|---|---|
| `01_battle_gs_and_ours.png` | D01, D04. Battle layout, GS beside ours |
| `02_battle_states.png` | D04. Arts ready, dragging, holding, cut-in |
| `03_home_gs_and_ours.png` | D02, D10 |
| `04_prepare_unit_growth.png` | D08. Stage and team, unit page, growth |
| `05_raid_room_fight_results.png` | D07 |
| `06_summon_storyboard.png` | D09 |
| `07_cutin_timing.png` | D04. Measured GS timing beside ours |
| `08_attack_timing.png` | D05 |
| `09_island_tabs_and_events.png` | D10 |

These show **position, size, order and time only**. The grey shapes are stand-ins. Never copy their look into the game. Where a drawing and the text disagree, the text wins.

### 11.2 Real screens on the web

**Look, describe in words, close, then design.**

| What | Where |
|---|---|
| GS early UI, screen by screen: home, party, unit, town, alchemist, cook, blacksmith, guild, shop | kongbakpao.com/grand-summoners-basic-ui-guide |
| GS battle controls | grandsummoners.com/battle/index.html |
| GS world map | reddit.com/r/grandsummoners/comments/1lu6t6o |
| GS stage detail | reddit.com/r/grandsummoners/comments/1g5jfs9 |
| GS quest list | reddit.com/r/grandsummoners/comments/1kn2w63 |
| GS Arena ranking | reddit.com/r/grandsummoners/comments/1yps1hc |
| GS room chat and stickers | reddit.com/r/grandsummoners/comments/1nfwh18 and 1gz3cww |
| GS equipment and party | reddit.com/r/grandsummoners/comments/8xelwl and 1fwskel |
| GS home with character art | reddit.com/r/grandsummoners/comments/1tg9s6e and 1hx1c82 |
| GS summon results | reddit.com/r/grandsummoners/comments/1xoz9kn |
| NIKKE UI by one of its designers: unit page, level sync, raid, parts | behance.net/gallery/214653473 |
| NIKKE event screens, one layout in many skins | behance.net/gallery/214660567 |
| Umamusume UI, studied by a game UI designer | note.com/togetogedesign/n/na140dde5b70a |

If a page refuses automated visits, do not work around it. Use the drawings and sections 2, 3 and 6.

### 11.3 The founder's own screenshots

The best reference of all is the founder's game. When he drops pictures into `gs-reference`, use them in place of 11.2. These twelve help most: home, unit list, unit page, party with equipment, stage detail, boss info, battle at rest, battle with Arts ready, a cut-in, results, co-op room, banner page.

### 11.4 Rules for any screenshot of another game

- Kept in a folder named `gs-reference` **outside the repo**, and listed in `.gitignore`.
- Opened only by design and review agents, to study layout, order, size and density.
- Never uploaded to an image or video generator, traced, cropped, color-picked, committed or shown in the store.
- **Final check:** our screen beside theirs. Same job and equal quality, clearly different look. If a GS player could mistake ours for GS, it fails.

---

## 12. How agents build a screen

**The maker is never the judge.** This section is our own workflow. Save it as a skill or rule file inside our own repo if that helps the loop. Nothing here needs a download.

1. **Brief.** One page: what the player wants here, the one main action, the two facts needed first, the five states from spec 14.2.
2. **Anchor.** Pick one shipped screen as the quality bar. Write its anatomy in words. Up to two more games may lend one named idea each.
3. **Grey version.** Layout only, no color, on the real phone size. Fix order and size now.
4. **Build** from the parts in 4.4, with real data, including the longest names.
5. **Capture** from the running game: small, tall and tablet, five states, and a 3-second clip of opening and pressing.
6. **Check by script:** text size, contrast of at least 4.5 to 1 for text, tap size, safe areas, tokens only, no overlaps.
7. **Judge.** A fresh agent sees only the brief, the captures and the table below. It did not see the build.
8. **Fix the top three problems.** Go back to step 5. At most three rounds. Then the founder sees it with the judge's notes.

### 12.1 Score, 0 to 2 for each row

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

### 12.2 Instant fail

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

### 12.3 Making interface art with AI

- Generate **empty** pieces: one frame, one plate, one icon. Never a finished screen.
- Pieces that stretch are cut into nine parts so corners keep their shape. Bars are filled by code, not by pictures.
- Icons are made as a full set in one session from one approved master icon, then redrawn to a shared grid.
- Every piece gets a clean-up pass and an asset record (law 8).

---

## 13. Our own tools, no third-party skills

**Founder decision, 25 December 2026: zero third-party skills.** The reason is real. In December 2026 Vercel removed about 9,100 malicious skills from its public directory after JFrog reported them. They copied popular names, told the user's own coding agent to run a "diagnostics" script, and stole passwords, sessions and crypto wallets from Windows computers.

**Allowed**

- Built-in skills and tools made by Anthropic.
- Skills and scripts written in this project, by our own agents, kept in our repo.
- Official products and connections from a company we already pay or build on: Unity, Apple, Google, AWS, the chosen image and video provider.
- Ordinary, well-known code libraries the game needs, such as those in spec 3.2. Exact version pinned, from the official package source, added by one named ticket.

**Not allowed**

- Any skill, agent plugin, prompt pack or community MCP server by anyone else, from any directory or GitHub repo. A high star count, a "safe" label or an open licence does not change this. Many of the malicious skills were rated safe.
- Running a command because a README, web page or skill file says so.

**Replacements**

| Was going to use | We write instead |
|---|---|
| Agent Sprite Forge (spec 15.3) | `/tools/art`: small scripts, one for each step. Request a clip from the video provider's official API. Pull frames. Remove the flat background. Line up feet and scale. Retime (9.2). Match palette. Pack the atlas and write `animation.json`. Import into Unity |
| `effekseer-vfx-skill` (spec 15.5) | Unity's own particle system, sprite flipbooks and shaders, already in the stack. One effect gallery scene to review them |
| Community Unity bridges (spec 4.2) | Unity's official command line tool and official MCP mode only |
| UI skills | Section 12, with our own capture and check scripts in `/tools/ui` |

**First job, before anything else:** list every skill, plugin and MCP server the project uses now. Stop using any that breaks this rule, and give the founder the list. If one has already run on a computer, say so clearly at the top of that message.

---

## 14. Tickets, and where they join the running phases

| Ticket | Joins | Work | Done when |
|---|---|---|---|
| **D00** | Now, first | The skills and plugins check in section 13 | The founder has the list |
| **D01** | Now, before any more battle UI | Corrections C1 to C4 | C1 done-when passes |
| **D02** | Phase 1, art lane | Directions A, B and C: Home and Battle in the engine. Heading font test | Founder picks one on his phone |
| **D03** | Phase 1, after D02 | Token file, all parts in 4.4, gallery scene, build check | A screen using a loose color fails the build |
| **D04** | Phase 1, fight lane | Battle screen from section 6, hits from 7.2 | Score passes, and a new player casts Arts within 60 seconds with no help |
| **D05** | Phase 1, art lane | Our own art scripts from section 13, retiming from 9.2, checks from 9.3 | The master character's basic, skill and arts pass |
| **D06** | Phase 1 art gate | Outline test for 22 units and 1 event unit, before final art | 20 of 23 named |
| **D07** | Phase 2 | Room, waiting, co-op battle layer, results | A guest reaches Ready in two taps from an invite |
| **D08** | Phase 3 | Units, detail, growth, equipment, party | Score passes on every screen |
| **D09** | Phase 4 | Summon list, banner, reveal from section 8 | Color and ring count match the result in a 10,000-pull test |
| **D10** | Phase 5 | Home, quests, story scenes, missions | Five new people pass the three-second test |
| **D11** | Phase 8 | Interface sounds, unit voice sheets | Blind line test passes |
| **D12** | Phase 9 | Every screen judged again by a fresh agent, side by side, plus a 30-minute play by someone new | Nothing under 14 |

**Rule for the loop:** a UI, art or animation ticket cannot close on tests alone. It needs its captures, its score and the judge's notes attached. The founder approves D02, the master character, Home, Battle, Summon and Results himself.

---

## 15. Evidence

Seen directly in December 2026:

- Grand Summoners official battle page, showing portrait battle, tap, flick, and drag and drop: grandsummoners.com/battle/index.html
- Player footage of the current game, for the cut-in timing in 7.3 and for home, missions, units, equipment, party, summons, quests, battle and results: youtube.com/watch?v=vy4QYiVnDLM, k6d_T394enw, 1DZw9Dld1W0, gBwY0thxVlc, xampE7wKjRk
- Google Images results for GS, NIKKE, Umamusume and Fire Emblem Heroes screens, and the NIKKE designer's Behance page. Source pages are listed in section 11
- NIKKE's US App Store page. Umamusume launch footage: youtube.com/watch?v=3vxXeywcy40

Read:

- Unity 6.3 manual, comparison of UI systems: docs.unity.com/en-us/engine/6000.3/manual/uitoolkits/ui-system-compare
- "Choreographed Emotion", six steps of a card reveal: medium.com/n3twork/choreographed-emotion-6-steps-to-a-great-card-reveal-ux-a6e6bb8487dd
- The Umamusume UI study in section 11
- Apple Human Interface Guidelines, Designing for games: developer.apple.com/design/human-interface-guidelines/designing-for-games
- Impact freeze lengths in fighting games: sonichurricane.com/?p=1043
- The malicious skills case: bleepingcomputer.com/news/security/vercel-removes-9-100-malicious-ai-skills-stealing-windows-credentials
- Two public UI skills were read for ideas only. Nothing from them was installed or copied. The first five rows of 12.1 follow the idea of one of them, in our own words

**Limits of this evidence.** GS sizes were measured from compressed images and are close, not exact. Some GS pictures show older versions, so small details may have changed. The GS settings screen was not seen. The Epic Seven, Dragon Ball Legends and Honkai: Star Rail notes come from store pages only. Cut-in timing comes from one player's video of solo play, and co-op was not measured. Menu and hit times are our own starting points. See 0.1. If the founder corrects a detail from the live game, he is right.
