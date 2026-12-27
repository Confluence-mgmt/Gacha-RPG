# A fight together: the rooms

How a screen is made and tested: `Menu/README.md`. The rules of a room, and what the server says when: `server/Game.Server/Rooms/README.md`.

| Page | File | Asks the server for |
|---|---|---|
| Open a room, from "Together" of a stage (place `Room`) | `OpenPage` | `Create` |
| Join a room, from Home (place `Join`) | `JoinPage` | `GetGuild`, `GetFriends` every 15 seconds, `Join` |
| The room, from the first seat to the results and again | `RoomPage`, `InvitePopUp`, `UnitsPopUp` | all others of `IRoomHub` but `ChooseRaid` and `Tap` |
| How it ended | `ResultPopUp` | `GetLastRoomFight` when nothing came over the live line, `AskFriend` |

- `RoomSession` is the player in a room: the live line, what the server said, the way back after the line broke. It knows no screen. What comes in counts from the next `Tick` on, whatever thread it came on.
- Both doors connect at once and ask whether the player still sits somewhere. If so, he is back in his room.
- Two taps after an invitation: the row (or Paste), and Ready. The team chosen last goes along by itself.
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

| What happens | What the player reads | What leads on |
|---|---|---|
| The line broke | the connection is gone, the seat is kept (in a fight: the units go on, the reward is safe) | by itself, or Try now |
| Away for too long | the room is closed | Go back, to join or open another one |
| The host is gone | who is host now. Is it the player: that he pays now | the room goes on |
| The host asked him to go | he is out of the room | Go back |
| The room is closed, the server gets an update, our fault | which of them | Go back. If a fight ran, its end is looked up and shown |
| Another phone took the seat | he plays there | Go on here. It never takes the seat back by itself |

## No view of the fight yet

`BattleView` and `BattleOverlay` play a fight that runs on the phone. A room's fight runs on the server, and nothing can show it today. The
room says that it is on and for how long, the units fight by their auto settings, and the result comes as it should.
`RoomPlaces.ShowFight` is called once at the start of each fight and gets the session. `RoomSession.Fight` holds all that a view needs: the
beginning, every input since, the tick of the server and its newest fingerprint. `RealRoomTests` plays the fight from that alone and gets the server's own.

## Beside the picture

The recording has no room. `13` is the picture `13_coop_room_chat`; it is not in the repo, and neither is a part of it. The preview is made
as in `Quests/README.md`, `RoomPlaceTests` holds the places on three kinds of glass.

| Capture | Picture | The same | Not the same, and why |
|---|---|---|---|
| `Rooms-lobby`, `-alone` | 13 | plate of the stage at the top left, wide button at the right, four columns with the figure, READY across it, level, a colored pill with 1P to 4P and the name. Red, blue, green, orange | no HP, Atk, Def and no equipment: the server does not say them of others. In that room stand words, the other units and the news. The button is Invite, with the code below it. Players have no names yet, so a number |
| `Rooms-stickers` | 13 | round Log and Sticker at the left, dark panel, five in a row, same size and distance | 12 stickers, so no dots for pages. They are signs of our kit until there is art (T-076). No field to type in and no Send: we have no free chat (spec 13). Words is the third button |
| `Rooms-words` | none | - | the quick words, in the same panel |
| `Rooms-log` | 13 | who said it in his color, and what | in the panel and not over the room, so that nobody's READY is covered. No faces |
| `Rooms-countdown` | none | - | three seconds, and the host can stop it |
| `Rooms-open` | 133 to 135 of the tour | the choice before a fight, words and energy | friends, guild, code. No strangers yet |
| `Rooms-join`, `-join-none` | none | - | a code to type or paste, rooms of the guild, friends who are online |
| `Rooms-units`, `-invite`, `-remove`, `-fight`, `-line`, `-kicked` | none | - | ours |
| `Rooms-result` | 256 to 259 of the tour | title, stage, drops, Again and OK | a sheet over the room, because the people stay together. Below stand those he met |

Pictures from Unity after each merge: `room-open`, `room-join`, `room`, `room-stickers`, `room-result`, `room-kicked`.

## What the server does not say yet

- That a friend has a room open. The list shows every friend who is online, and the answer to the tap says whether there is one.
- That somebody invites you. There is no message to a phone that is not in the room, so the friend has to look, or gets the code.
- What each player did best in the fight (spec 13.2).
- HP, Atk, Def and equipment of the others.

Not built: rooms with strangers (`IMatchHub`), and another boss without a new room (`ChooseRaid`).
