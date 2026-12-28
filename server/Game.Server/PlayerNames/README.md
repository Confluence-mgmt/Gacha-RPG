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
| Somebody wants to look like another one | Latin letters only, no signs that nobody sees, and the digits beside the name. "Player", "Admin" and the others of `reserved` are refused as a word, also in a longer name or with digits for letters ("Admin Bob", "Pl4yer 12"). `NameFilter` takes these words for bad ones that stand alone, so "Players" is fine. The key without its number is compared too ("Playerlll", "Piayer 1234"). Those in `reservedInside` are refused inside a word as well ("gameadmin"), but for `harmless` |
| Somebody writes a telephone number | At least one letter, and at most 5 digits in all (`leastLetters`, `mostDigits`). The app gets `player_names_too_many_digits` |
| Support looks at a name while the player changes it | The button carries the mark of the name on the page. Another name has another mark, and stays |
| A name is taken away to win a free change | The next name is free, but the time of the last change stays, so the one after it waits as before |
| Somebody takes the same name again after support took it away | `taken_keys` has the form of each such name, and it is refused like a bad word, for this player alone |
| Very many have one name | The digits stand in the table and in its index, so support finds the right one |
| An old request comes once more | Only "done" is stored. The answer is always read anew, so a name that is gone does not come back |
| Somebody becomes a child by a changed birthday | The name is on no screen any more, at once. It stays in the table until support or the deletion takes it |

- In an open room a name follows with the next round of `RoomJob`. The owner of a borrowed unit keeps the name of the start on the screen until that fight ends.
