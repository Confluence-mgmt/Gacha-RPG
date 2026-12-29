# The first week, played by a robot

What a new player meets from 29 December 2026 to 4 January 2027. The robot plays with the app's own pages on the real server with a real database, all on one computer (T-213, `client/Dotnet/RealServer/`). It does what the game offers and lets Auto fight. It does not think ahead, so a clever person gets further. Its fights are real, its dice are other ones each time: numbers differ a little from run to run.

**Result: on the pages that the robot opened it always got out again, by a button that one can see. There was no crash of the app or the server, and nothing that stops the game for good. Pages that it did not open stand below. There are walls at the last fight of each world (1-10, 2-10, 3-10), and after the story little is left to do.**

**Since then:** with T-235 a defeat leads to the books and then to the Practice Yard, so point 1 is mended: of 40 new players who only tap the button all got past 1-10 within three tries, 39 with the second. T-234 mended the points 6, 8, 9 and 10 as its ticket says, and T-235 also point 12.

**Before that** (main of 29 December, with 293, 299 and 302): the reward of the day opens by itself on Home, and claiming it moves the missions of point 6. "Gifts" gives rank 20 and Waking Embers: point 7 is mended. Point 1 stands: nine new players who only tap the button, three tries each at 1-10: two of the nine got past it. The table of the days below is from before.

## Where it stands still

| Day | 20 minutes each evening | Three visits of 30 minutes a day |
|---|---|---|
| 1 | Stops at the boss of 1-10: lost at level 5 and at 9 to 14 | 1-10 lost twice. Later 3-10 lost seven times at level 38 to 43, then won |
| 2 | 1-10 lost once more, then won. On to 2-9 | **Story and hard stages over in the morning.** From noon on each visit ends without energy |
| 3 | On to 3-9 | Rank 10, the Arena opens. First hero awake late that day |
| 4 | 3-10 lost three times at level 40, then won | Visits of 16 to 17 minutes, then no energy |
| 5 | Hard stages, 2-8. First eleven summons | The same, 13 to 21 minutes |
| 6 | **Story and hard stages over** | The one awake hero is at level 90, the others stand at 70 |
| 7 | Goals, giant, first event. Rank 8, no hero awake, no Arena yet | Rank 14: no guild (15), no raid (20) |

- **Energy** is no limit while the story is free (7 days). After the story a full bar of 60 to 73 is 4 to 8 fights.
- **Crystals:** 20 minutes a day bring eleven summons on day 5 and again on day 7.
- **The event** begins on day 7 and works: its card on Home, its shop, and strands also for stages that are free.

## The finds, worst first

Each was played again through the same calls. "Annoys" means one can go on; "small" means one shrugs.

### 1. Annoys: a new player loses against the first boss, and nothing says what helps (T-235)
**Steps:** finish the first session, always tap the glowing button on Home, up to 1-10. **Sees:** Defeat after about 95 seconds, and the button leads into the same fight again.
**Measured**, three new players, eight tries each:

| Before 1-10 | Level | Won |
|---|---|---|
| Only the button | 5 to 7 | 1 of 24 |
| The books they hold already, shared by four | 9 to 15 | 16 of 24 |
| Five more fights at 1-9, and those books | 16 to 23 | 24 of 24 |

**Cause:** about 15 to 20 big and 80 to 100 small books lie unused. "Use what I have" gives all of them to one hero, and then it was lost three times out of three. `results.lost_body` (`strings/text/results.en.json`) names a higher level, but no place.
**Smallest repair:** after a defeat with books in the bag a button to Enhance, or the glowing button leads there first.

### 2. Annoys, for some it nearly blocks: 2-10 and 3-10 are walls, worst for a team without healer and shield (T-237)
**Without a healer:** one of about fifteen players got no healer from the free summon and stood at 2-10 for five evenings: 66 fights, none won. Played again with set levels, 12 fights each, all on Auto:

| Team at 2-10 | Level 26 | Level 32 | Level 38 |
|---|---|---|---|
| Pell, Sable, Oriel (heals), Rusk | 8 | 12 | 12 |
| Pell, Sable, Garrick, Rusk | **0** | **0** | 8 |
| Pell, Sable, Garrick, Dorrin (shield) | 12 | 12 | 12 |

If the summon gives each of its seven heroes alike, about one new player in six has no healer. "Auto team" takes Rusk or Dorrin by strength (`client/Assets/Game/Units/Logic/AutoTeam.cs`), so somebody can own Dorrin and still lose; nothing says that a healer or a shield is missing.

**Steps:** go on with the glowing button up to 3-10. **Measured**, four new players, 20 minutes each evening, books shared by all four, training after every two defeats:

| Boss | Team level at the first meeting, average of each player | Tries until won |
|---|---|---|
| 2-10 | 16, 24, 16, 18 (all four: 18) | 2, 1, 3, 2 |
| 3-10 | 43, 39, 39, 37 (all four: 39) | 20, 1, 14, 7 |

3-10 is made for level 60. The robot stood there at 41 to 44 and won 4 of 42 fights; between them its level rose by one or less. Part of that is the robot: it goes back after a single training fight, and never plays won stages again for books.
**Smallest repair:** the free summon always brings a healer; "Auto team" takes the shield when nobody heals; the page after a defeat says who is missing. The bosses themselves are a matter of balance: people come to 3-10 at about 39, not at 50.

### 3. Annoys: 8 of 11 heroes ask for something that nobody can get (T-237)
**Steps:** Units, Evolve, a hero of water, earth, light or dark at level 70. **Sees:** 30 Waking Embers and 5 fragments of the water or the dark giant. These giants do not exist yet, and the page does not say so. The other way, 180 Embers, hides behind the button "Other way (1/2)". At 2 to 4 Embers for 14 energy that is about 1,000 energy for one hero.
**Cause:** `unearnable` in `config/growth.json:83` is known to the config only; `EvolvePage.cs:13` always begins with the first way. After "Gifts" it does not show, because those bring the fragments.
**Smallest repair:** begin with the way that can be walked, and say about the other that this giant is still to come.

### 4. Annoys: a hero who wakes can make the team weaker (T-237)
**Steps:** a team of four at level 70: Pell Quickwick, Halden Rook, Oriel Dawnmere (heals) and Dorrin Holt (shield), first giant, Auto. Wake Pell, fight again. **Measured**, 20 fights each, the same team in the same database:

| Pell | Won |
|---|---|
| Asleep | 19 of 20 |
| Awake | 9 of 20 |
| Awake, Auto set to "Arts" instead of "True Arts" | 20 of 20 |

In the other runs with this team: awake 62 of 120, asleep 39 of 40. The reviewer had Sable Wick in place of Halden: asleep 20 of 20, awake 14 of 20. With Rusk Aldergrave in place of Dorrin nothing changes (20 of 20 each).
**Cause:** `newUnitArts: true_arts` (`config/combat.json:139`): from the waking on Auto saves for True Arts (`sim/Game.Sim/Auto/AutoModule.cs:60`) and gives no Arts meanwhile.
**Smallest repair:** a matter of balance (T-134): new units use Arts until the player chooses, or True Arts have to be worth the wait.

### 5. Annoys: after the story the glowing button leads to the same stage for days (T-237)
**Steps:** win everything, tap Continue. **Sees:** "Goals left: The Siege Camp". With the usual four the goal "a team of 3 or fewer" stays open, and nothing on the way says which goal is missing. With three heroes the button stood at 2-1 for 35 fights in a row: 36 to 58 seconds, the goal is 31. With four it takes 21 to 30. That was one run at level 70, and which three heroes it had was not written down. The reviewer played Pell, Sable and Oriel: four fights, then the button went on.
**Cause:** `ProgressBook.cs:117` names the first stage with an open goal, however often it was tried. The time of 31 seconds is the same from 1-4 (level 5) to 3-9 (level 60); bosses have 68, and 2-10 took four heroes at level 70 71 to 87.
**Smallest repair:** the line on the button names the open goal; after two tries it goes on to the next stage.

### 6. Annoys: the missions about playing do not count playing (T-234)
**Steps:** finish the first session, open Missions. **Sees:** "Play today: 1" at 0/1, the same for 2, 14 and 28 days and 5 in this week. They move only after Menu, Login rewards, Claim, and these rows have no GO.
**Cause:** `server/Game.Server/Daily/DailyService.cs:38` counts "login" in `ClaimLogin` only; no place in the app says that it is for "login" (`MenuPagesPlaces.cs:24`).
**Smallest repair:** `Missions = new[] { "login" }` on that place, then GO leads there.

### 7. Annoys whoever tests: "Gifts" does not open everything (T-234)
**Sees:** Arena, guild and raid stay closed: they need rank 10, 15 and 20. The whole story leaves one at rank 8; rank 20 takes about 4,390 energy in all, one double click gives 500. No hero can be woken at once either: Waking Embers are missing.
**Cause:** `tools/playtest/Game.Playtest/Gifts.cs:35` gives every material, and Embers are a currency.
**Smallest repair:** Embers among the gifts, and a way to raise the rank.

### 8. Small: a dull button that says nothing (T-234)
"Choose an item" (what a hero wears, and selling), "Set" and "Choose material" (materials), "Auto equip" and "Reset" when there is nothing to do. Elsewhere such a button says what is missing. `WearPage.cs:127`, `SellPage.cs`, `MaterialPage.cs:119`, `BreakPage.cs`, `ColumnsPage.cs:133`. Mended by 303.

### 9. Small: the guild house says "No guild begins like that. Try fewer letters." before anybody has typed (T-234)
On a server without a guild, as on the person's own computer, that is the first thing one reads. `GuildPlacePage.cs:72`.

### 10. Small: most heroes in the list for a team cannot be chosen (T-234)
The free summon brings doubles, and each of them ends in "The same unit cannot stand in a team twice". They are not dull before. `UnitListPage.cs`.

### 11. Mended with this ticket: a new player could read "Something is different by now, perhaps on another phone"
**Steps:** the first fight of the first session is over, and the menus ask the server for everything. When one of these answers takes longer than the next step, the old step came back for a moment. The page sent it again, and the server refused. **Measured:** 8 of 360 first sessions with four robots on one machine; after the repair none of 240.
**Cause:** `PlayerStore.LoadOnceAsync` showed an answer that it knew to be old, and only then asked for the newer one. Now it asks first. `TopBarTests.NobodySeesTheOldAnswer` holds it.

### 12. Small: things that take a tap and do nothing
When an item is enhanced, "minus" at its lowest looks as if it could still be tapped; the same button of the shop is dull then. **Mended** with T-235: minus and plus are dull at their end.

And cards that only show something: the card of a single summon, the head of an event's page, a hero on the page after fights that went on by themselves. They stand with their reasons in `Walker.OnPurpose`.

### 13. Annoys: a fight during the event brings strands, and no page says so (T-223)
**Steps:** the event "Siege Ropes" is on, win any stage that costs energy, read both pages of the result. **Sees:** gold, drops, luck, the total. The Rope Strands, one for each point of energy, are in the bag and are not named.
**Cause:** the pages show `FinishBattleReply.Loot`, and the strands are only in `Received`. **Smallest repair:** a line on the second page.

### 14. Annoys: "No connection", closed and not tried again, leaves a dead button on Evolve (T-225)
**Steps:** Units, Evolve, a hero; the line breaks while the page asks again (such as "Other way"); tap Close in place of Retry. **Sees:** the big button says "One moment", also a minute later with a good line, and a tap does nothing. Back and in again helps.
**Cause:** `UnitGrowPage` throws the old preview away before it asks for the new one, and nobody asks again. Seen on Evolve; Enhance, Limit break and the item pages are built on the same class and were not tried. **Smallest repair:** without a preview a tap on the button asks once more.

### 15. Small: after "No connection" and Retry the power of the team is gone (pages Units and Equip)
**Steps:** open Units with a team, lose the line while the page asks again (the app comes back to the front), tap Retry. **Sees:** everything is there again but the number "Power" beside the title, also a minute later. Open the page again, and it is there.
**Cause:** `TeamPower.AskAsync` keeps the missing answer to itself, on purpose, so that no old number stands there; but Retry only repeats what the desk knows of. **Smallest repair:** ask once more when the player's things have come. The robot knows it as `EveryButtonOnce.PowerIsGone`; whoever mends it takes that away.

## What the robot holds since T-238
- **26 promises:** the reward of the day (and nothing for asking twice), two gifts, missions, the refill, 13 purchases, the forge, a sale, a better item, two summons, a fight's energy and what it brings. What the page says is held against what the server has afterwards.
- **The same with a line that breaks**, once before the server has heard it and once after: Retry, and it has happened once.
- **Each page that opens** loses its line while it asks for everything, says so, and is the same page after Retry. Each has a way out that one can see.

## What was not looked at
- Not every button: on some pages a few stay unpressed. Each run says which. Of rows with many of a kind, such as heroes, two are pressed.
- Pages that nobody opened: `EveryButtonOnce.NotHere` names each with its reason. A page that is missing there makes the walk fail.
- The limits for calls and logins of the server are off here, because minutes pass in seconds.
- In the fight for two the second player has the net code, the room and the fight of the app, but no pages.
- A line that breaks and is closed with Close in place of Retry: only on Evolve, point 14. In a room, and in the first session, the line never breaks here.
- Prices and rewards that these 26 do not name: medals of the Arena and the raid, goals of a stage, the shares of a fight for two.
- How anything looks, moves or sounds, and whether a finger reaches it: there is no glass here.
- The first fight itself: it only counts as played. `OpeningFightTests` plays it.
- The real phone, its keyboard and its key store; BlueStacks.
- Money, linking an account, the pass and the expedition (closed or not built); three and four real players; a guild with members; leaving the Arena in the middle for good.
- For "everything open" the won story and rank 20 were written into the database. The whole story was also really played once with Gifts.

## Once more
`dotnet test client/Dotnet/RealServer`. Another week: `ROBOT_WEEK=8,13,20/30` (the hours of the visits, then minutes for each) with `--filter SevenDays`. Every step of the walk through the buttons: `ROBOT_LOG=<file>` with `--filter EveryButtonOnce`.
