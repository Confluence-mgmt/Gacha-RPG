## T-164 A player has a name: server

**User:** Friends, guild and ranking show the name I chose, not only a number

**Lane:** serial

**Read:** This file, `docs/GACHA_RPG_SPEC.md` 13.6, `server/Game.Server/Social/README.md` with `NameFilter`, `docs/tickets/T-091-word-list.md`, `server/Game.Server/Privacy/` (export, deletion)

**Borrows:** The name of a guild (same filter, same limits of tries). Common practice of the genre: names need not be unique, the player number tells two apart

**Owns:** `server/Game.Server/PlayerNames/`, `server/Game.Server.Tests/PlayerNames/`, `server/Game.Server/Migrations/0029_player_names.sql`, `config/player_names.json`, and the lines that add the name to the answers for friends, guild, rooms, raid and arena

**Stays out of:** `client/Assets/`, the filter and its word list, bots

**Blocked by:** T-117

**Done when:**
1. A player sets a name of 2 to 12 letters; one that is too long, empty, only spaces, or holds unseen signs or signs that turn the writing is refused → `PlayerNameTests.OnlyRealNames`
2. A name the filter refuses is not stored, and the answer never says which word it was → `PlayerNameTests.TheFilterDecides`
3. The first name is free; after that one change in 30 days, the number from config → `PlayerNameTests.OneChangeInThirtyDays`
4. The same request twice changes the name once → `PlayerNameTests.TwiceIsOnce`
5. Friends, guild, rooms, raid ranking and arena carry the name; a player without one is still "Player" and the number → `PlayerNameTests.EverywhereTheSame`
6. Export holds the name, deletion takes it away everywhere, rankings included → `PlayerNameTests.ExportAndDeletion`
7. A child's account cannot type a free name and stays "Player" and the number → `PlayerNameTests.ChildrenTypeNothing`
8. Support can take a hateful name away on the admin side; the player then has none and may choose again at once → `PlayerNameTests.SupportTakesItAway`

**Must-hold:** 2, 4, 6, 7

**Notes:** Found on 27 December 2026 by the builder of T-136: the plate for the name in the upper bar has always been empty. Needed before the first real player. Text of a name is foreign input everywhere it is shown. Strict review (R11). The screen is T-165. From T-117: the card with both accounts shows the six-digit tag today; it gets the name too.
