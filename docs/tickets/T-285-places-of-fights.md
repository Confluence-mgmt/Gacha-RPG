## T-285 Each fight stands where the story says

**User:** When the story says a burning street, I fight in a burning street

**Lane:** serial

**Read:** This file, `docs/tickets/T-214-a-place-in-every-fight.md`, `docs/style/look2.md`, R85, R89, R114, R115, R120, R125

**Borrows:** The three layers, sizes and the cutting tool of T-214 (`client/Assets/Art/Places/Paint~/places.py`), the painted places of the pages before a fight

**Owns:** `client/Assets/Art/Places/`, `client/Assets/Game/BattleView/Logic/Places.cs`, `client/Assets/Game/BattleView/Tests/Logic/PlacesTests.cs`, `art-src/places/`, `docs/pictures/T-285/`, the part "places" of `tools/art/jobs/north_star.json`, `tools/art/jobs/artjobs/places.py`, `tools/art/jobs/tests/test_places.py`

**Stays out of:** `config/stages.json`, `client/Assets/Game/Impact/`, `client/Assets/Game/BattleView/Logic/LightGate.cs`

**Blocked by:** T-262, T-264

**Done when:**
1. A list first: which places the story and the pages promise, how many we need at least, which a repaint of ours can give. Chapter 1 first: about four places for ten stages; then chapters 2 and 3
2. Every place has far, middle and ground layer, the same horizon and light from the same side as the two of today, and a calm field where the fighters stand: each hero and enemy is told apart from it at once, also the dark ones
3. The light gate (R85) holds on every place; a bright place is measured as its own ground -> `PlacesTests`
4. The stage's place and the picture on the page before the fight show the same spot
5. No border, no repeated piece, no writing, no person in the picture (R120)
6. Two blind judges: a finished game, 7 or more, and not the same place twice
7. Memory and loading within today's limits: one place loaded at a time
8. The tool buys exactly the layers listed, within its sum and its tries, and refuses everything beside them -> `test_places.py`

**Must-hold:** 2, 3, 5, 8. No purchase before the words and the door are on main

**Notes:** Found by the robot in the seventh build: two places for the whole game, day and dusk. Only chapter 1 is bought first; the rest after it has passed the judges.

### The list: 30 stages, what they promise, and the places they need

From the names and sentences of the stages (`strings`), the scenes (`story.en.json`) and the looks in `docs/CAMPAIGN.md`. A place is a middle layer of its own; sky and floor are shared where the story stays in one world. "Other light" is made by our code out of the same pictures and costs nothing.

**Chapter 1, Karrow: midnight, lit by fire. Orange, soot black, gold**

| Place | Stages | Promised | Within the place |
|---|---|---|---|
| **A. The camp before the wall** | 1 The Siege Camp, 2 The Red Road, 3 Under the Wall | Tents and siege engines, smoke over the city; a paved road; forty days of ladders at the foot of the wall | 2 redder, 3 darker and nearer, with the wall large |
| **B. The broken gate** | 4 The Broken Gate, 5 The Captain of the Breach | A gate sixty meters high, split in two, burning between its towers | 5 with more fire |
| **C. The burning street** | 6 Street of Ash, 7 The Burning Market, 8 The Last Barricade | Open doors, stalls and sacks, carts and a mill wheel nailed together | 6 ash and gray, 7 bright fire, 8 darker, mirrored |
| **D. The citadel stairs** | 9 The Citadel Stairs, 10 Gorvane the Gatebreaker | Wide stairs, columns, the enemy's throne of this night | 10 with the fire behind him |

**Chapter 2, the sea floor: green light from above. Dark teal, bone white, tarnished gold**

| Place | Stages | Promised |
|---|---|---|
| **E. The road through the sea** | 1 The Road Through the Sea, 2 Walls of Water, 3 The Drowned Vanguard | Standing walls of water on both sides, fish behind them |
| **F. The camp at the tide line** | 4 Camp of the Faithful, 5 The Anchor Knight, 7 The Tide Line | Wet tents, ropes, the shore where Oriel crawled out |
| **G. The graveyard of ships** | 6 Graveyard of Ships, 8 The Leaning Cathedral | Thirty wrecks; behind them the church that lies on its side |
| **H. The flooded nave** | 9 The Flooded Nave, 10 Saint Maelis | Tall windows, water on the floor, hymn books |

**Chapter 3, the wood that ate a castle: cold morning fog. Deep green, black, blood red leaves**

| Place | Stages | Promised |
|---|---|---|
| **I. The king's road** | 1 The King's Road, 2 The Witches' Clearing, 3 The Thorn Line | An old road between firs, a clearing, thorns |
| **J. The hanging wood** | 4 The Hanging Wood, 5 The Antler Knight | Branches that lift empty armor |
| **K. The eaten castle** | 6 The Eaten Wall, 7 The Red Court, 8 The Guard Without Blood | Walls gripped by roots, a court full of red leaves |
| **L. The hall of roots** | 9 The Door of Roots, 10 Harrec, the Rooted King | A throne hall with the red tree growing out of it |

**At the least: twelve places, four for each chapter.** The weakest join is stage 8 of chapter 2: the cathedral stands only in the distance there. A place of its own would be the thirteenth. Dusk and day of today stay for the arena, the daily stages, the giants and the raid.

**What is ours already**

| Picture | Use |
|---|---|
| `field_a_ground`, dark paving with glowing seams | The floor of B, C and D in other light. Free |
| `field_a_mid2`, `field_a_far2`, `field_b_*` | Not for the story: fallen statue, crystals and floating islands belong to no stage of it |
| `land_1`, `land_2`, `land_3`, the islands of the map | Too slanted for a field. They say what each world looks like, so each new place is held beside its own |

**To buy for chapter 1: six pictures**, at 2K with the painter of today's places (.06 each): one night sky with smoke and the glow of the fire for all four, four middle layers, one floor of trodden earth for the camp. That is .36; with two tries for each .72, of the 1 dollar of R125. Chapters 2 and 3 need about seven each (.42), for no floor of ours fits them.

**The dark enemies.** Black hounds and dark red shields would vanish in a black city. So the fire stays at the sides and high up, and behind the fighters lies a calm band of lighter, smoky gray violet, with the floor a step lighter than they are.

**The floor on a tall glass.** There the ground begins higher (repair of T-264), so the floor of the camp is painted with its far edge near the top, small even shapes and no lines into the depth: it can be stretched and moved without showing it. The sky carries an even band of haze around its horizon, so the middle layer may slide up or down before it.
