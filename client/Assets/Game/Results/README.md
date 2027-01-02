# After the fight

From the last blow to the list of the stages. How a screen is made and tested: `Menu/README.md`. The fight itself: `BattleOverlay/README.md`.

1. `BattleOverlay` says every phase after the last blow (`BattleOverlayFeature.Ended`). `AfterTheFight` looks whether this is the fight that the server gave
   (`QuestFight.Now`). If so, the overlay opens no page of its own and leaves the scene. Its own page stays for the test fight.
2. `ResultKeeper` writes the end on the phone: the request with all taps and one request id, the team, the sums for the four tabs. A victory from the
   last blow on, a defeat when the results are due.
   A single victory is also told to the server at once (`QuickAnswer`), so that the fight can show the loot; `ResultPage` takes that very answer.
3. The menus ask `MenuPlaces.First` whenever they come up. As long as an end is kept, `ResultPage` comes before everything else and sends it.
4. It is forgotten when the player leaves the pages, with OK, Again or the back gesture. Who closes the app before that sees the same result once more. All that is won stands in it, and nothing on the pages is worked out by the app, but the sums of the units.

| What happens | What the player gets |
|---|---|
| No answer, or the answer is lost | Retry or Later, with the same request. The server gives the first answer again |
| He chose Later | Quests has the flag "Result" and leads back to it. So do Battle and an empty tank while that fight is still open at the server (`QuestFight.Result`): giving it up there would throw the win away |
| It takes too long | the server takes an end only for the time limit and ten minutes more, 20 minutes from the start of the fight (`FinishWithinMs`). The page says how much is left |
| `request_id_reused`: the phone does not send the request any more, as after its clock went back | nobody knows whether it arrived, so the same one goes out again. If the server himself refuses the id, once more under a new one: he goes by the token and gives nothing twice |
| The app was closed meanwhile | the same result after the next start, once |
| The server is in trouble | Send or Later. It comes back at the next start |
| `Differs`, `CannotCheck`, `battle_bad_log` | "Not counted", how much energy came back, and that an update helps |
| `battle_over`, `battle_too_late` | it says so. Nothing is asked again. Only such an answer ends a result, never a guess of the phone |

Again begins the same stage with the same team and the tick as it stands there, by the way of Prepare (`QuestFight.Start`). OK leads to the list, and to Home after a restart of the app. The back gesture does what Next and OK do.

## After a defeat

`LostFights` (Quests) keeps the last fight that was lost, in a small file for each player. As long as it is the newest defeat and not won, two things lead on, on the result, on Home ("Continue") and on Enhance:

1. **Books in the bag that raise somebody of that team by a level:** to Enhance for the weakest of them. The main button there opens "Books for the team", which deals out all of them so that the levels come out even (`TeamBooks`), and then leads back to the fight.
2. **No books, and the team is on average below the level of the stage:** to the Practice Yard (`d_xp`), the best one up to five levels above the team. Three times at most, and only with the energy for it.
   Who loses a yard itself is only led to a lower one, or nowhere.
   Then the fight again, and another defeat begins anew.

3. **Neither of them:** beside the reason stand two buttons, to Units and to Equip. They lead there and forget the defeat, Back leads to the list.

Nobody is held: Again, OK and Back do what they always did. Measured with the robot (`TheGlowingWayGetsPastTheFirstWall`): 1-10 is won within three tries by 40 of 40 new players, with the books alone by about two of three.
A defeat after the time limit of the battle (`timeLimitMs`) says "Time is up", also in a room (`RoomScreens/ResultPopUp`). There the last tick that the server told decides; a phone that was cut off at the end says "Defeat".

## The place and who won it (T-274)

Behind both pages lies the place of the stage (`WonGround`, the pictures `ground_*` from `Preview~/grounds.py`), dimmed, with a few sparks that rise. After a win stands on it who did the most damage, at least 45 % of the glass high and breathing;
after the first tap nothing makes anybody wait. The drops take the largest size that fits (`DropsPage.Sizes`), and the edge of a rare one breathes. `FilledPagesTests` paints the pages and holds that less than 40 % of each is flat and dark
(it was about 70 and 84 %). Waiting, between two fights and the sum of many stay on the quiet ground: there is no one place to show. Pictures and films: `docs/pictures/T-274/`. The hero ends behind one opaque plate (`Floor`) that holds the goals and the numbers: between single rows slivers of his coat and his fire showed (`HeEndsBehindOnePlate`, every painted hero). With more than two notes on a low glass the rows of the goals are lower, so that he is seen to his hips (`ManyNotesEndAboveNext`).

## The chests (T-223)

`ChestShow` is the whole sequence as plain numbers over time, `DropsPage` gives it the time and its words, `ChestCanvas` paints it in Unity into the part "Show" of the page, so a window lies over it. All pictures and ways are made once, and nothing
is made while it runs. Only a number or a word that is new goes through the page.

| From | What |
|---|---|
| .35 s | the chests fall .1 s apart, each .24 s, land flat, hop once |
| .18 s after the last landing | the common ones duck and open in a wave, each with a flash as large as its card |
| .19 s later | what is counted flies .05 s apart, .4 s each, in a bow to its counter at the foot. That lights up, stays lit until its last one is there, and counts; over it stands how much came |
| .95 s after the last common one, when all that is collected | the rare ones (`Drops.IsRare`: a hero, crystals, equipment with the most stars): the rest goes dark, the chest trembles, glows and opens with rays. A single rare thing stands large in the middle with its name for 1.05 s, and then goes back and knocks into its place |

- No chest opens later than before (`NothingWaitsLonger`), and OK, Again and Details work all the time. One tap above the foot, or a window, and everything is there at once.
- Every light goes through the `LightGate` of the fight (R85, `ChestLight`). `TheLightHolds` looks at the show with an eye that does not know the gate, `TheGateHoldsLightAtItsWorst` at light made up to get past it. Fewer flashes: no flash and no rays. Less shaking: nothing trembles, hops or swells.
- What a win brings beside the drops (`Drops.Beside`: for the first win of a stage and for its goals) has no chest and stands over "Total" in two groups of its own, "First win" and "Goals". Over them stands a line with the gold of copies that were sold (`Sold`). The first page counts it into "Gold earned". The robot read 2,500 there and 1,000
  here after 1-5: the purse had got 2,500, 1,000 from the chest and 1,500 for the first win. `GoldOfAWinTests` compares both pages with the purse at the real server, for a first and a second win.
- The goods of an event come from no list of drops. `Drops.OfEvents` finds them in what was received, for both pages and the one between two fights.
- The closed and the rare chest are made out of our own painted one: `Preview~/chests.py`. To look at the film: `CHEST_FILM=1 dotnet test client/Dotnet/Tests --filter Name~ChestFilm`, then `Preview~/film.mjs`.

## Many fights by themselves

What a run is: `Quests/README.md`. `ResultPage` sends the end as always. When its fight is one of many (`BetweenFights.cs`) it shows in one page what came in, counts the fight once
by its token, asks for the player anew, and then either begins the next fight after 4 seconds or leads to `SumPage`. One page begins at most one fight.

| It stops | When |
|---|---|
| a tap on Stop | on that page, or on the button over the fight (`StopSign`, `StopFeature`). The fight that runs is fought and counted |
| by itself | the number is reached, a defeat, no energy, a full box or something in the mail, a new rank, a new unlock, the last stage of the chapter, the next one not open, a unit gone, no line, a refusal, the free week over, another config, a fight that did not count or was left, the app was closed |

- No line: it is over at the first request without an answer. Retry sends the same one, and when that was a start, its fight is the last.
- Several reasons at once: the first of `ByItself.WhyStop` is said, but a fight that was not won always says so.
- As long as it goes on the glass stays bright (`ByItself.Awake`).
- The button over the fight is a screen of its own in the Battle scene, between speed and menu. The page of the pause lies over it, because it is opened later.

## Beside the recording

Seconds are those of the full tour; the recording and its frames are not in the repo. The preview is made as in `Quests/README.md`, `ResultPlaceTests` holds the places.

| Capture | Second | The same | Not the same, and why |
|---|---|---|---|
| `Results-one` | 253 to 255 | in the menu frame without tabs: title, stage, time, goals with a shield and their reward, the line below them in gold, gold and XP run up for 2 seconds, rank bar, Next. A tap ends the running up, the next one goes on | the gold line has no reward: our goals pay one by one. Gold, XP and rank are larger and follow the height of the glass, over them stands who did the most damage (T-274), the time at the left of him. Below the rank stand notes on a plate of their own when there are any: new rank, free stage, sold copies, mail |
| `Results-chests`, `Results-two` | 256 to 259, 270 | stage, drops, Luck bonus, chests that land one after the other, wait and open, "Total" with what is held, Again, Auto, OK, Details | the name of the stage stands more to the left, beside it Keep going. The things are larger, with their names where there is room (T-274). The chests themselves are not in the preview, which knows only the parts of a page: their film is. A tap on a thing says its name: our pictures are only those of its kind yet |
| `Results-details` | 260 to 269 | panel with four tabs, a row for each unit with face, name, number, bar, the best first, Close. The numbers run up | a star for the crown, as in the fight. No level at the face: the fight knows none |
| `Results-lost` | none | - | the recording has no defeat |
| `Results-between`, `Results-sum` | none | - | ours: between two fights that follow by themselves, and after the last one. No picture from Unity: their time is used up (`NoPictureIsLeftOut`) |
| `Results-waiting` | none | - | no answer yet: how much time is left, Send, Later |

Pictures from Unity after each merge: `result`, `result-drops`, `result-details`, `result-lost`.

## A known gap

In the middle of a fight `Resume/README.md` keeps the taps. Only the newest end is kept: who chose Later and wins another fight
does not see the older result any more. If it reached the server in time, he has what it gave. If not, that fight did not count.

## What the server does not say yet

- That a fight goes on after a defeat (`ContinueBattle` of spec 19). So nobody sets `BattleOverlayFeature.AskToContinue`, and there is no offer.
- Whether a goal was reached for the first time. Goals show how they stand now.
