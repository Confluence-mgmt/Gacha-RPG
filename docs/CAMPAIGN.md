# Fragments of Infinity: the campaign

## 1. The story on one page

Magic reached its peak. Cities flew. The sick got up and walked. And everybody wanted to own it.

**The Empire** said: one throne must rule magic, or there is chaos.
**The Church** said: magic is God, and whoever uses it freely is a heretic.
**The Free Cities** said: magic belongs to everyone.

They fought for a hundred years.

To end the war, the greatest mages of all three sides built one weapon: **Infinity**. Power without end. They promised peace.

On the day it was lit, all three armies marched to seize it. It broke. The world broke with it.

Now there are endless **Fragments**, torn pieces of the world. In every Fragment, somebody else won the war. The winner holds a piece of Infinity, and with it he holds the day of his victory in place. An emperor whose legions never die. A saint whose crusade never ends. A general whose city never stops burning. They are called the **Victors**. In their own world they are gods.

One portal still stands. It belonged to no side. **You are its Warden.** Heroes step through it from all three armies, the living and the fallen. Yesterday they killed each other. Today they are your team.

You enter a Fragment. You bring down the Victor. You take his piece of Infinity. And that part of the world comes home.

At your side marches **Marshal Cassian Voss**, the greatest general the Empire ever had. He wants the world whole again, too.

But whoever holds all of Infinity holds the power that broke the world. And he is counting the pieces.

### The three powers

| | Belief | Colors | Shapes and armor | Banner | Buildings |
|---|---|---|---|---|---|
| **The Empire** | One throne, or chaos | Crimson, gold, white | Straight lines, squares. Full plate, square tower shields, short red capes, helmets with a stiff crest | Gold crown above an upright sword, on crimson | Huge square stone, columns, victory arches, wide straight roads, giant statues |
| **The Church** | Magic is God | White, night blue, pale gold | Tall and narrow. Long robes over thin plate, closed helms without a face, veils, a metal ring behind the head | A white eye in a ring of rays, on night blue | Spires, stairs, stained glass, pale stone, thousands of candles |
| **The Free Cities** | Magic is everyone's | Copper, dark green, soot black | Nothing matches. Leather, rivets, half armor, long coats, guns and cannon driven by magic | An open hand holding a flame, on dark green | Towers of all heights, bridges, chimneys, cranes, harbors, engines |

**The mark of a Victor.** His piece of Infinity sits in his body or his weapon, where everybody sees it: a splinter of white light with a violet edge, and cracks of the same light running out from it. Nothing else in the game has this white and violet. The player learns in one fight: hit the one who shines.

**You** are the Warden of the last portal. No face, no voice, no side. The heroes speak, you decide.

**Cassian Voss** is Kaeda's older brother. Allied with you in arcs 1 to 5, Emperor of everything in arc 6, the last enemy in arc 7. He is no liar and no madman. He has seen what happens when nobody rules, and he is sure that he would do it better.

### The turns, for us only

1. Someone else has a portal and takes pieces too (chapter 3). It is Voss (chapter 5). He joins you.
2. It was Voss who gave the Empire's order to march on Infinity (chapter 11). He admits it.
3. Magic was running out. All three leaders knew, and told nobody (chapter 17). That was what the war was about.
4. Infinity makes nothing. It drains other worlds (chapter 23).
5. The pieces are joined. Voss takes them and crowns himself (chapter 29).
6. Beaten in his palace, he steps into Infinity (chapter 35).
7. You win, and nobody gets it: every hero carries one piece, no hand holds them all (chapter 40).

## 2. The forty worlds

**How to read it.** Size: a normal hero is 104 pixel rows high, the tank 146 (R77). Mid bosses 150 to 200, end bosses 260 to 500, always wholly in the picture.

**Mechanics.** Every boss has the five orbs, the big attack and the Break bar. The column names what comes on top.
`[OK]` the fight can do it today, with config alone. `[128]` to `[133]` comes with that ticket, already planned for the heroes. `[N1]` to `[N5]` is small and new:

| New | What | Used in | Until it is built |
|---|---|---|---|
| N1 Reinforcements | At half health the boss calls three more enemies | 9, 18, 28, 32, 37 | They stand in the wave from the start `[OK]` |
| N2 Strip | One hit takes all buffs off the team | 24, 30, 35, 38 | Attack down on the team `[OK]` |
| N3 Shared fall | Two bosses must fall within 10 seconds, or the first stands up again | 14, 39 | Two waves, one after the other `[OK]` |
| N4 Gauge drain | One hit takes 30 Arts gauge from each | 23, 27, 36 | Seal, no skills `[OK]` |
| N5 Passives for enemies | Enemies may carry passives, as heroes do | 13, 21, 25, 31 | A skill with a cooldown `[OK]` |

Chapters 1 to 8 need nothing new. `[OK]` was read off the config schemas, the code that turns config into a fight, and the sim's notes. No boss here was run.

### Arc 1: The Last Gate (chapters 1 to 5)
Five worlds, five elements, five kinds of war. The player sees at once how far this game goes.

| # | World, element | Story in one sentence | Stands on, what we change | Look: place, light, three colors, landmark |
|---|---|---|---|---|
| 1 | **The Burning Gate**, fire | After forty days of siege the Empire took the free city of Karrow in one night, and its general will not let that night end. | The fall of the great walled cities, Troy and Constantinople. The people got out; only the soldiers are trapped in the night. | City under siege. Midnight, lit by fire. Orange, soot black, gold. A city gate sixty meters high, split in two, burning between its towers |
| 2 | **The Drowned Crusade**, water | A saint led her army across the bed of the sea, the sea fell on it, and she made the dead march on. | The parting of the sea, and the crusades. Here the miracle fails and nobody may say so. | Sea floor under a wall of standing water. Green light from above. Dark teal, bone white, tarnished gold. A cathedral lying on its side, half in the sea |
| 3 | **The Walking Wood**, earth | A lord murdered his king and was promised he would never fall until the forest came; the forest came, and he let it in. | Macbeth. Ours made a pact with the wood and became its king. | Black forest that has eaten a castle. Cold morning fog. Deep green, black, blood-red leaves. A red tree higher than the castle, growing out of its throne hall |
| 4 | **The White Trial**, light | The Church won, and now it tries every living soul, day and night, and finds all guilty. | The witch trials and inquisitions, with an invented church. The accused fight back. | City of white stone stairs. Merciless noon. White, pale gold, ash black. A seated judge of marble, a hundred meters high, his eyes hollow |
| 5 | **The Night Ride**, dark | All three powers hired the riders of the steppe, and the riders kept everything. | The Mongol conquests, with an invented people that has no home and no emperor. | Endless black grass. Huge low moon. Violet black, moon silver, torch orange. A hill made of ten thousand captured banners |

| # | Enemies | Mid boss | End boss, and what is special | What the level demands | Heroes |
|---|---|---|---|---|---|
| 1 | War hound, siege shield, burned mage, crimson knight | Crimson knight with a captain's crest, 150 | **Gorvane the Gatebreaker**, 300. Black siege armor, the right arm is a battering ram with an iron head. Big attack on the whole team `[OK]` | Skills, Arts, Break before the fifth orb | Dorrin Holt, Kip Barrow |
| 2 | Drowned hound, reef shield, veiled ghost, drowned crusader | Drowned crusader with anchor and chain, 160 | **Saint Maelis**, 320, floats. White veil ten meters long, crown of coral, a ship's anchor as her staff. Heals herself on a cooldown, Freeze `[OK]` | Break her before she heals. A healer who cleanses | Oriel Dawnmere, Isolde Finn |
| 3 | Bark wolf, root guard, wood witch, briar knight | Briar knight with antlers, 170 | **Harrec, the Rooted King**, 340 and as wide. Sits on a throne that walks on roots, crown of antlers. Bark takes away 60% of the damage for 11 seconds, again and again `[OK]` | Hold the Arts until the bark is off | Moss Oda, Orsk |
| 4 | Faceless guard, torch bearer, veiled judge (floats), white hound, accused who were broken (fast) | **The Headsman**, 190. Hood, axe as long as he is | **The High Judge**, 360. No face, two arms like the beam of a scale, a bowl of fire in each hand. First wave: only physical damage counts. Second wave: only magic `[OK]` | Both kinds of damage in one team | Sable Wick, Lumi Hart |
| 5 | Steppe rider (dash), horse archer (ranged), black wolf, bone shaman | **Grey Fang**, wolf, 200 | **The Lord of Ten Thousand Banners**, 380. Rider and horse in one suit of black plate, banners on his back like wings. Orbs fill twice as fast, Blind `[OK]` | Not every big attack can be stopped: protect the team | Ravik Thane, Rusk Aldergrave |

**Turn.** Chapter 3: a part of Harrec's piece is missing, cut out with a blade. Someone was there first, with a portal like yours. Chapter 5: you take the rider's piece, and another portal opens. The last legion of the Empire marches out. At its head: Marshal Cassian Voss. "We have been fighting the same war from two ends."

### Arc 2: The Empire (chapters 6 to 11)
Six worlds in which the throne won. Voss knows them all: he marched in every one.

| # | World, element | Story in one sentence | Stands on, what we change | Look: place, light, three colors, landmark |
|---|---|---|---|---|
| 6 | **The Eternal Capital**, light | In this world the Empire never fell, and its people have been fighting in the arena for a thousand years to please one man. | The Rome that did not fall. The emperor is long gone; the games go on for his statue. | Marble city. Blue noon. White marble, sky blue, gold. A golden colossus standing astride the main road |
| 7 | **The Frozen Legion**, water | A hundred thousand men were ordered to march through the winter, and they are still marching. | Napoleon's march of 1812. Ours froze on their feet and obey even so. | White plain, blizzard, dim sun. Ice white, steel blue, dark red coats. A whole army frozen upright on a lake |
| 8 | **The Clay Emperor**, earth | The first emperor had his army buried with him, so that he could conquer death too. | The First Emperor's clay army. Ours wakes, and Kaeda's sword was forged in his tomb. | Buried city. No sky, light from below. Clay ochre, quicksilver, jade. A river of quicksilver around a black pyramid |
| 9 | **The City of Gold**, fire | An imperial captain landed with four hundred men, took a city of gold, and had himself worshipped in it. | The conquest of the Americas. The people of the city are our allies and win it back. | Rain forest, storm, wet stone. Leaf green, gold, rain grey. A stepped temple of gold with a warship on its top |
| 10 | **The Hundred Castles**, dark | A hundred lords fight for one sword, and the sword is winning. | Japan's age of warring states. The Victor is the empty armor that carries the blade. | Castles on black rock. Red dusk, falling maple leaves. Crimson, black lacquer, pale moon yellow. A black castle, nine roofs high |
| 11 | **The Throne**, light | The emperor was murdered by his own sons, and he got up and kept the throne. | The murder of Caesar, and King Lear. The dead man keeps his throne. | One hall without end, with cold white light from above. Purple, old gold, bone white. A throne as high as a tower, on a stair of shields |

| # | Enemies | Mid boss | End boss, and what is special | What the level demands | Heroes |
|---|---|---|---|---|---|
| 6 | Legionary, standard bearer (makes others stronger), net fighter, arena lion | **The Champion**, 180. Two short swords, lion helmet | **The Colossus**, 500. The golden statue itself steps off its pillars. Takes damage only while Broken `[OK]` | A real breaker | Rusk Aldergrave |
| 7 | Frozen grenadier, frozen drummer (makes others stronger), ice wolf, gun crew (ranged) | **The White Gun**, 190. A cannon that its dead crew carries on their shoulders | **General Korr**, 360. Man and horse one block of ice, saber three meters long. Freeze on the whole team `[OK]` | Resistance to Freeze, or a cleanse on time | Garrick Tolm |
| 8 | Clay soldier, clay archer, clay chariot (dash), jade priest | **The General of the Left**, 200. Clay giant with a halberd | **The Clay Emperor**, 420. First wave: a clay giant. Second wave: the shell bursts, inside is a body of quicksilver, open only to magic `[OK]` | A team with two answers | Kaeda Voss |
| 9 | Conquistador with a gun, war dog in plate, gold-masked priest, jaguar of gold | **The Gold Jaguar**, 190 | **The Captain Who Became God**, 340. Rusty breastplate, four arms of melted gold, sun mask. Calls his gunmen `[N1]` | Hits on many, and one eye on the boss | Wren Hollis |
| 10 | Spearman, blade master (dash), fire archer, masked spirit | **The Two Retainers**, 160 each, sword and glaive, together in one wave `[OK]` | **The Empty Armor**, 380. Black and red lacquer with nobody inside, six swords. Orbs come fast, one cut through a whole line `[OK]` | Position. Do not stand in line | New: a sword saint, dark |
| 11 | Throne guard, poisoner, tax knight, crown wraith | **The Three Sons**, 170, three waves, each stronger | **Emperor Aurast**, 460. Seated: heals and gives himself a barrier. He stands up: attacks twice as hard `[OK]`, two waves | Everything learned so far | Halden Rook, Kaeda Voss |

**Turn.** The dying emperor points at your side: "I never ordered the march on Infinity. My Marshal did." Voss does not deny it. "I thought I could end the war in one day. I ended everything else."

### Arc 3: The Church (chapters 12 to 17)
Six worlds in which God won.

| # | World, element | Story in one sentence | Stands on, what we change | Look: place, light, three colors, landmark |
|---|---|---|---|---|
| 12 | **The Plague Saint**, dark | The city prayed for one more day of life and got it, every day, with the plague. | The Black Death. Nobody can die here, and that is the horror. | Narrow timber city. Yellow fog. Sick yellow green, rot black, candle white. A cathedral bricked up from the outside |
| 13 | **The City of Glass**, fire | Two holy armies burned the desert to glass over one city, and both claim it. | The crusades. Both armies are ours; neither is a real faith or people. | Desert of glass, two suns. Sand gold, turquoise, blood-red sky. A dome of glass with an army reflected in each half |
| 14 | **The City of Two Faiths**, water | One church split over one sentence, and a wall went through every house. | Europe's wars of religion. Two halves of the same church. | One street, cut in two. Grey rain. Rain grey, deep blue, copper red. Two half cathedrals that lean on each other |
| 15 | **The Burned Library**, fire | The Church burned every book on magic, and the ash is still falling. | The fires that ate the great libraries, and the burning of books. | Towers of shelves without end. Ash falls like snow. Charcoal, ash white, ember red. A spiral shelf two hundred meters high, glowing inside |
| 16 | **The Tower**, light | They built a stair to God, and those on top have forgotten those below. | Babel. Ours was finished. | Above the clouds. Morning. Rose, cloud white, brick brown. A tower whose foot nobody can see |
| 17 | **The First Voice**, dark | The head of the Church bought God's voice and paid with the souls of his choir. | Faust. The buyer is a priest. | Cathedral by night, water on the floor. Violet, black, candle gold. A wall of a thousand singing masks of stone |

| # | Enemies | Mid boss | End boss, and what is special | What the level demands | Heroes |
|---|---|---|---|---|---|
| 12 | Plague doctor, corpse bearer, rat swarm, flagellant (fast) | **The Corpse Cart**, 190. A wagon that pulls itself | **The Plague Saint**, 360. Swollen giant in golden robes, carried by the sick. Poison and Disease on all: healing counts half `[OK]` | Cleanse, or win fast | Veska Morrow |
| 13 | Sun knight, sand raider (dash), glass scorpion, siege priest | **The Glass Scorpion Queen**, 200 | **The Grand Master**, 340. Mirror shield as large as a door, burning sword. Hits back at whoever strikes the shield `[N5]` | Stop attacking for a moment | Aster Vale |
| 14 | Blue militia, red militia, preacher (seals), barricade engine | **The Doorbreaker**, 180, ram on two wheels | **The Two Bishops**, 280 each, blue and red, one staff broken in two. Must fall together `[N3]` | Split the damage | New: twin sisters, healer and fighter |
| 15 | Ash monk, burning book (floats), chain keeper, ember hound of pages | **The Torch Father**, 180 | **The Censor**, 380. Mouth sewn shut, coat of chained books, brand of iron. Seals the skills of the whole team `[OK]` | Win with Arts and items alone | Pell Quickwick, Fenwick Pyre |
| 16 | Tower mason, winged guard (floats), stair knight, stone lion | **The Gate Angel**, 200, stone wings | **The Voice on Top**, 420. Body of stairs and arches, a trumpet for a head. Curse: no items for the whole team `[OK]`. Five waves | Endurance: five waves on one health bar | Cyra Vantage |
| 17 | Mask singer, candle knight, kneeling giant, shadow of a priest | **The Choir Master**, 190, eight hands | **The First Voice**, 460. White robe, inside it a hundred open mouths of light. Wave one heals; wave two gets faster with less health `[133]` | Burst at the right moment | Oriel Dawnmere, Halden Rook |

**Turn.** Under the altar lie the counting books of three rulers. Magic was running out. The Emperor knew, the Church knew, the Cities knew. For a hundred years people died for a well that was almost empty.

### Arc 4: The Free Cities (chapters 18 to 23)
Six worlds in which freedom won. It did not end better.

| # | World, element | Story in one sentence | Stands on, what we change | Look: place, light, three colors, landmark |
|---|---|---|---|---|
| 18 | **The Golden Harbor**, water | The richest city sold weapons to all three armies, and it sold the gate of Karrow. | The merchant republics, Venice above all. Dorrin finds out who opened his gate. | Harbor in the evening sun. Turquoise water, gold, wine red. A palace on a thousand ships chained together |
| 19 | **The Red Assembly**, fire | They cut off the king's head, then the nobles', and then they could not stop. | The Terror of the French Revolution. | Square at dawn, wet stone. Blue grey, red flags, steel. A guillotine as high as a church tower |
| 20 | **The Iron Front**, earth | Two trenches, four years, twelve meters won. | 1914. Two Free Cities against each other; no real nation. | Mud, wire, dead trees. Searchlights in gas. Mud brown, gas green, searchlight white. A stranded iron fortress on tracks |
| 21 | **The Engine City**, fire | A maker built soldiers so that nobody would have to die, and the soldiers ran out of enemies. | The golem and Frankenstein. | Factory city, no people. Furnace glow, blue sparks. Copper, soot black, electric blue. A half-built iron giant hanging in cranes |
| 22 | **The Storm Fleet**, water | The last free fleet flew above the clouds to be safe, and turned to piracy to eat. | The great armadas, and Icarus. | Airships in a thunderstorm. Lightning. Cobalt, storm white, brass. A flagship built into the skeleton of a dragon |
| 23 | **The White Sands**, light | This is where they built Infinity, and here the test has just begun. | The bomb of 1945. We show the makers and the countdown, no city and no victims. | Salt desert before sunrise. White, black glass, violet glow. A steel tower with a white light on top, a crater of black glass around it |

| # | Enemies | Mid boss | End boss, and what is special | What the level demands | Heroes |
|---|---|---|---|---|---|
| 18 | Masked duelist (dash), harbor bravo, gold guard (shield), water thief | **The Debt Collector**, 180, scales and hook | **The Prince of Coins**, 340. Gold mask, cloak of keys, two gold giants beside him. The giants take his hits for him `[OK]`; new ones come `[N1]` | Kill the guards first | Dorrin Holt, Tilly Marsh |
| 19 | Pike rebel, drummer, black coat with pistols, cart of blades | **The Executioner's Wheel**, 190 | **The Tribunal**, 480. The guillotine walks on beams and wheels, the blade is its jaw. The blade falls on one line: nearly deadly without protection `[OK]` | Cover and barrier at the right second | Dagny Crowe |
| 20 | Trench soldier with gas mask, wire crawler, gun nest (ranged), gas ghost | **The Trench Digger**, 200, drill for a head | **The Iron Mother**, 460 and wide. Fortress on tracks, five guns. Closes its front plates: 60% less damage for 11 seconds, again and again `[OK]` | Break under constant fire | Kip Barrow, Cyra Vantage |
| 21 | Copper soldier, spider engine, repair drone (heals), furnace hulk | **The Foreman**, 190, four tool arms | **Golem Prime**, 420. Unfinished on one side: you see gears and a blue heart. Stands up once with half its health `[128]`, `[N5]` | Do not spend everything at once | New: an engine woman, breaker |
| 22 | Sky pirate, storm harpy, boarding gunner (ranged), lightning wolf | **The Boarding Captain**, 180, hook chain | **The Sovereign**, 500. Dragon skeleton with sails for wings, cannon in its ribs, floats. Paralysis on the whole team, area shots on the ground `[OK]` | Floating heroes shine, ground areas miss them | Tamsin Reyk |
| 23 | Guard in lead armor, glass walker, light ghost, builder engine | **Test One**, 200. The first try: a ball of white light in a cage | **The Master Builder**, 400. Maren's father. Burned to glass on one side, holds the light in his bare hand. Every orb drains the team's gauge `[N4]`; the big attack is the test: 85% of all health | Break it on every single round | Maren Sol |

**Turn.** Maren's father dies in her arms and says it: "It makes nothing. It takes." Every spark of Infinity was drained from another world. And those worlds had gods.

### Arc 5: The Elder Wars (chapters 24 to 29)
The worlds that Infinity drained. Their gods have woken up and want it back.

| # | World, element | Story in one sentence | Stands on, what we change | Look: place, light, three colors, landmark |
|---|---|---|---|---|
| 24 | **The First King**, earth | The first king of all killed his only friend rather than grow old. | Gilgamesh. Ours chose eternal life and lost everything else. | City of blue brick between two cedar forests. Evening gold. Lapis blue, brick gold, cedar green. A gate with two winged bulls |
| 25 | **The Last Winter**, water | The gods of the north lost their last battle, and the wolf is still eating. | Ragnarok. The gods are dead; the wolf won. | White ice under a dead sun. Aurora. Ice white, aurora green, wound red. A dead tree as high as the sky, the sun in the jaws of a wolf |
| 26 | **The Weighing Hall**, dark | A god weighs every heart, and for a thousand years no heart was light enough. | The judgment of the dead of the old Nile, with our own god. | Hall of black sand. Light only from gold. Black, gold, turquoise. A scale the size of a palace |
| 27 | **The War in Heaven**, light | Half of the sky rose against the other half, and both fell. | Paradise Lost and the war in heaven. Nobody here is called God. | Broken white islands in the sky. Rose dawn. White, rose, raven black. Stairs that end in the air, feathers falling |
| 28 | **The Waste Land**, earth | The king of the grail has been dying for a thousand years, and his land dies with him. | The grail and the wounded king. The grail was an Infinity too: another world broke before ours. | Dead fields, grey lake. No wind, pale fog. Rust, fog grey, one drop of silver. A ruined castle with one lit window |
| 29 | **The Coronation**, light | The pieces are joined, three armies cheer, and Voss sets the crown on his own head. | Caesar at the Rubicon, Napoleon in 1804. | The field before your own portal. Evening sun over grass. Gold, crimson, grass green. A ring of joined Infinity in the sky above ten thousand banners |

| # | Enemies | Mid boss | End boss, and what is special | What the level demands | Heroes |
|---|---|---|---|---|---|
| 24 | Bull guard, brick lion, lance bearer, cedar spirit | **The Bull of Heaven**, 220 | **The First King**, 440. Beard of blue stone, lion on his shoulders, axe and sword. One blow strips every buff `[N2]` | Buffs after the blow, not before | New: a wild man, his only friend |
| 25 | Dead shield warrior, frost giant, raven (floats), wolf pup the size of a horse | **The Bridge Keeper**, 200, great horn and sword | **The Wolf That Ate the Sun**, 500. The sun glows between its ribs. Rages when health is low `[129]`, `[N5]` | Save the Super Arts for the end | Garrick Tolm, new: a shield maiden |
| 26 | Jackal guard, wrapped king, scarab swarm, gold cobra | **The Devourer**, 200, crocodile, lion and river bull in one | **The Weigher**, 440. Black jackal body, head of gold. Calls its fallen guards back to life `[128]` | Guards and boss must fall together | New: a priestess of the dead |
| 27 | White wing, black wing, wheel of eyes, fallen archer | **The Gate of Swords**, 210, a wheel of blades with one eye | **The First Rebel**, 460. Six wings, three of them burned, spear of light. Drains the gauge `[N4]` | Win with little gauge | New: a fallen angel |
| 28 | Hollow knight without a lord, grave digger, rust wolf, fog maiden | **The Knight Who Asked Nothing**, 180 | **The Wounded King**, 380. Bent and huge, a spear through his side, a silver cup in his hand. The cup heals him, his last knights come `[N1]` | Disease on the king: his healing counts half `[OK]` | Moss Oda, new: a grail knight |
| 29 | Crown guard, crown archer, crown priest, crown engine: three powers in one uniform | **Kaeda's old captain**, 180 | **Marshal Cassian Voss**, 130, inside a giant of golden light, 420. Order first (barrier), then war (attack twice as hard) `[OK]`. You win the fight and lose the war | All that five arcs taught | Kaeda Voss |

**Turn.** The world is whole. The sky is blue. Voss stands under the ring with all of Infinity in his hand, and says: "Kneel. Nobody has to die for this again." Three armies kneel. Your heroes do not.

### Arc 6: The Crown (chapters 30 to 35)
One world, one emperor, no war. You are the enemy now.

| # | World, element | Story in one sentence | Stands on, what we change | Look: place, light, three colors, landmark |
|---|---|---|---|---|
| 30 | **The Perfect City**, light | No hunger, no crime, no war, and nobody may leave. | The peace of Augustus, and every state that watched its own people. | City of glass in perfect rows. Shadowless light. Milk white, pale gold, glass blue. A ring of golden eyes above the roofs |
| 31 | **The Black Isle**, water | Whoever does not kneel goes to a rock in the sea that is on no map. | The Bastille and The Count of Monte Cristo. | Prison rock in a storm. Night, one green searchlight. Sea black, wet grey, signal green. A tower that goes down into the sea instead of up |
| 32 | **The Pass**, fire | Three hundred against a million, and this time they only have to hold until sunrise. | Thermopylae and Spartacus. | Sandstone canyon, narrow as a street. Low sun, dust. Sand yellow, bronze, hard blue sky. Two cliffs carved into the kneeling figures of kings |
| 33 | **Brother and Sister**, fire | Kaeda leads one army, Cassian's banner leads the other, and both sing the same song. | The wars of brothers: the Roses, and the two brothers before Thebes. | Field of red flowers in the rain. Poppy red, wet green, white banners. A dead oak with both family crests nailed to it |
| 34 | **The Stopped Hour**, dark | He was losing a battle, so he stopped time, and the arrows are still in the air. | The day the sun stood still. | Battlefield hung in the air. Hard moonlight, no movement. Midnight blue, silver, arrow black. A wave of ten thousand arrows, frozen above two armies |
| 35 | **The Palace of Victors**, dark | He has called back every Victor you ever beat and made them his marshals. | Napoleon's last hundred days, and Macbeth's last night. | Palace floating over the restored world. Black sky, gold windows. Black, burning gold, crimson. A crown the size of a city |

| # | Enemies | Mid boss | End boss, and what is special | What the level demands | Heroes |
|---|---|---|---|---|---|
| 30 | Peace guard, watching eye (floats), street judge, kneeling citizen turned to glass | **The Registrar**, 180, a hundred seals on chains | **The Peacekeeper**, 420. White porcelain giant, four arms, no mouth. Strips buffs `[N2]` | Raw strength without buffs | New: a woman of the resistance, debuffer |
| 31 | Jailer, chained brute, drowned guard, prison hound | **The Quartermaster of Chains**, 190 | **The Warder**, 400. Keys for ribs, a cage as his chest with a hero inside. His chains punish the last one who hit him `[N5]`, Paralysis | Take turns, spread the hits | New: the prisoner without a name |
| 32 | Endless ranks: spear, shield, archer, war elephant | **The War Elephant**, 240 | **The Immortal General**, 380. Bronze mask, two hundred arrows in his back. Five waves, more come at half health `[N1]` | Hold the line: tank and healer | Dorrin Holt, Orsk |
| 33 | White rose knight, red rose knight, field gun, war priest | **The Standard**, 190, a knight who is only banner and armor | **Sir Aurel, the White Rose**, 340. White plate overgrown with thorns, lance as long as a ship's mast. Bleeding that never stops, damage grows with every wound `[OK]` | Cleanse, or be faster | **Kaeda Voss, second form** |
| 34 | Frozen soldier who breaks loose, arrow spirit, hour knight, amber beast | **The Second Hand**, 200, a blade that circles | **The Stopped Hour**, 460. Knight in a ring of swords that turns backwards. Orbs without a pause, Paralysis `[OK]` | Halden's items, quick stuns of our own | Halden Rook, second form |
| 35 | Marshals: Gorvane, Saint Maelis, the First Voice, the Empty Armor, one in each wave | **The Colossus**, black and gold | **Emperor Cassian**, 440. Black crown armor, six swords of light, a cape of banners. Strips `[N2]`, then two waves `[OK]` | The hardest fight so far | New: Cassian as he was, marshal |

**Turn.** Beaten, he looks at his sister. "Then nobody will ever take it from me." He steps into Infinity.

### Arc 7: Infinity (chapters 36 to 40)
Inside the weapon there is no time. You walk back through the war to the day it broke.

| # | World, element | Story in one sentence | Stands on, what we change | Look: place, light, three colors, landmark |
|---|---|---|---|---|
| 36 | **The Golden Age**, light | This is what the world was before anyone wanted to own it. | Atlantis on the last day before its fall. | Flying cities over a summer sea. Clear morning. Sky blue, white, leaf green. Seven cities in the sky, joined by bridges of light |
| 37 | **The Hundred Years**, dark | Every battle of the war at once, on one field, with no front. | The Hundred Years' War. | A field made of all battlefields. Ash rain. Iron grey, ash, one color only: flag red. A mountain of broken weapons, castles stuck in it |
| 38 | **The Bargain**, fire | Three builders asked for power without end, and something inside the light said yes. | Faust. | Inside of the machine. White fire, black gears. White hot, black iron, violet. Three empty chairs around a burning heart |
| 39 | **The Day It Broke**, all elements | Three armies march, and this time you stand in the middle. | Armageddon and August 1914. | White plain, a tower of light, the sky cracks. White, storm blue, blood red. The tower of Infinity, with the sky breaking like glass above it |
| 40 | **Infinity**, all elements | He holds all of it, and it is not enough. | The fall of the rebel angel, and Alexander, who wept because there was nothing left to conquer. | Black without end, one white light. Black, white, violet. All forty worlds circle around one man. A closed ring of worlds |

| # | Enemies | Mid boss | End boss, and what is special | What the level demands | Heroes |
|---|---|---|---|---|---|
| 36 | Marble guardian, water servant, glass bird, sun lion | **The Bridge Guardian**, 200 | **The Shield of the World**, 440. White stone giant with a garden on its back, still doing its duty. Drains the gauge `[N4]` | Win against something that is not evil | New: a hero from before the war |
| 37 | Soldiers of all three powers, all ages, dead and alive | **The Last Standard Bearer**, 180 | **War**, 500. A body of ten thousand suits of armor from three armies. Calls soldiers `[N1]` | Area damage without end | Veska Morrow, second form |
| 38 | Living gear, white flame, shadow of a builder, chain of light | **The First Spark**, 200 | **The Three Builders**, 420. Three bodies grown into one machine. Resists one element after the other `[OK]`, strips `[N2]` | A team of several elements | Maren Sol, second form |
| 39 | The three armies, alive, at full strength | **The Fire Giant**, 300, the Empire's last weapon | **Emperor and First Voice**, 320 each, alive, side by side. Must fall together `[N3]` | Everything, against two | Oriel Dawnmere, second form |
| 40 | Echoes of the Victors | none | **Cassian, the Infinite**, 500. Three waves: the man, the emperor, the light. Only physical damage counts, then only magic, then only while Broken `[OK]` | The exam of the whole game | All ten |

**The end.** Cassian falls. Infinity lies in front of you, whole. You break it once more, on purpose: every hero takes one piece, and no hand holds them all. The world stays together. Then your portal opens by itself. On the other side stands an army with a crown and a sword on its banner, from a world where Infinity never broke. "Which of you stole our light?"

## 3. What ships when

**At the test-market launch (phase 11): chapters 1 to 3.** That is what the config, the balance and the spec have.
**At the worldwide launch (phase 12): chapters 1 to 5,** a whole arc with an end. The game we learn from had its first part complete, ending included, on the day it came out.

| When | What |
|---|---|
| Test market | Chapters 1 to 3, Normal and Hard: 60 stages |
| Worldwide, day 1 | Chapters 4 and 5: 100 stages, arc 1 complete |
| Then every 8 weeks | One chapter, 10 Normal and 10 Hard. That is 6 to 7 a year; the reference came to about 5 a year |
| End of year 1 | Chapter 11, the end of the Empire arc |
| About year 5½ | Chapter 40 |

**One chapter carries eight weeks:**

| Weeks | What runs | Made from |
|---|---|---|
| 1 and 2 | The chapter opens with a story event: every story stage, old ones too, drops the event's currency; shop open 7 days longer. Banner of the hero of the chapter. Hard opens on day 4 | Collection event, exists |
| 3 and 4 | The end boss comes as co-op boss, once with weak and once with full strength. Second banner | Giant Boss or raid row; same figure |
| 5 and 6 | Unit event: the mid boss, one free hero | Unit event, exists |
| 7 and 8 | "Another hour": three very hard stages in the same world, at another time of day. Rerun banner. The next world appears on the map as a silhouette | Same art, new light |

This keeps the promise of the spec, one hero and one event every 14 days.

**Levels.** Chapters 1 to 3 as today (1 to 60). Chapter 4: 60 to 65. Chapter 5: 65 to 70. Chapters 6 to 10: 70 to 80. Chapters 11 to 20: 80 to 90. From 21 on the level stays at 90 and the fights get harder through mechanics, so that new players can catch up. Hard always asks 10 to 30 more, up to 90. A new level above 90 is a decision for later.

**Awakening and other gates** stay as they are: chapters 1 and 2 in `unlocks`.

**From chapter 41 on.** The pattern never runs out: worlds in which Infinity did not break. Each arc is one such world with its own empire, church or city, 5 or 6 chapters, one new enemy family, one traitor or ally, one turn. Skeletons still in the drawer: the fall of the Aztec and Inca empires from their side, the Thirty Years' War, the Golden Horde, the Iliad from inside the walls, the Song of Roland, the Nibelungs, the race to the Pole, the voyage of Odysseus, 1989 and a wall.

## 4. Chapters 1 to 3 in full

**Nothing changes in ids, levels, energy, waves, goals, rewards or unlocks.** Only names, pictures and lines change. Enemy waves stay as in `config/stages.json`: first stage one wave, second two, then three with the knight at the end; stage 10 ends with the boss.

### Who the enemies become

| Id in config (stays) | Today | Becomes | Note |
|---|---|---|---|
| `en_ember_hound` | Ember Hound | **War Hound** | Dog in crimson plate, burning collar |
| `en_slag_crab` | Slag Crab | **Siege Shield** | Soldier behind a red-hot tower shield. Race beast to human |
| `en_cinder_moth` | Cinder Moth | **Burned Mage** | Floating ghost of a mage, robe still burning |
| `en_furnace_knight` | Furnace Knight | **Crimson Knight** | Imperial heavy plate, glowing seams. Race demon to human |
| `en_bell_warden` | Bell Warden | **Gorvane the Gatebreaker** | End boss of chapter 1. The word bell disappears from the whole game |
| `en_tide_hound` | Tide Hound | **Drowned Hound** | Bones and weed |
| `en_brine_crab` | Brine Crab | **Reef Shield** | Crusader grown into his shield by coral. Race human |
| `en_mist_moth` | Mist Moth | **Veiled Ghost** | Drowned nun, floats, veil without a face |
| `en_drowned_knight` | Drowned Knight | **Drowned Crusader** | |
| `en_tide_cantor` | Tide Cantor | **Saint Maelis** | Race stays spirit. Movement melee to float; two new skills |
| `en_moss_hound` | Moss Hound | **Bark Wolf** | |
| `en_boulder_crab` | Boulder Crab | **Root Guard** | Castle guard, roots through the armor. Race human |
| `en_spore_moth` | Spore Moth | **Wood Witch** | Floats, hair of branches |
| `en_root_knight` | Root Knight | **Briar Knight** | |
| `en_root_regent` | Root Regent | **Harrec, the Rooted King** | One new skill: bark |
| `en_dawn_hound`, `en_dusk_hound` | | White Hound, Black Hound | Fit chapters 4 and 5 |
| `fire_giant_advanced` | Fire Giant | stays | The Empire's living siege engine. Comes back in chapter 39 |
| `dawn_herald` | Dawn Herald | stays | A god that Infinity tore out of its world. Explained in arc 5 |
| `hollow_mountain` | Hollow Mountain | stays | The same |

Four new skill rows: Maelis heals herself, Maelis freezes, Harrec's bark (copy of `en_hollow_mountain_crust`), and a slam of the ram for Gorvane in place of `sweep`. Then the balance tool has to tune three bosses again. A changed race counts for bonuses against a race; the tool must look at those too.
Later, not for launch: one archer per chapter (`movement: ranged` exists, no enemy uses it).

### Chapter 1: The Burning Gate

Backdrops: **A** siege camp before the wall · **B** the broken gate and the street of ash · **C** citadel square under a sky of sparks.

| Id | Was | Becomes | Place | What is special | The line |
|---|---|---|---|---|---|
| s1_1 | Cold Ashes | **The Siege Camp** | A | One wave: hound, shield, mage | Smoke over Karrow, years after the last house should have burned down. |
| s1_2 | Embers on the Road | **The Red Road** | A | Two waves of the same | Keep off the paving. The war hounds hear boots on stone. |
| s1_3 | The Slag Yard | **Under the Wall** | A | Crimson Knight at the end | Forty days of ladders lie at the foot of this wall. |
| s1_4 | Hounds at the Gate | **The Broken Gate** | B | Crimson Knight at the end | Dorrin was sergeant of this gate, and he wants to go first. |
| s1_5 | A Broken Bellows | **The Captain of the Breach** | B | Mid boss: Crimson Knight with the captain's crest | Gorvane promised him a house in the city if the breach held. |
| s1_6 | The Quiet Anvils | **Street of Ash** | B | Crimson Knight at the end | Every door stands open, because the families had time to leave. |
| s1_7 | Smoke over the Mill | **The Burning Market** | B | Crimson Knight at the end | "Two sacks each, and be back in line before the fire." |
| s1_8 | The Knight of Cinders | **The Last Barricade** | C | Crimson Knight at the end | Carts, doors and a mill wheel, nailed together by the Free Cities. |
| s1_9 | Under the Great Bell | **The Citadel Stairs** | C | Crimson Knight at the end | The guard on these stairs still salutes Kaeda before he draws. |
| s1_10 | The Bell Warden | **Gorvane the Gatebreaker** | C | End boss | "I won this night. I will win it forever." |

### Chapter 2: The Drowned Crusade

Backdrops: **A** road on the sea floor between two walls of water · **B** wrecks and tents under green light · **C** the tilted cathedral, half flooded.

| Id | Was | Becomes | Place | What is special | The line |
|---|---|---|---|---|---|
| s2_1 | Wet Stones | **The Road Through the Sea** | A | Drowned Crusader at the end | Saint Maelis promised that the sea would open, and it did. |
| s2_2 | The Mist Ferry | **Walls of Water** | A | Drowned Crusader at the end | Fish swim past at eye level and do not look in. |
| s2_3 | Lanterns in the Reeds | **The Drowned Vanguard** | A | Drowned Crusader at the end | Ten thousand went ahead to look for the far shore. |
| s2_4 | A Song without Singers | **Camp of the Faithful** | B | Drowned Crusader at the end | Wet tents, cold kettles, and a list of who prays when. |
| s2_5 | The Sunken Market | **The Anchor Knight** | B | Mid boss: Crusader with anchor and chain | He held the ropes when the water came. |
| s2_6 | Crabs on the Stair | **Graveyard of Ships** | B | Drowned Crusader at the end | Thirty warships of the Empire, sent to stop the crusade. |
| s2_7 | The Long Low Tide | **The Tide Line** | B | Drowned Crusader at the end | Oriel crawled out of the sea here, without her shoes. |
| s2_8 | The Knight of the Deep | **The Leaning Cathedral** | C | Drowned Crusader at the end | They dragged their church along, stone by stone, on wooden sleds. |
| s2_9 | The Flooded Nave | **The Flooded Nave** (stays) | C | Drowned Crusader at the end | The hymn books are mush, and they turn the pages anyway. |
| s2_10 | The Tide Cantor | **Saint Maelis** | C | End boss | "Do not tell them. They believe in me." |

### Chapter 3: The Walking Wood

Backdrops: **A** battlefield overgrown by forest · **B** castle walls in the grip of roots · **C** throne hall with the red tree.

| Id | Was | Becomes | Place | What is special | The line |
|---|---|---|---|---|---|
| s3_1 | Moss on the Milestones | **The King's Road** | A | Briar Knight at the end | Harrec murdered his king on this road and took the crown. |
| s3_2 | The Spore Lights | **The Witches' Clearing** | A | Briar Knight at the end | Witches swore to Harrec: he would not fall until the forest came. |
| s3_3 | A Wall of Thorns | **The Thorn Line** | A | Briar Knight at the end | Cut the thorns low. The armies before us cut too high. |
| s3_4 | The Hollow Orchard | **The Hanging Wood** | B | Briar Knight at the end | The branches lift the armor a little higher every year. |
| s3_5 | Boulders that Breathe | **The Antler Knight** | B | Mid boss: Briar Knight with antlers | The dead king's friend, who asked where Harrec was that night. |
| s3_6 | The Green Stair | **The Eaten Wall** | B | Briar Knight at the end | When the trees came, Harrec went down and opened the gate. |
| s3_7 | Where the Birds Stopped | **The Red Court** | B | Briar Knight at the end | "His Majesty is resting. Wipe the leaves off your boots." |
| s3_8 | The Knight of Briars | **The Guard Without Blood** | C | Briar Knight at the end | Sap runs out of the armor when you cut it. |
| s3_9 | The Heartwood Door | **The Door of Roots** | C | Briar Knight at the end | Somebody has cut a way through here, with a good blade. |
| s3_10 | The Root Regent | **Harrec, the Rooted King** | C | End boss | "Another soldier came for my piece. He only took half." |

**Hard** plays the same places an hour later: chapter 1 before a black dawn, chapter 2 with the walls of water falling, chapter 3 by night with glowing leaves. Same three pictures, other light.

**The rest that still speaks of the old theme:** Warding Bell (three items) becomes Warding Seal, Bell Market becomes War Market. The eight small events (rope, choir, forge, root, market, ferry, tinker, kite) keep their ids and get war names: Siege Ropes, The Last Choir, The War Forge, The Root Front, The War Market, The Black Ferry, The Engineers, The War Banners. The introduction fight with four strong heroes is the day it broke: three armies, the white tower, a giant in the middle, then the flash. The world map shows broken pieces of land in the dark; a finished chapter docks onto the whole land and gets its light back.

## 5. What one chapter costs in art

| Piece | New | Reused |
|---|---|---|
| Painted backdrops | 3 | Hard, "another hour" and the co-op arena: the same three with other light, fire, rain or fog on top |
| Enemies | 4 figures, 1 of them the elite | From arc 2 on, 2 new and 2 repainted ones of the arc's family. All figures of one kind (hound, shield, floating mage, knight, rider, archer) share the same poses, so a new costume needs no new movements |
| Mid boss | 1 | Chapters 1 to 3: the elite with another helmet and weapon. Later about every second one is a larger elite; it is also the boss of the unit event |
| End boss | 1, painted, moves in parts (R66) | Story, Hard, co-op, weekly raid later, boss rush in chapter 35 |
| Effects | 1 new: the big attack | Hits, slashes and glow by element exist once for the game |
| Large picture | 1: the world with its boss | Loading, map, event banner, store |
| Text | At most 60 lines, 10 stage names, 10 lines | |
| Music | None at first. One theme per arc, one per arc boss | |

**Sum for one chapter from chapter 4 on:** 3 backdrops, 2 to 4 enemy figures, 1 mid boss, 1 end boss, 1 effect, 1 large picture. **Launch with 3 chapters:** 9 backdrops, 12 enemy figures from 4 bodies, 3 elites with a new head, 3 end bosses. That fits the 10 backgrounds, 18 enemies and 3 story bosses of the spec. **All 40:** about 120 backdrops, 120 enemy figures from about 20 bodies, 40 end bosses.

**What a chapter must not save on:** the landmark and the end boss. Those two make the world.

## 6. The ten heroes

| Hero | Side | The past | In battle |
|---|---|---|---|
| **Kaeda Voss** | Empire | She opened eleven cities for the Empire. Her brother signed every order. | "One swing. That is all I need." |
| **Maren Sol** | Free Cities | Her father built Infinity, and she held the plans. | "I know what this power costs." |
| **Veska Morrow** | Church, deserter | She was the Church's executioner until her own sister was on the list. | "Take my blood. I take your head." |
| **Rusk Aldergrave** | Empire, by force | The Empire bought him for the arena and then chained him to the front of every siege. | "No wall has ever held me." |
| **Oriel Dawnmere** | Church | She followed Saint Maelis into the sea and was the only one who came out. | "Nobody dies today." |
| **Dorrin Holt** | Free Cities | He held the gate of Karrow for forty days. On the forty-first it was opened from inside. | "Get behind me." |
| **Pell Quickwick** | Free Cities, wanted by all | He sold forbidden seals to every army and saw what they did with them. | "You are already marked." |
| **Garrick Tolm** | None, raider of the north | His whole fleet froze in the Legion's last winter. He walked home alone. | "Now you bleed." |
| **Halden Rook** | Church, commander | He gave the signal to march on Infinity and lost sixty thousand men in one heartbeat. | "On my mark." |
| **Sable Wick** | None, hunted by the Church | The Church burned her town for heresy. She came back for the judges. | "Burn me again. Try." |

Dorrin and Kaeda stood on two sides of the same gate. That is the first scene in which the team nearly breaks, and it needs no explanation.

## 7. Rules for text

1. A chapter has three groups of stages: 1 to 3, 4 to 7, 8 to 10. At most two scenes in each group, 6 to 10 lines in each. So at most 60 lines a chapter.
2. Every scene can be skipped with one tap, and a setting skips all. Auto-advance never stops for a scene. Skipped scenes can be read later.
3. One line has at most 12 words. No line explains what the picture shows.
4. Every scene has one point: a threat, a loss, a decision or a betrayal. If it has none, it goes.
5. The boss speaks once before the fight, one or two lines, and once when he falls.
6. No jokes in the main story. No speeches about good and evil. No prophecy. Nobody is chosen.
7. New words the player must learn, in the whole game: Infinity, Fragment, Victor, Warden.
8. The three powers are invented. No real people, faith or nation as a villain, no cross, crescent, star or eagle on a banner. Mass killing is never a backdrop.
9. No bells.

**How it sounds.** Scene before stage 1-4, eight lines:

> **Dorrin:** I know this gate.
> **Kaeda:** So do I.
> **Dorrin:** You were on the other side of it.
> **Kaeda:** I was the first one through.
> **Dorrin:** Four hundred of mine stood here.
> **Kaeda:** I know. I counted them.
> **Dorrin:** When this is over, you and I will talk.
> **Kaeda:** When this is over. Move.

## 8. The test

- **Twenty seconds:** three sides want the same power, they built it, it broke the world, now every winner is a tyrant in his own piece, and your best ally wants it all.
- **Struck out while writing:** shards, relics, the balance of light and dark, a prophecy, an old mentor, funny side figures, a puzzle about who lit the weapon, any world whose point was a clever twist.
- **Neighbours:** no two chapters in a row share their place, their light and their main color. The closest pairs are 7 and 25 (both ice) and 6 and 30 (both white cities). They lie 18 and 24 chapters apart.
- **Can the fight do it:** 20 of the 40 end bosses work with config alone, among them all of chapters 1 to 8. The other 20 need something: two of them only planned tickets (17, 26), 18 one of N1 to N5. N1 to N5 each have a simpler version that works today. Two bosses in one wave (10, 14, 39): the config accepts it, but nobody has looked at it on the battle screen.
