# The seventh build, 2 January 2027: fifteen minutes from a fresh install

Build `a6c67350` (robot run 53294181442), 1080x2400. Times are of the whole play. The robot reports GREEN: 24 min 44 s of play with sound, no fault in the log.

**Nowhere stuck in 15 min 40 s.** Home after 6 min 9 s, then 1-4 to 1-9 with Auto at 1x, with the story read, a weapon enhanced and the missions claimed. All fights won. No exception in the app's log. Gold and crystals agree with the pages each time. 

- Films with sound: [first tap to Home](film-1-first-tap-to-home.mp4), [Home to 1-9](film-2-home-to-1-9.mp4), [the giant: two defeats and the victory](film-3-the-giant-defeat-and-victory.mp4).
- [The walk as a list](walk.md): every tap, with page, what came and how long until the next one. [All taps](taps.txt), [the robot's report](report.txt).

**The pale flash is gone.** A search through the whole film finds none; the same search found all six in the build before.

**May the person play this build? Yes.** It runs, nothing blocks, nothing flashes. What would annoy them most: from 1-3 to 1-9 it is the same fight seven times; and when they swipe by hand, an Arts now and then does not come although its painting was there.

## What a player stumbles over, worst first

1. **From 1-3 to 1-9 it is one and the same fight, seven times.** [1-4 to 1-9, 3.7 to 4 s after "Battle"](01-1-4-to-1-9-one-and-the-same-fight.jpg): the same mage, hound and shield in the same places, the same ruin behind them. Then the same three in another order, then the Crimson Knight. 1-7 and 1-8 look the same down to the numbers. In `config/stages.json` the enemies of 1-3 to 1-9 differ only in their level, and the hard ones too; chapters 2 and 3 are made the same way. The page before the fight promises a burning street, a market, a citadel, and the fight is always in the ruin. Without the story, 1-5 and 1-7 to 1-9 have nothing that is new.
2. **Kaeda speaks from behind a shield** in the stories of 1-4 and 1-6. Dorrin's shield hides all of her but the head, also while she speaks ([picture](02-kaeda-behind-the-shield.jpg)).
3. Small: the card "Enhance equipment: You have what the first one costs" leads to a page with two weapons in a sky and no word about what to do ([picture](03-enhance-page-without-a-word.jpg)). "Choose what you want to enhance" would be enough.

Known and already in repair, seen again: one empty picture after a cut-in at 1x, three times (45.4, 437.2, 476.0). After the other cut-ins that my search pointed at, all were there at once; I looked at each of them.

4. Small: in "Now open for you" the giant bosses have a pair of boots for their sign.

## From the defeat to the victory

Very good, and nothing to change ([pictures](05-the-way-from-defeat-to-victory.jpg)). By hand and without Auto the giant of 1-10 beat me twice at level 5 to 6. The page of the defeat says that there are books left and leads to them. One button shares them among the team, 5 to 11. "Continue" then says "Win books: The Practice Yard I", after that "Your books help first", 11 to 15, and only then 1-10 again. With Auto the giant falls in 1:07. From the second defeat to the victory: three minutes of play, and never a question what to do.

## Better than in the build before

- The equipment page fills the tall phone: figures large and low, with the values under them.
- The weapon list has its free places down the page, and no large sky with a foreign banner in it.

## Taps

**"Continue" 20 times at 20 different moments, also while Home slides: none lost.** 13 double taps on Continue, Quests, Missions, Town and Gifts: the second tap did nothing wrong.

**A swiped Arts can be lost without a word.** In the fight with the giant (1-10, 1x, Auto off) 11 of 12 swipes of a ready Arts came. The twelfth did not, and the player has seen its painting ([pictures](04-arts-erased-by-a-tap.jpg)):

| Time | What happened |
|---|---|
| 1142.60, 1142.70 | Pell and Sable are swiped, both are ready |
| 1143.1 | Sable's painting "Bitter Brew" comes. Her Arts waits until Pell has struck |
| 1143.93 | A tap on Sable's card, for her skill. Her skill comes |
| 1144 to 1147 | Pell's Arts is over, and Sable does nothing. Her sign "Arts" is still lit, no shake of the card, no word |
| 1147.07 | Swiped again: the painting comes a second time, and now her Arts too |

The cause is in `Hands.Wish`: "The newest one counts: whoever taps again has changed his mind." That was right when an Arts went out at once. Now Arts wait for each other (`IsItsTurn`), after their painting, for up to some seconds. Whoever swipes all and goes on tapping cards, as one does in this kind of game, erases those that wait. The card does not even shake, for old and new wish have the same place. A way out: a tap for a skill never erases an Arts that has been called; the Arts goes first.

The same fight at 2x, Auto off: **15 of 15 came**, each within 0.5 to 1.8 s, though the same taps went on. At 2x the wait is short, so a tap rarely falls into it. No pale flash and no empty picture after a cut-in in this fight.

**Not done:** double taps on Gifts with a longer gap, on Summon and on Shop. My row did not close the gifts and ended there.
