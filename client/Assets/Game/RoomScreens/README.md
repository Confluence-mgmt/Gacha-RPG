# A fight together: the rooms

How a screen is made and tested: `Menu/README.md`. The rules of a room, and what the server says when: `server/Game.Server/Rooms/README.md`.

| Page | File | Asks the server for |
|---|---|---|
| Open a room, from "Together" of a stage (place `Room`) | `OpenPage` | `Create` |
| Anyone, from the same choice or from a room that is gone (place `Strangers`) | `StrangerPage`, `StrangerSearch` | `Join`, `Answer`, `Leave` of `IMatchHub` |
| Join a room, from Home (place `Join`) | `JoinPage` | `GetGuild`, `GetFriends` every 15 seconds, `Join` |
| The room, from the first seat to the results and again | `RoomPage`, `InvitePopUp`, `UnitsPopUp` | all others of `IRoomHub` but `ChooseRaid` |
| The fight, in the Battle scene | `RoomFights`, `ServerFight` | `Tap` |
| How it ended | `ResultPopUp` | `GetLastRoomFight` when nothing came over the live line, `AskFriend` |

- `RoomSession` is the player in a room: the live line, what the server said, the way back after the line broke. It knows no screen. What comes in counts from the next `Tick` on, whatever thread it came on.
- Both doors connect at once and ask whether the player still sits somewhere. If so, he is back in his room.
- Two taps after an invitation: the row (or Paste), and Ready. The team chosen last goes along by itself, and first in it what the room lacks (below).
- The seat is held while the line is away. The page tries again by itself, with growing pauses, and "Try now" does it at once.
- At a door a tap always counts: without a line it connects first and then goes where it was meant to, for eight seconds, then it says that there is no connection. When the server hangs up because nobody
  went into a room for five minutes, nobody is told, and the next tap connects again. Not before: two phones of one player would take the line from each other for ever.
- The main button takes no tap for 0.6 seconds after it began to mean something else, whoever did that: Start and Stop, Ready and Start stand in the same place.
- With "ready" goes the version of the room that the player sees, never another one: so nobody pays as the new host without knowing it.
- Who leaves without a line has left: `Goodbye` says it when the line is back, only for that room and that player, one try at a time, and before any door connects.
  A line can be dead for about 7 s before the phone notices (NetTimes: a question after 3 s, 4 s for its answer), so every leave is registered before it is sent. A door waits 1.5 s for the old line, then says it on a new one.
- Who leaves a door while "open" or "join" is on its way is taken out again, so no seat stays behind.
- "No connection" closes by itself when the door leads into the room. A door that is not in front takes no tap, also not from an old Retry.
- A fault of ours, such as `bad_request`, is reported and never told as a plain no.
- Nobody leaves by accident: with others there, in the countdown and in a fight it asks, and says what it costs.
- An older result asks the server for the balances. Only one that comes at this moment brings its own.

## Who comes along

`RoomOffer` puts first what the room lacks: a healer, one who guards (a defender, else a breaker), a supporter, an attacker. From the team chosen last, else the strongest of the box.

- Each phone decides for its own player, from the units of all seats. Two that bring the same see it at the same moment: the later seat gives way, so they never swap for ever (`PhonesNeverSwapForEver`).
- It is offered again when somebody comes, goes or chooses. Not to whoever is ready, and not while somebody still chooses.
- Only what the page has offered itself is ever replaced. Heroes that were on his seat when he came in (from the search, or after the app was closed) can be chosen by hand, and nobody can tell: they stay.
- Alone in his room, a team that has all four stays as he made it.
- "Nobody heals" stands there while nobody who comes along is a healer. It goes by the role: the server does not say who wears an item that heals.
- Any healer is better than none, so there is no least level. Two players, new units on auto, 200 fights with the giant each, 28 December 2026, all with the items of `tools/balance`:

| Who comes along | Level 70 | 80 | 90 |
|---|---|---|---|
| the first two of the same team twice, as before | 21% | 50% | 65% |
| one of each, as offered now | 99.5% | 100% | 100% |
| three and no healer, with a second attacker | 15.5% | 53% | 75% |
| the healer only at level 20, the others at the level above | - | 89% | 94% |

Without any item: 0, 0 and 2% before, 2.5, 32.5 and 84.5% now.

Not so in "Anyone": all wait with their own team, and the server borrows heroes without a look at what they do (`Matching/Borrowing`).

## Anyone

`StrangerSearch` is to the line of `Matching/` what `RoomSession` is to a room: it knows no screen. `StrangerPage` stands on the same places as the room that it becomes.

- **One tap** on "Anyone" and he waits, with the team chosen last. A tap on his hero takes another one along, in the same place of the line.
- **Nothing is paid** while he looks. The host of a fight that begins pays, as in every room. He needs the energy all the same, because anybody can become the host.
- **Clock and bar** go to the next offer of the server (`offerAfterMs` in `matching.json`, 20 s). Yes: borrowed heroes take the free places. Wait: he is asked again.
- **Found**: `RoomSession.OpenAsync` leads to the seat, which the server holds for `gatherMs`. The room starts by itself (`RoomInfo.Gathers`), so there is nothing to tap in it, and nobody can be invited into it later either.
- **He goes** by any way, or another page or scene comes: he is out of the line. When the group was found in that moment, `Goodbye` gives the seat back at once.
- Out of the room he comes back to this page, and it looks again only when he taps: a fight can cost energy.
- **How far away** the server is, which the rules want for each region: the better of two questions to it. There is one server, and it is every region.
- A borrowed hero says so on its card, with the digits and the name of its owner. Shown is `RoomInfo.Borrowed`: a name that is taken away goes from the card. Before the fight the free places just say what will come.

| What happens | What the player reads | What leads on |
|---|---|---|
| The line broke | the connection is gone, the seat is kept (in a fight: the units go on, the reward is safe) | by itself, or Try now |
| Away for too long | the room is closed | Go back, to join or open another one |
| The host is gone | who is host now. Is it the player: that he pays now | the room goes on |
| The host asked him to go | he is out of the room | Go back |
| The room is closed, the server gets an update, our fault | which of them | Go back. If a fight ran, its end is looked up and shown |
| The line broke while he looked | he is out of the line, it cost nothing | by itself, or Try now: it begins anew |
| It broke as the group was found, or the app was closed | the group waits a few seconds | by itself, or Try now. After a new start of the app any door leads to them |
| He came too late, the group is gone | they started without him, nobody paid for him | Look again |
| The room of a friend or the guild is full, has begun or is gone | which of them | the same fight with Anyone |
| Left the line too often, off, an update, another phone | which of them, and for how long | Look again, or Go on here |
| Another phone took the seat | he plays there | Go on here. It never takes the seat back by itself |

**Judged blind** on 28 December 2026, four rounds of five pages on three kinds of glass (open, search, offer, borrowed, praise), of 14: 7, 10, 10, 8, 7, then 9, 11, 10, 8, 9, then 8, 11, 10, 8, 9, and after the
review 9, 12, 11, 9, 8. Only the search reaches the 12 of the ticket. What is left hangs on the kit and on pictures (R106): buttons, seats and panels have the same frame, painted and pixel figures stand side by side, the giant has
no ground and no beaten pose, and the skull, Log and Words have only a flat sign.

## The view of the fight

The server runs the fight (`RaidFight`), and the phone only shows it. `RoomPage` calls `RoomPlaces.ShowFight` when a fight begins, `RoomFights` opens the Battle scene, and `ServerFight` is the
`IFightSource` between them (BattleView/README.md). While that scene stands it keeps the line alive, the room does not.

- **A tap** goes to the server with the tick on the screen, and counts when it comes back with the ticks. Refused as late, it is offered again with a newer tick, until 1.5 s after the tap, the way to the server included. The switches of Auto wait until they arrive,
  a few at a time, because the server takes five in a second; an Arts goes before them.
- **Another state** than the server's (its fingerprint once a second and at the end): reported, the line is made anew, and a new view begins with all that the server says. A second time, or without an answer
  for 10 s, he is back in the room, which says how the fight goes. The start is compared too: with other numbers in the app nothing opens, and a window says why.
- **The scene loads on another thread** while the menus still hear the server. `ServerFight` takes a tick with all its inputs in one piece (`RoomFight.Read`): when the fight begins, and then once for each picture.
- **An end while the line was cut** is not told twice. The view is over when the room is not in this fight any more, and the room asks for the result (`GetLastRoomFight`).
- **The end, the damage and the reward** come from the server alone. The view ends with the last blow and leads back to the room, where the result opens. `BattleOverlayFeature.Ended` is asked here
  first for a fight of a room and by whoever was there before (Results) for every other one. So a raid never gets the results of a quest.
- **Nothing is kept on the phone**: Resume does not know this fight. After a restart the doors ask the server, and he is back in the room and in the fight.
- **Leave** in the menu of the fight leaves the view, not the room. "To the fight" leads back in. Whoever wants to leave for good does it in the room, which says what it costs.
- Another feature that ends a fight of its own: chain `Ended` as `RoomScreensFeature.Listen` does, never overwrite it.

## Beside the picture

The recording has no room. `13` is the picture `13_coop_room_chat`; it is not in the repo, and neither is a part of it. The preview is made
as in `Quests/README.md`, `RoomPlaceTests` holds the places on three kinds of glass.

| Capture | Picture | The same | Not the same, and why |
|---|---|---|---|
| `Rooms-lobby`, `-alone` | 13 | plate of the stage at the top left, wide button at the right, four columns with the figure, READY across it, level, a colored pill with 1P to 4P and the name. Red, blue, green, orange | no HP, Atk, Def and no equipment: the server does not say them of others. In that room stand words, the other units and the news. The button is Invite, with the code below it. The six digits stand on the pill, and below it the name of whoever has one |
| `Rooms-stickers` | 13 | round Log and Sticker at the left, dark panel, five in a row, same size and distance | 12 stickers, so no dots for pages. They are signs of our kit until there is art (T-076). No field to type in and no Send: we have no free chat (spec 13). Words is the third button |
| `Rooms-words` | none | - | the quick words, in the same panel |
| `Rooms-log` | 13 | who said it in his color, and what | in the panel and not over the room, so that nobody's READY is covered. No faces |
| `Rooms-countdown` | none | - | three seconds, and the host can stop it |
| `Rooms-open` | 133 to 135 of the tour | the choice before a fight, words and energy | anyone, friends, guild, code |
| `Rooms-join`, `-join-none` | none | - | a code to type or paste, rooms of the guild, friends who are online |
| `Rooms-units`, `-invite`, `-remove`, `-fight`, `-line`, `-kicked` | none | - | ours |
| `Rooms-search`, `-offer`, `-search-line`, `-too-late`, `-once-more`, `-group`, `-borrowed` | 13 | the four columns of the room | ours |
| `Rooms-result`, `-praise` | 256 to 259 of the tour | title, stage, drops, Again and OK | a sheet over the room, because the people stay together. Under the title stands what each did best (spec 13.2), a tap says how much. Below stand those he met |

Pictures from Unity after each merge: `room-open`, `room-join`, `room`, `room-host`, `room-stickers`, `room-result`, `room-kicked`, `room-search`, `room-borrowed`.

## What the server does not say yet

- That somebody invites you. There is no message to a phone that is not in the room, so the friend has to look, or gets the code.
- HP, Atk, Def and equipment of the others.

Not built: the word "borrowed" in the fight itself (`BattleOverlay/`), and another boss without a new room (`ChooseRaid`).
