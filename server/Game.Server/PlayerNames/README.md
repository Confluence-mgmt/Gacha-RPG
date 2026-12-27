# PlayerNames

The name that a player gives themselves (T-164). Two can have the same one; the six digits (`Tag`) tell them apart. Whoever has none is "Player" and the digits, and nothing says why.

- `PlayerNameService`: the calls. `NameTerms`: what `player_names.json` says, with the filter and the words of guilds. `NameStore`: the SQL of `0029_player_names.sql`.
- `NameBook`: **the one place that says who has a name to show.** Not a child, nor somebody whose account goes. Ask it for every answer with another player in it.
- `EntryNames`, `ArenaNames`: put names into an answer after its change was stored.
- `PlayerNameDesk`: support finds a player by the name and takes it away.

## What must hold

| What goes wrong | What holds |
|---|---|
| An account is deleted, and its name is still in the stored answers of others | No name of somebody else is ever in an answer that a change stores. It comes in afterwards, for a repeat too. `PlayerNameTests` looks through every column of the database |
| Somebody wants to know which words are refused | One answer for a bad word and for a reserved name. Neither the answer nor a log has the name or the word |
| Somebody wants to look like another one | Latin letters only, no signs that nobody sees, and the digits beside the name. A name that looks like "Player", "Admin" and others of `reserved` is refused, also with a number behind it. "Admin Bob" is not |
| Support looks at a name while the player changes it | The button carries the mark of the name on the page. Another name has another mark, and stays |
| A name is taken away to win a free change | The next name is free, but the time of the last change stays, so the one after it waits as before |
| Somebody becomes a child by a changed birthday | The name is on no screen any more, at once. It stays in the table until support or the deletion takes it |

- The first answer to one's own request has the own name in it, for as long as requests are kept (`Game:RequestDays`), also after support took the name away. Only that player can ask for it again. It goes with the account.
- In an open room a name follows with the next round of `RoomJob`. The owner of a borrowed unit keeps the name of the start on the screen until that fight ends.
