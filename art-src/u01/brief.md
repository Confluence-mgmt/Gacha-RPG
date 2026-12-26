# Kaeda Voss (u01): the brief

Our own first choice, design 1 of the eight in `designs.md`. If the person picks another one, its sheet there replaces the parts marked with *.

## Who she is

- 34 years old, human, fire. She casts the great bells that hold the islands in the sky, and she breaks up the ones that are lost, so that new ones can be poured.
- **Attitude:** patient. A bell tells you where it will crack if you listen long enough. She waits, listens, hits once, and then does not stop. Dry humor, never boasts, never hurries.
- **Body:** broad shoulders, strong forearms, sturdy hips, brown skin, straight nose, wide calm mouth. She looks like somebody who lifts iron every day.
- An adult, dressed for work: closed to the neck, long sleeves, flat boots.

## One big idea

Her fighting idea: stronger the longer the boss is Broken. **Her weapon counts it.** Five thick iron rings sit along the shaft. A Break lasts 10 seconds (`config/bosses.json`), so every 2 seconds one more ring glows, from her hands up to the head. When all five glow, everybody at the table knows: now.

- The glow is an effect of the app on five fixed points of the shaft. It is never painted into the body (ruling R66), so no pose is needed twice.
- Without a Break the weapon is dark, cold iron. That contrast is the idea.

## The weapon *

- **The tongue of the first bell that fell silent** (the clapper, the part that swings inside). One straight dark iron shaft, a smooth bronze head like a pear at the far end, five iron rings on the upper half.
- **Length: 0.95 of her height.** At 104 pixels: 99 pixels in all, of that the head 24 long and 20 wide, the shaft 4 thick, each ring 5 long and 8 wide with 5 between them.
- In the trial 10% more or less is allowed: 89 to 109 pixels.
- It is not a hammer: no flat face, no crosspiece. The round head swings through, it does not knock.

## Three things nobody else has *

1. The bell tongue with its five counting rings.
2. One huge quilted heat glove, up to the shoulder, only on the left arm: the one that holds the hot end. The right arm is bare of all this. That is the reason for the asymmetry.
3. Round ear guards of leather and bronze around her neck. She puts them on before her strongest move. Nobody else gets a warning.

## As a black shape at 110 pixels *

A pear on a long slanted line high behind the head; one arm twice as thick as the other; a coat like a bell, straight at the shoulder and wider at the knee; hair cut off in a straight line at the jaw. Four marks, each at least 8 pixels wide. If one of them is lost in the black shape of the battle still, the still is made again.

## Calm and busy

- **70% calm:** coat, apron panel, boots, shaft, bronze head. Plain cloth, one or two large folds.
- **30% busy:** the face, the rings of the weapon, the seams of the glove. Nowhere else.

## Five colors *

| Color | Hex | Where |
|---|---|---|
| Soot blue | `#232838` | Coat, hair, boots, outline |
| Madder red | `#B83A2E` | The glove, nothing else as large |
| Raw linen | `#E6D5B0` | Apron panel, the pale lock |
| Old bronze | `#B07A3C` | Head of the weapon, ear guards |
| Brown skin | `#A9694A` | Face, right hand |

Each gets three steps. Iron is the soot blue, one step lighter. Fire is one red arm and a glow that comes later, not a red costume. No pure green, so that a green background can be cut away.

## How things connect *

- The glove hangs on a strap that runs across the chest to a buckle under the right arm. Take the strap off and the glove falls.
- The apron panel is held by a belt and by the same strap.
- The ear guards sit on a stiff bow around the neck, lying on the collar.
- The weapon has no holder. It is always in a hand or on the shoulder.
- The hand with the glove is always nearer to the bronze head, the right hand nearer to the end.

## How she stands and moves

- **Battle:** side view, faces **left**, 2.75 heads tall, 96 to 110 pixels (aim 104) on 256 x 256. Light from above and slightly in front. **Key art:** natural, seven and a half heads.
- **Stance:** soft knees, weight in the middle, weapon on the shoulder, head tilted a little toward the iron: she listens to it.
- **Idle:** one breath, and two fingers tap the beat on the shaft. She counts. Nobody else may count in the idle.
- **Attack:** heavy and with few poses. She leans far away from the enemy, carries the weapon over the top, and ends in one long line from the back heel to the bronze head. Then she stays there.
- **Dash** (her movement): low, weapon trailing behind.

## Is she like somebody we know?

Searched on 2026-12-26. "Search" is what the results said, "memory" is what we know ourselves and could not open that day.

| Nearest | What they share | How ours differs |
|---|---|---|
| Kaede in Final Fantasy Brave Exvius (search: katana, bow, spear, gun), in Plasma Sword, in Madoka Magica: Magia Exedra; Kaedehara Kazuha in Genshin Impact (search: a man with a sword) | Nearly the same first name | No blade, no Japanese dress. **The name is common in games: something for the trademark check (15.8)** |
| Marin in Hyrule Warriors (search) | Fights with a bell | Hers is a bell that rings. Ours is only the tongue, an iron tool |
| Volodar in Armello, Ruin in The Seven Deadly Sins (search) | A bell on a staff | Men, ritual staffs with a hanging bell. No bell hangs on ours |
| Aran de Lira in Blades of Fire (search) | A smith with a great hammer | A man, a hammer with a flat face |
| Himeko in Honkai (search: fire. memory: long red hair, great sword) | Woman, fire, large weapon | Short black hair, round blunt weapon, work coat, no red dress, no sword |
| Dehya in Genshin Impact (search: fire, mercenary. memory: strong build, long mane, bare midriff) | Strong woman, fire | Closed clothes, one thick arm, calm instead of wild |

No woman who fights with the tongue of a bell was found. A search proves nothing for sure. The blind judge of `trial.md` is asked for names again.

## For whoever builds the fight

`config/skills.json` and `config/effects.json` have no value yet that grows with the time of the Break: her passives are always on. The picture above needs one, or the rings would promise something that does not happen.
