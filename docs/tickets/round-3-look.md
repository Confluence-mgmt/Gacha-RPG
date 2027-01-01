# Round 3, look: why the pages do not look finished yet

Diagnosis only, 1 January 2027, on build a5891a12 (the build handed to the person). Nothing in the repo was changed, bought or generated.
Paths: `S/` = the pictures of that build, small glass (`small-normal/picture.png`, 1080 x 1920) unless said. `A/` = `client/Assets/Art/`.
"Reference" = the person's recording (time in seconds) and screenshots.

## The answer in short

The direction is fine. The finish is not, and it is mostly **not** the heroes. Four things do most of the damage:

1. **Unfinished stand-ins are in the played build:** cardboard dogs as enemies, a grey puppet with a lamp as "Super Arts".
2. **Every box wears the same jeweled gold frame**, so nothing is important and everything looks like a generated "fantasy UI".
3. **One violet, one white, one weight.** No grey to rest on, no second level of text.
4. **Pictures are glued together and not cleaned:** holes in Kaeda's hair, halos with a hard edge, heroes pasted onto houses, one chest for six different things.

Points 1, 3, 4 and half of 2 can be repaired by code and pictures we own. A human is needed for the last hand on the menu skin and the paintings.

**Cause in our own workflow.** R58 says no judge's score for beauty may stop a merge, and R112 says no more rounds on making stand-ins pretty. Both were sensible then. Together they mean that nothing we have stops a rough page. The person's new words need a new ruling. Also, our recipe for paintings (`art-src/style.md`, "Light") orders "a bright rim light in the color of the element, a few sparks" for **every** hero, and `A/Heroes/Paint~/frame.py` then adds the same two glows to nine of ten by code. We ordered the sameness.

## Method

- 33 of our pages looked at: 15 beside a matching moment of the reference (home, units, unit, unit-break, equip-item, battle-fight, stages, raid, alone-or-together, exploring, prepare, result, map, impact-arts, impact-super-arts), 7 beside a frame that caught a loading or empty page or a near relative (town, summon, shop, missions, items, impact-arts-hit, arena), 11 alone. Montages were shown at reduced size, suspicious places enlarged.
- 233 art files read out of LFS into the scratchpad, the checkout stays as it was.
- Measured: share of colors, text styles and colors (73 pages with a layout file), framed parts.
- The recording is only 508 x 880. Fine texture was judged on the larger still screenshots.

## Causes, heaviest first

### 1. Stand-ins that a player sees as the real thing. Confidence: very high
- `S/battle-fight`, x 90-470, y 560-800, and `S/battle-opening`: three flat brown dogs with stick legs and a dot for an eye. They also carry the names "Burned Mage" and "Siege Shield".
- `S/impact-super-arts` (same kind in `impact-true-arts`): flat grey puppet with a lampshade for a hammer on plain green. This is the largest picture of the whole fight.
- `S/impact-arts-hit`: flat star and a grey veil over everything. Reference 205 and 216: a full painting, torn streaks of color, white core.
- **Repair:** T-241 (enemies) and T-217 (cut-ins from our ten paintings) go into main first. Until an enemy is drawn, show the giant or a drawn enemy, never a shape. Nobody gets a test build with a stand-in on screen.
- **Cost:** both tickets are running. T-241 is capped at 4 dollars, T-217 is free. **Tickets: T-241, T-217. For the flat star and the grey veil I found none.**

### 2. The frame: the same jewel on everything. Confidence: high
- One corner was cut from one generated picture (`frame_a_heavy`, in `A/UiKit/Paint~/look.py`) and stamped on all four corners of normal buttons, main button, panel and pop-up.
- `S/raid`: panel, three tabs inside it, four buttons and the bar all wear it. `S/unit-break`: five empty "Select" cells are framed like treasure. By part count about 50 to 90 corners stand on a page (upper limit: some variants have none).
- Three or four lines run round each box (gold, black, gold, black). At phone size this becomes noise; that is the "blocky and rough".
- The fill is matte with a soft glow from below. Reference buttons (315): one thin silver edge, one **hard** light band across the upper half, darker foot. That reads as glass. Ours reads as cloth.
- In the reference the ornament has a job: wings only on the big call ("Battle", 148), the crest at the top. Lists and cells are plain.
- **Repair:** three tiers, no more. (a) Cells, rows, tabs: one edge of 2-3 px, no gem. (b) Buttons: thin edge, hard light band, no gem. (c) One main call per page: wings or gem. The generator already has the switch (`gem=0`); add the light band and a pressed state.
- **Cost:** medium, code only. Final skin: a person. **Ticket: T-250 covers colors only. It needs this point added, and it should not be the last ticket.**

### 3. One violet, no grey. Confidence: high (measured)

| Share of the page | Ours | Reference |
|---|---|---|
| Strongest color family (60 degrees wide) | 38 to 73 %, always the same blue-violet | 25 to 56 %, changes with the page |
| Grey or near black | 5 to 27 % | 12 to 41 %, mostly 24 to 30 |

- `S/stages` 73 %, `S/friends` 72 %, `S/items` 70 %. Row, panel, plate, ground and bar are neighbours in color **and** brightness.
- Reference quest list: red row = hard, blue = normal. Ranking 92: teal rows, yellow for "you".
- **Repair:** round-2-look find 14 as written, plus a step of brightness: ground L 8-12, row L 20-25, button L 35-45 [our guess, tune by eye]. Each kind of page gets one color of its own.
- **Cost:** small, mostly values in one file. **Ticket: T-250 (find 14), T-246 (rows).**

### 4. Letters: everything shouts. Confidence: high (measured)
- 2,279 of 2,533 texts are pure white (90 %). Weights are only 600, 700 and 800, nearly all with a dark outline and a shadow.
- Sizes lie too close: 40, 42 and 44 stand side by side; median 6 styles on a page. A label and its value look alike (`S/unit`: HP, ATK, DEF, all white, same size).
- Reference (character page): HP green, Atk red, Def blue, bonus yellow, kinds on colored plates, text in a thin face without outline inside boxes.
- The heading face (Grenze) is a mix of roman and blackletter, used for everything from "Back" to damage numbers. Damage in `S/battle-fight` looks like a menu label.
- **Repair:** four roles: title 64, button 44, text 36-40 at normal weight, small 30-34. Outline only on text that lies on a picture. Inside a box none. Labels in a quiet tint, values white, HP/ATK/DEF each a color, gains green or yellow. Damage gets letters of its own.
- **Cost:** medium, code; weight 500 of our free font is still to be fetched. **Ticket: none, add to T-250 or a new one. T-250 point 4 (11 points at least) stays.**

### 5. Cut-outs and lights with visible mistakes. Confidence: very high (enlarged)
- **White holes in Kaeda's hair.** The old pale background still stands between her locks: top left and both sides of the head. In `A/Heroes/.../figure_u01.png` (about x 420-700, y 215-470), `head_u01.png`, so on Home, in the fight cards and her page. She is the face of the game. I saw it on none of the eight others I enlarged (u14 not enlarged).
- **The light behind her is cut straight at the top and shows rings.** `S/unit`, y about 272, x 590-940: a flat edge and more than ten visible steps.
- **Town is a collage.** `S/town`: forge, alchemist and guild house are the same house; the hero and the sign of the tab bar are pasted in front, without a shadow, sharper and in another light than the house. The orange glow behind it has an outline of its own.
- **Repair:** key again between the locks (flood from every closed pale area, check by eye), fade the light to zero inside its frame, add fine noise against the rings. Town: take hero and sign off, one soft contact shadow, one light direction.
- **Cost:** small, no purchase. **Ticket: T-245 point 3 covers the edge. The holes, the rings and the collage have no ticket.**

### 6. Four ways of drawing on one page. Confidence: high
- `A/UiKit/.../icon_*`: (a) painted gold things (chest, sword, helmet), (b) flat white signs with a thick dark line, (c) white signs on gradient plates. `S/equip-list` and `S/raid` show two or three together.
- `S/battle-fight`: fight items are (d) simple cartoons with fat outlines (Storm Glass, Cracked Mirror, Warding Seal) beside the painted bottle (Mending Vial).
- Pixel figures on a smooth ground are **not** the fault: the reference does the same (R67). But there the field is quiet. Our field has glowing gold seams between all stones and a bright sky.
- **Repair:** painted = things you own; flat white = commands. Never both for one job. Redraw the 7 fight items in the painted style. Field: seams to a third, 15-20 % less contrast behind the figures, a clear dark contact shadow under each figure (ours is hard to see; the reference has one).
- **Cost:** small to medium; items are seven small purchases (cents each) or a person. **Ticket: T-244 uses these item pictures everywhere, so it will spread style (d). Decide the style first.**

### 7. Same picture for different things, and empty pages. Confidence: high
- One chest stands for Bond Stone, a shop offer, its price, the shop and the raid rewards (`S/items`, `S/shop`, `S/raid`). One sword is every weapon; "Storm Glass" is a sword in `S/forge`, "Breach Spear" a red sword in `S/equip-item`.
- Two portals of three banners in `S/summon` are the same picture. Banner names are plain text in a corner; the reference paints the title of each offer into its banner (444).
- Half of `S/equip-item`, `S/forge`, `S/exploring`, `S/alone-or-together`, `S/friends` is empty.
- In the reference's empty or short pages there is still a relief in the ground (386) or a room (smithy). Ours is a blurred dark with one thin circle.
- **Repair and tickets:** as in round-2-look: T-244, T-246, T-248, T-249, T-250 (find 8). Repeated banner pictures: T-220 (point 2). Painted banner titles: none.

### 8. Things lie on each other in the fight. Confidence: high
- `S/battle-fight`: name plate "Breach Spear" on Kaeda's brow, "Polished Storm Glass" on Maren's lamp, Rusk inside the dogs, a star on a dog. `S/battle-opening`: stage title across Rusk. `S/overlay-ready`: giant, Rusk, Kaeda and Maren in one heap.
- This fits the person's "overlapping themselves on each other's abilities".
- **Repair:** plates above the head, never on a face; fixed places for the four heroes with a free lane before the enemy; draw order by the feet; whoever is not acting goes a step darker during an Arts.
- **Cost:** medium, code. **Ticket: title only in T-221 (find 24). The rest has none.**

### 9. Hierarchy of Home. Confidence: medium
- `S/home`: "Continue" glows over "Quests", hero 375 of 1080 wide. The reference hero with her effect fills nearly the whole width, two more stand behind her.
- The build number stands on top of every menu page (y 65). It alone says "not finished". Move it into Options.
- **Ticket: T-247. Hero larger and the build number: not in it.**

### 10. No life. Confidence: low from pictures
Still pictures cannot show it. T-245 (7), T-247 (3), T-251 and T-252 cover it.

## What reads as AI, with examples

Experts in a study of 2024 named exactly our list: "too clean, rendered, and detailed", "no variety in composition, edges, distribution of detail", parts that blend into each other, armor that should match but does not. For anime they looked at hands, hair, eyes, lines ([Organic or Diffused](https://arxiv.org/html/2402.03214v1)).

| Tell | Where | How sure |
|---|---|---|
| **Same glow round everybody** | Nine of ten `figure_u*.png` (u14 sits in a glowing arch instead): halo of 36 px and a bright line of 7 px, added by our code. Also the same sun rays behind all ten faces | Very sure; ours to remove |
| **Rim light and lit edges everywhere** | u01 (fire on both sides, yet a clean white lit edge in the hair), u15 (violet line), u08 | Sure |
| **Gold scrollwork without meaning** | Coat hem of u01, hood of u02, lapels of u08, collar of u14. Clasp-and-collar repeats on u01, u02, u05, u14 | Sure |
| **Parts that do not connect** | u01: shoulder plate on one side melts into the coat; chain and brooch at the throat have no start. u02: cape pale and see-through on one side, solid on the other | Fairly sure |
| **Detail equally strong everywhere** | u07 and u10: belt, fur, scars, boots all as sharp as the face. The reference keeps large flat black or white shapes and puts detail at face and weapon | Sure |
| **Each hero by another hand** | u05 flat and soft, u07 western comic, u10 heavy painting, u15 flat black. Side by side: not one artist | Sure |
| **Same pose family** | Whole body, centered, coat or cape spread below, in most of the ten | Fairly sure |
| **Stock scenes** | Violet dusk, floating castle, waterfalls, crystals: in most banners and backdrops, also the same ruins, houses and giant cropped again | Sure |
| **Faces** | Women u01, u05, u15: same jaw, nose and mouth. The men differ | Medium |

**What is not wrong:** line and cel shading are mostly clean, faces are appealing. The pixel figures are the best and most even part: one size, one outline, dark and clear. No sign of wrong anatomy was searched for here (`docs/ART_EVIDENCE.md` did that).
**Warning from the same study:** people also call human work AI when it has careless mistakes. So the holes in the hair cost us twice.

## Physically based materials: right or wrong?

**Wrong as the cause, right as an instinct.** PBR computes light on 3D surfaces. Our heroes are paintings and pixels; their light is already drawn in. Adding PBR would change nothing on a menu and could make figures look like plastic.
- A leading anime-look 3D fighter went the other way on purpose: light set by hand for each character, no reliance on normal maps, "kill all the 3D-ness" ([Game Watch](https://game.watch.impress.co.jp/docs/news/20150307_691725.html), [GDC talk](https://gdcvault.com/play/1022031/GuiltyGearXrd-s-Art-Style-The)).
- The person is right that **materials must look like something**: gold, glass, iron and cloth need different highlights. In 2D that is a rule for painters: metal = hard narrow light and dark bands, glass = one sharp light band, cloth = soft two steps.
- The 2D counterparts: one light direction for everything; a contact shadow; a tint of figures by the place; 2D lights that flash on figures at a hit; normal maps for sprites.
- Normal maps are possible in Unity but cost an extra full-size pass per layer ([Unity](https://docs.unity3d.com/Manual/urp/SecondaryTextures.html)). They come free only when the figure is rendered from 3D, as Dead Cells did ([deep dive, copy](https://www.jikguard.com/news/art-design-deep-dive-using-a-3d-pipeline-for-2d-animation-in-dead-cells)). Ours are drawn. **Advice: not now.** Tint, flash and shadow give most of it for nearly nothing.

## How others get there

- **Small library, strict rules.** Unity's guide for mobile menus: small stretchable parts, consistency of style above all ([part 1](https://blog.unity.com/en/games/mobile-ui-design-best-practices-part-1), read only as a search excerpt).
- **Value first.** "If everything stands out, nothing does" and each piece gets its own brightness (course slides and the Dota 2 character guide, [copy](https://www.scribd.com/doc/298310210/Dot-a-2-Character-Art-Guide), excerpts only).
- **Normal weight for running text,** strong weight rarely ([Meta](https://developers.meta.com/horizon/design/styles_typography/)).
- **Pixels and smooth grounds can live together,** but raising the detail of the ground alone makes figures look strange ([Octopath II makers](https://www.unrealengine.com/developer-interviews/octopath-traveler-ii-builds-a-bigger-bolder-world-in-its-stunning-hd-2d-style), excerpt).
- **Pixel clean-up:** snap to the grid, limit the palette. We do both already (`art-src/style.md`, 48 colors).
- **Own trained style:** common advice is training on one's own art and painting over the best results. These sources are mostly sellers ([example](https://layer.ai/blog/ip-consistency-ai-generation-guide-game-studios)). Training on our present ten would teach the glow and the scrollwork. First five to ten pictures finished by a person's hand, then train on those.
- **Nobody showed proof** of a game with unedited generated art that passes as hand-made. I found no named studio with a documented recipe. The person's "I've seen many" may be true; I could not confirm one.
- **The public risk is real:** several games of 2025 and 2026 had to replace such art after players found it ([Crimson Desert](https://www.pcgamer.com/games/rpg/crimson-desert-team-apologizes-after-players-find-ai-art-in-the-game-our-intention-has-always-been-for-any-such-assets-to-be-replaced), [1666 Amsterdam](https://kotaku.com/1666-amsterdam-apology-ai-assets-panache-genai-2000705525)).

## What to do, in order

**A. Now, by code, no purchase**
1. T-241 and T-217 into main before any other look ticket.
2. New small ticket "clean cut-outs": hair holes, rings, straight edges, town collage, build number.
3. Kit in three tiers, with grey ground and four roles of letters. Split T-250: **the values and frames first**, its page rules last. Otherwise six tickets polish pages in a skin that then changes.
4. New ticket "nobody covers anybody": plates, lanes, draw order, contact shadow, quieter field.
5. Glow of heroes: take the double halo off. Color comes from the place behind them.
6. Running: T-244 to T-249.

**B. New or repainted pictures (our credit, about 35 dollars left)**
7. Seven fight items and about ten materials in one painted style: cents each, a few dollars in all [estimate].
8. Two grounds without violet dusk (day, interior). One new first, then decide.
9. Change the recipe in `art-src/style.md`: one light side; rim light only where a source is; ornament in at most two places; 40 % of the figure large calm shapes [start]; feet, back hand and hem simpler than the face. Try it on **one** hero, blind, against the old one. Not all ten: the person likes them.

**C. A human hand**
10. Menu skin. Agency from 3,500 euros a month ([Game-Ace](https://game-ace.com/hire-ui-artists/)); one indie advert offered 2,000 to 5,000 pounds for a game's UI artist ([advert](https://workwithindies.com/careers/starlit-lion-games-ui-artist)).
11. Last hand on ten heroes: fix connections, calm the ornament, bring all to one line and shading. Single freelancers ask about 100 to 300 dollars for a whole new figure, 50 to 100 % more for commercial use ([price sheet example](https://docs.google.com/document/d/1e6K_grMhmH6GZY18DXbKHswPiWZiQJ6YMj3avj3nFv0/export?format=pdf)). That makes roughly 1,500 to 6,000 dollars for ten new ones; I found no price for painting over. Start with one hero as a test.
12. Logo and titles of banners. T-233 prepares the hand-over.

**Needs the orchestrator's ruling:** R58 and R112 against the person's words of today. Proposal: our own work must pass the checks below; only the last hand waits for the hired person.

## Rulebook: a page or picture may merge only if

"Auto" = a test can do it. Numbers marked * are starting values, to be tuned on five pages the person likes.

**Page**
1. No stand-in shape, puppet or silhouette is reachable in a build that leaves the house. Auto.
2. At most **one** part with ornament of the top tier on a page; cells, rows and tabs have none. Auto.
3. No color family over 45 %* of the page; at least 20 %* grey or near black. Auto. (The reference breaks 45 on some pages, so this is a warning with a written reason, not a wall.)
4. At most 4 text roles and 4 sizes; at most 60 %* of the texts pure white; no outline on text inside a box. Auto.
5. Shrunk to 108 px wide and grey, the main button is still the first thing seen. Judge.
6. No more than 30 %* of the height without content, unless a picture stands there. Auto.
7. Two different things never share one picture. Auto.
8. One icon style for each job: painted = things, flat = commands. Auto by list.
9. No text or plate over a face; no hero covers more than a quarter* of another at rest. Auto in the fight.
10. Every button has normal, pressed, off and waiting. Auto.

**Picture**
11. Laid on pure green and on black, enlarged 4 times: no leftover ground, no fringe. Auto finds suspicious areas, eyes decide.
12. Every glow ends at zero inside its frame, without visible rings. Auto.
13. One light side, written in the record; every shadow and lit edge agrees. Judge, each part enlarged.
14. Rim light only with a source in the picture. Judge.
15. Ornament in at most two places; each strap, chain and plate can be followed from start to end. Judge.
16. Face and weapon carry the most contrast; the rest is calmer. Auto by edge strength, plus judge.
17. Beside all ten others: "same hand?" by a fresh judge.
18. Shown at the size it is used at, never scaled up. Auto.

**Gate:** a page with a "no" on 1, 7, 9, 11 or 12 cannot merge. The person sees before and after for any change of the kit.

## Could not check

- Movement, sound and touch: only still pictures. Frame rate and a real phone: none here.
- No blind judges were used: this session has no tool to start agents. All looks are by one pair of eyes that knew the complaint.
- The fight page has no layout file, so its places are by eye.
- Small phone glass mostly; tall and tablet were left to round-2-look.
- Whether the stand-ins appear in exactly the fight the person played; the pictures come from the same commit.
- Several sources were readable only as search excerpts, as marked. Prices are examples, not offers.
