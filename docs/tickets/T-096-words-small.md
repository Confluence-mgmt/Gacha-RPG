## T-096 Word lists: what the last review left over

**User:** Insults do not slip into a guild text, and a guild may be called "Sea of ..." in French

**Lane:** parallel

**Read:** This file, the README of the word lists, how `[whole]`, `[inside]`, `[names]` and `[harmless]` work

**Borrows:** T-091

**Owns:** `config/words/` `server/Game.Server.Tests/Words/`

**Stays out of:** `client/`, `config/`

**Blocked by:** T-091, T-093

**Done when:**
1. `en.txt` `[names]` second line, words 2 and 3, and `es.txt` `[names]` words 1 and 2 are refused in guild texts too; in `fr.txt` "dirty" plus the word of the first line as a fixed pair → `WordListTests.Disguised`
2. French names that begin with "Mer de", "Mer des", "La Mer de" are allowed, also the French raccoon, the Portuguese woodpecker, "without delay" in French → `WordListTests.OrdinaryWordsPass`
3. The reversed number code is refused also with a `b` right before it → `WordListTests.Disguised`
4. The common English words with `z` as plural are listed → `WordListTests.Disguised`
5. `NoTextIsSlow` knows the worst unit found in the review (`!` with sharp s, 396,538 steps for 200 letters), with a limit of 500,000 and its reason; the limit of 5,000 for a name has its reason written beside it → `WordListTests.NoTextIsSlow`

**Must-hold:** 1

**Notes:** Before the first real player (T-070). Native speakers check the lists later (ROADMAP, Phase 12).
