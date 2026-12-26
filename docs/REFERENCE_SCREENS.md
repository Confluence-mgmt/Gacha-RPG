# The real screenshots, and what to look at

For everyone who designs, builds or judges a screen, a character or an animation (rulings R28 and R30). The person sent these on 2026-12-25 as the source of truth for UX, UI, look and feel. The drawings in `docs/design-reference/` come second: layout and order.

**Where:** `/home/user/gs-reference/`, outside the repo. Empty after a restart? The orchestrator puts them back from the person's message. Not there: say so in your report, never claim a comparison.

**Rules:** look, never copy. Match polish, depth, detail and density with our own art. Never into the repo, a prompt, a generator or the store. Never trace, crop or pick colors. They show other players' names: never write one down.

**Where everything stands and how one screen leads to the next:** `docs/REFERENCE_TOUR.md`, from the full recording `30_full_tour.mp4` (R59). Where this file says "what ours does better" and that would move or remove something, the tour wins.

## Every screen has these in common

- Nothing is flat. Panels have a bevel, a metal edge, a painted texture and a light from above. Every button looks like a thing you can press.
- Depth in three layers: a painted dark background, lit panels, then small bright signs that stick out over the edge of their panel.
- Bold letters with a dark outline and a shadow, readable on any picture.
- Strong color has a job: element, item kind, rarity, "press here". Around it all is dark and calm.
- Pictures before words. Every tab, item and chapter has its own painted picture, not a line icon.
- Dense, but in order: a fixed top bar, a title plate cut at an angle, content, back bottom left, tabs.

## Screen by screen

| File | Look at | What ours does better |
|---|---|---|
| `01_home_with_character` | One figure fills more than a third of the height, its effect goes round it, two more stand half dark behind it. One big round main button in the middle, four wide ones around it, six painted tabs | One main action, fewer signs at once (add-on 5) |
| `01_home_no_character` | How dead the same screen is with no figure, and how many signs fight for the eye | Never show this state: a still picture until the figure is loaded |
| `02_battle_arts_ready` | Half field, half controls. The four cards glow and the word for the Arts level breaks out of the frame. Ready items are bright and colored, waiting ones nearly black with a colored bar. Target sign in the corner of each item. Marks on the boss bar where it changes. Two short lines name the boss's rules. A small name and bar above each enemy | Numbers stay readable, at most 8 |
| `02_battle_status_icons_and_damage_panel` | A long fight: status signs bury the faces, a panel covers the field. The four values: damage, damage taken, healing, Break | At most 5 signs under the face. The four values stand in Pause and Results, not over the fight |
| `03_edit_team` | Four columns, small fighters on lit platforms, bonus in a second color, item cards colored by kind with a star count | |
| `04_unit_list` | Five portraits in a row, faces close up, colored edge by element, tags for party and new | |
| `05_character_page` | The art fills the page behind the numbers, its effect sweeps past the frame. Skill text in plain short lines with exact numbers, Break and cooldown on the right | Numbers never over the face |
| `06_equipment_item` | One item, large and lit, in a place that fits it (a smithy) | |
| `07_summon_banner` | Many large figures, a title as a drawn sign, prices on the buttons, paid and free crystals apart, exchange counter | Less small print; the chances one tap away |
| `09_world_map` | A painted world with height, clouds over it, an emblem of its own for each chapter | |
| `10_quest_list` | Title, difficulty, three goals, battles and energy in each row. Done and new are seen at once | |
| `12_arena_ranking` | Gold, silver and bronze are real objects, the rest is quieter. Buttons for you and friends | |
| `13_coop_room_chat` | A color and number per player, used everywhere. Bubbles from a face, stickers in a drawer | The bubbles do not cover the team |
| `14_raid_lobby` | Two big ways in, side by side: start one, join one, each with one line of help. Your own row stays visible under the ranking | |

## The recording: `20_fight_recording.mp4`

59 seconds, 464 x 812, 30 pictures a second, with sound. A large raid: a 30-minute clock, points, several players' names in a list at the top. It loops: the start of the fight comes again near the end. Take pictures out of it with `ffmpeg` into a temp folder outside the repo. Seen in steps of one second, and two pieces in steps of 0.1 second:

- **Life on the cards.** Each press answers at once with a ring of light on the exact button. Using an item lights its whole column. Healing or a buff on everyone lights all four cards together.
- **An Arts takes the whole field.** Large art, colored light, the name in a dark band across the lower part of the field. Cards, items and boss strip stay visible all the time.
- **The place goes dark behind strong moves** and turns bright again when they end. That contrast carries more than the size of the effects.
- **The win.** The last boss bar is empty, the party gathers in a row, then W and N drop in, then the I lands between them as a blade with a white flash. From the first letter to the flash takes about half a second.
- **Swapping units.** Waiting units stand in a list on the right edge. A portrait is dragged onto a column, all four columns light up, and the new unit brings its own three items. This belongs to large raids with two teams, which the spec puts after launch (update 9). Not in the first version.
- **What to do better.** At the peak about twenty numbers lie on top of each other, white light hides the figures for seconds, up to five lines of rules cover the feet, and the damage panel covers the boss. Ours: at most 8 numbers, two full-screen layers, two lines of rules, nothing over the middle.

Not measured yet: the length of the cut-ins and of each hit. T-023 does that from this file, picture by picture, and compares it with add-on 7.3. No Break can be told for sure from the steps looked at so far.

## Not there yet

Summon results, a stage page, battle results and boss info.
