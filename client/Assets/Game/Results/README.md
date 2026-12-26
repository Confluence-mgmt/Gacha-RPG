# After the fight

From the last blow to the list of the stages. How a screen is made and tested: `Menu/README.md`. The fight itself: `BattleOverlay/README.md`.

1. `BattleOverlay` says every phase after the last blow (`BattleOverlayFeature.Ended`). `AfterTheFight` looks whether this is the fight that the server gave
   (`QuestFight.Now`). If so, the overlay opens no page of its own and leaves the scene. Its own page stays for the test fight.
2. `ResultKeeper` writes the end on the phone: the request with all taps and one request id, the team, the sums for the four tabs. A victory from the
   last blow on, a defeat when the results are due.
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

## Beside the recording

Seconds are those of the full tour; the recording and its frames are not in the repo. The preview is made as in `Quests/README.md`, `ResultPlaceTests` holds the places.

| Capture | Second | The same | Not the same, and why |
|---|---|---|---|
| `Results-one` | 253 to 255 | in the menu frame without tabs: title, stage, time, goals with a shield and their reward, the line below them in gold, gold and XP run up for 2 seconds, rank bar, Next. A tap ends the running up, the next one goes on | the gold line has no reward: our goals pay one by one. Below the rank stand notes when there are any: new rank, free stage, sold copies, mail |
| `Results-chests`, `Results-two` | 256 to 259, 270 | stage, drops, Luck bonus, chests that land one after the other, wait and open, "Total" with what is held, Again, Auto, OK, Details | plain chests that do not show their light (T-076). A tap on a thing says its name: our pictures are only those of its kind yet |
| `Results-details` | 260 to 269 | panel with four tabs, a row for each unit with face, name, number, bar, the best first, Close. The numbers run up | a star for the crown, as in the fight. No level at the face: the fight knows none |
| `Results-lost` | none | - | the recording has no defeat |
| `Results-waiting` | none | - | no answer yet: how much time is left, Send, Later |

Pictures from Unity after each merge: `result`, `result-drops`, `result-details`, `result-lost`.

## A known gap

Only the end of a fight is kept, not its taps. When the app dies in the middle, "Go on" begins the same fight anew, with the same dice, and what
the player had tapped is gone. A ticket of its own will save the taps. Also only the newest end is kept: who chose Later and wins another fight
does not see the older result any more. If it reached the server in time, he has what it gave. If not, that fight did not count.

## What the server does not say yet

- That a fight goes on after a defeat (`ContinueBattle` of spec 19). So nobody sets `BattleOverlayFeature.AskToContinue`, and there is no offer.
- Whether a goal was reached for the first time. Goals show how they stand now.
