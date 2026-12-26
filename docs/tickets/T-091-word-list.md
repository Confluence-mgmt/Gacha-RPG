## T-091 A real list of words for names

**User:** Nobody meets a player or a guild with a hateful or filthy name

**Lane:** parallel

**Read:** This file, `docs/GACHA_RPG_SPEC.md` 13.6, `server/Game.Server/Social/README.md`, the word part of `config/README.md`, `NameFilter`

**Borrows:** How large games do it: a list per language, letters that look alike, an exception list for harmless words ("Scunthorpe"). Lists of others only with a licence that allows it, the licence kept beside them

**Owns:** `config/words/` `server/Game.Server.Tests/Words/`

**Stays out of:** `client/`, chat (there is none with free words)

**Blocked by:** T-055

**Done when:**
1. Insults, slurs, sexual words and names of hate in English, Spanish, Portuguese, French, German, Italian, Turkish, Russian, Japanese, Korean and Chinese are refused as names of players and guilds and in the text of a guild → `WordListTests.RefusesWhatItShould`, over a sample per language
2. The same words with digits, signs, doubled letters, spaces between and letters of another alphabet are refused → `WordListTests.Disguised`
3. Of 2,000 ordinary first names, towns and words in those languages at most 5 are refused, each named in the test → `WordListTests.LeavesOrdinaryWords`
4. Checking a name costs less than 1 ms with the whole list → `WordListTests.IsQuick`
5. The made-up words are gone, and the server's start log no longer says that the list is a sample → `WordListTests.NoSamplesLeft`

**Must-hold:** 1, 2, 3

**Notes:** Found in the review of T-055 part 4: the filter works, but its list holds three made-up words. The repo is public: a README in the folder says what the list is for. Needed before the first real player.
