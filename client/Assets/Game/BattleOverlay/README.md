# BattleOverlay: controls and all that lies over a fight

It gives inputs to `Fight` and shows its state and events. Nothing here decides anything: `OverlayTests.TheFightIsTheSameWithAndWithoutIt` plays
a whole fight with taps, texts, cut-ins and another speed, and compares every tick with the sim alone.

- `Logic/`: plain C#. `Overlay` says for each picture what is where, on a `Sheet` of `Group`s and `Mark`s. `Pages` fills the three pages.
- `Resources/BattleOverlay/*.layout.json`: the places. They are those of the table "The fight" in `docs/REFERENCE_TOUR.md`; `ScreenshotTests.Battle` compares.
- `SheetCanvas`, `Touchpad`, `OverlayScreen`: the thin part that needs Unity.

| What | Where |
|---|---|
| How far, how fast, how long a finger does what | `Gestures`: the constants at the top |
| What a finger means, what is refused, what waits for a busy unit | `Hands` |
| Which item, skill or Arts could be used now | `Readiness`, a mirror of the sim's own check, for the screen only. `GestureTests.TheSimAgrees` holds them together |
| What works on a unit: which sign, its number and what is left | `Signs`. `KindOf` says which kind has which sign, the enum `SignKind` says the order |
| What an effect says in words | `EffectWords`, for `FightWords`. Its parts: `strings/text/battle.en.json` |
| Eight numbers, one for each hit, digit by digit, in a column over their target | `Numbers` |
| Gold and red balls: the way of one (`BallWay`, only arithmetic), how many, where they end | `Balls` |
| Green words over our heads | `Gifts`. What is good for somebody: `Signs.Helps` |
| The burst over all four cards, the rays and rings of a victory | `CardBurst`, `VictoryLight` |
| Who gives way to whom over the field | `Board`, `Berth`, and the order in `Overlay.Draw` |
| What the server gave, falling and counted at the top | `LootPanel`, `Overlay.Give` |
| The Arts Chain: how many Arts hang together, and what that gives | `ChainPanel` |
| Rules and marks of a boss | `BossFacts`, from the config: its Break rules, its element, and `OwnHealthUnder` in its Auto rules |
| From the last blow to the results | `EndFlow` |
| The speed from fight to fight, also after the app was closed | `SavedSpeed`: `battle-speed.txt` in the app's own folder on the phone. Alone only |
| What Auto turns on again | `Overlay.SendAuto`: each unit as the player set it up, or all of it when he has all five off |

## Rules

- `Overlay.Draw` leaves nothing behind for the garbage collector (`OverlayTests.DrawingMakesNoGarbage`). Words that change go through `Mark.Say`, which writes into letters that are there already. No LINQ and no strings there.
- A fight can tick before the first `Overlay.Fit`: one of the server waits for no opening. What `Read` writes to is made in the constructor and outlives a turned glass; only what is drawn is made in `Fit`.
- A `Mark` changes only when its value does. So Unity puts a canvas together anew only for what moved, and each layer (`Sheet.NextLayer`) is a canvas of its own.
- Whatever flashes asks `Fight.Flashes` first (`BigWord`, the light when all are healed). If it says no, the word comes without light. The black before LAST BATTLE and the dark on the way go through `Fight.Gate` too (`Covers`): draw what it let through.
- The emblem of a ready card (`CardPanel.Blaze`) burns as long as the player waits, so it is no flash and asks nobody: no place gets brighter twice in a second, and with
  "Less flashes" it stands still (`OverlayTests.TheBlazeNeverFlashes`). Make it quicker, and it has to ask `Fight.Flashes` too.
- **A swipe** (`Gestures`, T-258) counts at 64 units of height and not when the finger lifts. It may begin aslant, sink first, go slowly or come from a mouse. In the same picture the card jumps and flares (`CardPanel.Answer`) and `Hands.Called`
  tells the field. Who rests until the text opens is reading; a clear pull up closes the text and counts as a swipe, for a hand with a mouse rests first. In a fight together an ordered Arts that has not begun after `Hands.ComesWithin` is taken back (`Dropped`), for the server can refuse it and nobody says so. An Arts waits for a busy hero however long it takes, so no swipe is lost; only while a cut-in holds the clock is its order kept back, so that it can be raised.
- **The Arts gauge** is the frame of the card (`GaugeFrame`, `CardTests.TheGaugeHasThreeStates`): metal grows from the middle of the foot round both sides, then gold over it. When the first, second or third level of the Arts can be paid the frame has the form of that one, with its own light (gold breathes, embers run up, crystals twinkle)
  and its word on its own plate, and the next one grows over it. Light on the frame only changes how solid it is, so the canvas is not built anew and no place gets brighter twice in a second (`TheFrameNeverFlashes`). The flare of the moment when a level is full asks `Fight.Flashes`.
- **Pictures** (`pictures.json`): the name, size and safe area of each picture that belongs to these controls. A file with the same name and size takes the place of ours without a change in code. Ours are stand-ins (R112), made by `Preview~/cards.mjs` and `Preview~/pictures.mjs`: do not run those over the files of an artist.
  A new hero needs `card_<id>` and his point under `heroes` there; a new thing to wear needs `item_<id>` and `item_<id>_cut` (`CardTests.EveryItemHasItsPicture`), a worn or polished one shares it. On phones the faces, things and large frames are packed (`UiKit/Editor/LookPictures.cs`), 2 to 3 MB and not 20. The small pieces of the gauge (`GaugeFrame.Pieces`) stay unpacked, because `KitArt.Together` copies them into one sheet, so that they are drawn in one go. That sheet came from no file, so Android may take it away for good while the app is in the background: `OneSheet` keeps its pixels, and `OverlayScreen` sends them again after each return and at each new fight. An artist changes nothing for that. Faces are cut from portraits with sides of 512, so on a large phone an artist's own is sharper.
- **Who gives way** (`Board`, `LabelTests.NothingCoversANumber`). Nothing with a word or a number over the field has a place of its own choice. In each picture they ask in this order, and each gets the nearest free place to the one it wants:
  what stands still (buttons, ring, boss strip and rules, way, loot, LAST BATTLE), names of enemies, the Arts Chain, sums of Arts and critical hits, names of items, all other numbers, and last the green words. Of the same weight the newest number goes first. What stands stays (`Berth`), and who finds
  no place near by is not shown. A hero has one name of an item at a time, the newest. Of our own health only what is worth a fiftieth of it has a number (`Numbers.Counts`): the card says the rest. **Why a name does not always stand right over its hero:** sums of Arts and critical hits come first, for they are gone after a second, and a new name also leaves faces free. Whoever fights right before a
  giant, as the heroes of T-134 do, has both over his head. So his name goes to the nearest free place, at most 210 aside and 70 up (beside him or under his feet before it goes further up, also in a leap), and goes back when its own has been free for 10 ticks. Before that it comes up to 8 nearer to the head, where the name of an enemy hangs only a little into its place (`Board.IntoGap`), and keeps that step as long as it is free: it never trembles (`HungTests.ANameDoesNotTremble`). `HungTests.ItHangsWhereSheIsSeen` looks at all four heroes: where the place is free, most names stand right over the head, and never any over somebody else. A new one leaves faces and numbers that are being read free if it can. Move no single label by hand: change what it wants, its reach or its weight. Something new over the field takes its place in `StandStill`, or gets a `Berth`.
- **The name of a drawn enemy** also leaves a face that comes under it, for whoever strikes him stands there: beside the face, not over the head either (there stand our own numbers), else under his feet, else it stays (`EnemyTag.LeavesFaces`, `PlaceTests.StripOfAnEnemy`). In the arena the enemies are heroes, and their names stay where they stand. While he holds a weapon over his head his name hangs over that, and comes down by degrees after the blow (`EnemyTag.RaisedOver`, `EnemyLabelTests`).
- **Loot** (`LootPanel`, `LootTests`). The server rolls when a fight is won, never before (`server/Game.Server/Battles/README.md`), so during the fight there is nothing to count. `Results/QuickAnswer` tells it the victory right after the last blow; what it answers falls from the last enemy.
  No answer in time, a defeat, or one of many fights by themselves: nothing is shown, and the pages say it. The same in rooms, raids and the Arena, whose ends go other ways. A copy that the game sells for the player is no chest: its gold is in the gold. `Give` before a victory is not heard.
- **The Arts Chain** (`ChainPanel`, `ChainTests`). The number is how many Arts hang together: one more than the links of the sim, because the first Arts is no link. It comes with the first blow of the Arts, for whoever only
  helps when his help comes. A slower Arts that a later one has overtaken is not shown any more. The row has one link for each step of the bonus (five at most, then in proportion), gold with the gem of the element of whoever added it, dull iron before. When all are gold it says MAX behind the name, gets the thick frame of the kit and begins to glow; from there on only the number and the light go on.
  It stands as long as another Arts still joins, by the rule of the sim (`ArtsChainTicks`), and the bar along its lower edge, with a clock at its end, runs out with that time. Then it breaks: all gold is gray in one picture, the middle link is in two, and "Chain broken" stands where the bonus was. A blow that comes later than that stands 1.2 seconds. That time is counted in ticks, so it also runs on under a cut-in, which stops no fight that is played together.
  Its frame is the kit's `panel-panel`, at MAX `popup-raised`: the metal of the Menu button, on whose line it stands, with crystals at both ends that no button has. Links, embers and light are drawn by `Preview~/pictures.mjs`, which cuts the crystals out of our own backdrop.
  Its place is between the buttons at the top and over the ring of the next blow, with air between them; a head with its bar that comes there sends it to the next free place until the next link. Numbers and names of items stay off it (`Chain.Taken`), and always off the ring of the next blow, with a chain or without one.
  While a cut-in hides its place (`LightGate.Hides`) it waits, and strikes when that goes. Its plate asks `Fight.Flashes.AskHere`; without a yes the words come alone, and the next link asks again. Ticks that nobody saw after a lost line (`Fight.Skipped`) are counted, and what stood there goes.
  To look at it: `CHAIN_FILM=1 dotnet test client/Dotnet/Tests --filter Name~ChainFilm`, then pictures as JSON for `UiKit/Preview~/paint.js` in `client/Build/film/chain`. The place is also that of the loot counters. They come only after the last blow, and then the chain is gone.
- **Signs.** One sign for each kind of thing, however often it is there; the first five of `SignKind` are shown and "+n" counts the rest. The number: the level of a wound, the stage of the
  state, the layers of the resistance that has the most, else how many when there are two or more. The bar under a sign: what a barrier can still take, or the time of the state. No sign for what a unit
  has for the whole fight, but one for an ailment that stays until it is healed. What does nothing now has no sign and no line in the text of the card (`Signs.IsNews`, used by both): a cover behind a newer one,
  a bonus against enemies of whom none is there, a gauge that asks for health. Full health and a full gauge take no sign away. The bar of a barrier counts all that was there, also what waits, so it only falls until a new one comes.
- **What an item says is what the sim does** (`FightWordsTests.AllTheSchemaAllows`): each effect that the schemas allow is made as an item, played with and without, and the sentence is built a second time from what was different.
  A new word in `effects.schema.json` or `skills.schema.json` is played by itself, a new key is red until `Trial` or the test knows it. The words take the rules of the fight: in the Arena a heal is worth less.
- Of two bonuses of one kind in one ability that do not add up the later one takes the place of the other, also a weaker one (ruling R39). Where it always does, the first has no sentence (`EffectWords.Together`).
- The page of a text grows with its words (`Overlay.Open`), up to the cards. What has no room is counted: "and 3 more".
- **A new effect in the sim** needs a sign or a place in the list "over at once" (`OverlayTests.NoKindForgotten`), and a text (`FightWordsTests.EveryEffectSaysWhatItDoes`). The pictures of new signs: `Art/UiKit/Paint~/signs.py`.
- **Numbers** (T-221). Each hit on an enemy has one. Only when all eight are there (R59), or when there is no place for one more, a hit goes into the newest number at the same target, so nothing is lost. A new one takes the next free row of its column: up from our heads, down an enemy's body.
  Pushed away it looks along its column first and goes aside last. `Mark.Seen` says how many digits are there; the box is as wide as those, so the ones that stand do not move.
- **Balls** (`FeedTests`). Since T-264 small soft sparks in the color of the element, one for each tick, enemy and hero, and no gold balls any more (`ball_gold` and `ball_red` are not drawn). One for each `EtherDropped` of a hero whose card is here, a red one for `BossOrbFilled` of a giant. At most `Balls.Most` at once, then the gauge alone says it: never in the fights of the tests at 1x, and at 2x now and then, because the balls fly on a real clock (26 of 875 in the count of the review). All are made in `Fit`.
  They fly **under** all that can be read: over the field first, and from the strip of the boss on in a second set that is painted right over the ground of the strip. Light first and then the balls, in small pieces of the one sheet (`GaugeFrame.Pieces`) and two pictures: at most three goes of the graphics card for each set.
  They run on a real clock and go on under a cut-in, as the cards do; what the player stops stops them too. The edge of a card shines at most three times in a second however many arrive, and is so small that it asks nobody.
- **Green words** ask for a place last of all. The same for everybody is one word for the party ("All allies: Attack up"). One of them has his word on a short leash, 80 aside, and only where no other head is nearer. Rather none than one over a face or at somebody else: the signs on the card say it too. Healing has its green number and no word.
- **No clutter** (`FeedTests.NoMoreClutterThanBefore`): at most 5 words in a picture, and no more of our heroes covered than before T-221. So a small number has its sign (up, down) right before the digits and no word; "Weak" and "Resisted" are written only at great ones. What one of us loses or gets back is one running number. What an enemy loses leaves our bodies free where it can.
- **The big words** (`BigWord`, T-274) take 84 % of the glass across, in one line, and no more than 1180 on a tablet. VICTORY comes letter by letter within .6 s and leaves the same way, 2.3 s in all; LAST BATTLE strikes at once over a
  painted band and goes out in ten rays. Of a band only the first mark is counted by the gate, so what lies over it may only make it darker or be as small as its lines of gold. LAST BATTLE waits for a cut-in: both are red. Who could not read it for .9 s sees it again from the beginning.
- **The rays of a victory** go through the last gate of light with the big words (`Covers.LayRay` tells it where a turned ray lies). There is no white at a victory.
- To look at all of it: `FEED_FILM=1 dotnet test client/Dotnet/Tests --filter Name~FeedFilm`, then pictures as JSON for `UiKit/Preview~/paint.js` in `client/Build/film/feed`. The pictures `ball_` and `victory_`: `Preview~/feed.mjs`.
- A number goes by growing small, never under three quarters solid: under that its dark rim no longer holds it on a white effect (`OverlayTests.ANumberKeepsItsRimToTheEnd`).
- A new look needs nothing here: colors, letters and pictures come from the parts and tokens of `UiKit`.

## For others

- **Whoever writes kits, and a point for the sim:** something at once for the whole team with a question about oneself is asked anew for each of them, in the order of their places (`EffectFlow.Apply`, `Give`, `ConditionFlow.Comes`).
  "Heals all if you are under half" may lift the giver over half when it is his turn, and those behind him get nothing; an ailment for all "if you are free of ailments" the same. The sentence says "but if it lifts you over that, the allies after you get nothing". To
  ask once for all, the sim would have to answer before the first one gets it. That changes fights, so it is a ticket of its own (`FightWordsTests.AskedAnewForEach` finds the cases).
- **Continue for crystals** (whoever starts fights at the server): set `BattleOverlayFeature.AskToContinue`. It gets the fight and the id of the request, and says true when it is paid.
  Each defeat has one id, the same at every try: the server must take the crystals once for it and answer every later try with the same yes. False means "refused, nothing paid".
  **For the server ticket and the player bot:** the crystals are taken once per id, however often it is asked. The app keeps the id in memory only: when it
  closes, the id is lost, and nobody asks again for that defeat. So the server must know by itself, from the fight, that this one was paid.
  An exception means that nobody knows. After 10 seconds without an answer the player may try again, and a yes that comes later still counts.
  Until somebody sets it only the test fight offers to go on, for nothing.
- **For the painting of a `trueArts` or `superArts`** the three buttons, names, bars and numbers step back (`FeedTests.NamesAndNumbersStepBack`). A tap in their place still finds them.
- **Cut-ins** (`Impact`): `fight.Clock.Set(Hold.CutIn, true)`. The overlay stands still with the clock. What covers the field goes under `OverlayScreen.OverTheField`.
- **A fight of the server** (a source, BattleView/README.md): the cards are those of `FightOrder.Player`, there is no speed and no pause, and Auto shows what was tapped until the server has said it, for 3 seconds at most.
- **Rewards**: a fight of the server ends in `Results/` (`BattleOverlayFeature.Ended`). The results page here is for the test fight.
