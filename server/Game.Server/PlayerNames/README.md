# PlayerNames

The name that a player gives themselves (T-164). Two can have the same one; the six digits (`Tag`) tell them apart. Whoever has none is "Player" and the digits, and nothing says why.

- `PlayerNameService`: the calls. `NameTerms`: what `player_names.json` says, with the filter and the words of guilds. `NameStore`: the SQL of `0029_player_names.sql`.
- `NameBook`: **the one place that says who has a name to show.** Not a child, nor somebody whose account goes. Ask it for every answer with another player in it.
- `EntryNames`, `ArenaNames`: put names into an answer after its change was stored.
- `PlayerNameDesk`: support finds a player by the name, sees the reports, and takes the name away or leaves it.
- `NameReportService`: a player reports the name of another one (T-174). `NamePlaces` finds whose it is, `NameReports` is the SQL of `0031_name_reports.sql`, `NameReportJob` deletes closed ones.

## What must hold

| What goes wrong | What holds |
|---|---|
| An account is deleted, and its name is still in the stored answers of others | No name of somebody else is ever in an answer that a change stores. It comes in afterwards, for a repeat too. `PlayerNameTests` looks through every column of the database |
| Somebody wants to know which words are refused | One answer for a bad word and for a reserved name. Neither the answer nor a log has the name or the word |
| Somebody wants to look like another one | Latin letters only, no signs that nobody sees, and the digits beside the name. "Player", "Admin" and the others of `reserved` are refused as a word, also in a longer name. `ReservedNames` is the one comparison for every disguise: digits as letters, i as l, repeated letters, and a number behind, itself in letters too ("Pl4yer 12", "The Piayer", "Playerl2E4S"). Its test makes some thousand disguises itself. Those in `reservedInside` are refused inside a word as well ("gameadmin"), but for `harmless` |
| Somebody pretends in another language | Our words in Spanish, French, German and Portuguese stand in the same two lists: "Soporte" and "Suporte" also inside a word, "Spieler", "Kundendienst" and the others alone. Words that many honest players use stay free ("Hilfe", "Equipo", "Aide", "Jogadora", "Personal"). `ReservedNameTests.HonestNames` has some 300 names in six languages that must pass: add there first when somebody complains |
| Somebody writes a telephone number | At least one letter, and at most 5 digits in all (`leastLetters`, `mostDigits`). The app gets `player_names_too_many_digits`. `NumberInLetters` refuses the same when 7 or more stand in one row and some are words ("12345 onetwo") or letters that look like them ("O17l2E45"). Letters count only between digits, an O or a line also at an end: "Elias 2015" and "Null Acht 15" are fine |
| Support looks at a name while the player changes it | The button carries the mark of the name on the page. Another name has another mark, and stays |
| A name is taken away to win a free change | The next name is free, but the time of the last change stays, so the one after it waits as before |
| Somebody takes the same name again after support took it away | `taken_keys` has the form of each such name, and it is refused like a bad word, for this player alone |
| Very many have one name | The digits stand in the table and in its index, so support finds the right one |
| An old request comes once more | Only "done" is stored. The answer is always read anew, so a name that is gone does not come back |
| Somebody becomes a child by a changed birthday | The name is on no screen any more, at once. It stays in the table until support or the deletion takes it |

- In an open room a name follows with the next round of `RoomJob`. The owner of a borrowed unit keeps the name of the start on the screen until that fight ends.

## Reports

The app sends what the answer with the name carried: from which place, the entry, the number and the name (`INameReportService`). A new answer that shows a name of somebody else needs a `NamePlace` of its own, and a line in
`NamePlaces.FindAsync` that finds whoever that answer shows, **and nobody else**. Names of guilds have their own call and table (`IGuildService.ReportGuild`, `Social/`).

| What goes wrong | What holds |
|---|---|
| Somebody asks with a report who is a child, who blocked whom, or whether an account is still there | Not found, in every case in which this player does not see this very name there now. The checks are those of the page itself. Only a request without a name is refused before anybody looks |
| Somebody wants to know who reported, or whether anybody did | No answer, no log line and no mail says it. The file of the one who was reported does not mention reports about them, and says in general that it leaves them out. Only the page of the player in the admin page has who it was |
| One player reports a name very often | Once for each name (`mark`), which costs nothing the second time. At most `reports.perDay` names in 24 hours, counted under the player's own lock |
| Very many accounts report one player | Nothing happens by itself. It is one line on the page, with the number of players |
| A crowd reports harmless names, so that a bad one falls off the page | When there are more than fit, half of the page is for those that wait the longest, the page says how many there are in all, and the rest is on further pages |
| Support found a name fine by mistake | "Found fine" on the page: "Put it back" opens all its reports again. Not when the name is another one by now |
| A name was found fine, and is taken away later from the page of the player | Its reports say `taken` from then on, not that nothing was wrong |
| Support closes the report about a name that is gone | It becomes `changed` and not `fine`: nobody has judged it |
| They go on after support found the name fine | A report of this same name is then closed from the start, and the answer is the same as ever. When all closed ones have run out (`reports.keepDays`), or with another name, it comes up again |
| The player changes the name after the report | The report has the name of then. The page says that it is another one by now, and has no button that takes one away |
| Two at once: a report with a new name, with a deletion, with the button of support | A report takes the locks of both players and looks once more under them. Support takes that of the player who was reported |
| One found the name fine, another one has the old page open | The button "Take it away" carries the report. If that is closed, nothing happens. On the page of the player there is no report behind the button, so support can still decide anew |

A room lives in the memory of one server, so a report from a room must come to that server, like everything else about rooms (`Rooms/README.md`).

## Good names that are refused

Between a good name and one that looks like us, the safe side wins. These are known. For one with a word of `reservedInside` in it, add the good word to `harmless`.

- "Mood" and "Mooood": "Mod" with a letter more. "Modo 7" and "MODI 7": they look like "Mod 07" and "Mod 17". "Modo", "Modi" and "Modi 7" are fine.
- "The Devil" and "TheDevil": "Thedev" with "il" behind, which looks like 11. "Devil" and "Dev" are fine.
- "Game Mode 7", "Players7" and other words with only look-alike letters and a digit behind a reserved one. "Players" is fine.
- "Oficial" and "Développer": they read as "Official" and "Developer". "Administra" has "Admin" in it.
- "Topspieler" and "Spielerin" are fine, "TopSpieler" is not: the big letter begins a word, as in "TopPlayer".
- Two letters like "Io" or "lo" with five digits behind or before them: that reads as seven digits. With a year they are fine.
- Words with "admin", "staff" and the like in them that are not in `harmless`: "GladMinna", "Distaff".

## What this does not find

Our words in more languages than those above, a telephone number that is spread over several names, or has more letters than digits in one place ("OISIZE45"), and whatever only a person sees. "GMI", "GMl" and "Modl" look like "GM1" and "Mod1", but one letter behind a short word
is let through for names like "Modi" and "Modo". Players can report these.
