## T-136 Heroes come through a portal, and no bells

**User:** Sees at once where heroes come from: a great portal opens, and the color of its light tells how rare the hero is

**Lane:** serial

**Read:** This file, ruling R74, `client/Assets/Game/SummonScreens/README.md`, spec 9, add-on 8.2, `docs/style/look2.md`

**Borrows:** The steps, times and tests of the reveal of T-080, and the portal and frames that T-076 paints

**Owns:** `client/Assets/Game/SummonScreens/` `client/Assets/Game/UiKit/Resources/UiKit/` `strings/names.en.json` `strings/text/summon.en.json` `strings/text/quests.en.json`

**Stays out of:** `sim/`, `server/`, ids in `config/` (an id may keep its old word, the player never sees it)

**Blocked by:** T-076

**Done when:**
1. The player opens the portal with a drag of his own: the ring turns, runes light up, light bursts out. Same steps and times as the bell had → `RevealTests.Order`
2. Rings of light still tell the truth: three, four, five, and for Ascended the portal tears open, told apart without color too → `RevealTests.TheLightTellsTheTruth`
3. A lost answer shows the same pull again; Skip stops for a new five-star, as today → `RevealTests.LostAnswer`
4. No word, name, picture or sound a player meets says bell, except a hero's own weapon → `StringsTests.NoBells`
5. The sound of the moment is no bell stroke: a deep rush, then a clear high note, made by our own code → `ImpactTests.PortalSound`
6. Captures beside the seconds of the recording, outside the repo; nothing of theirs → `client/Assets/Game/SummonScreens/README.md`

**Must-hold:** 2, 3

**Notes:** Names to replace, chosen anew by the builder in the theme of gates and islands: Warding Bell, Market Bell, Worn and Polished Warding Bell, Bell Market, Under the Great Bell, The Bell Warden, Bell Warden, Below the Bell. The sounds live in `client/Assets/Game/Impact/Logic/Sounds.cs`: a new one is added there, the others stay.
