## T-136 Heroes come through a portal, and no bells

**User:** Sees at once where heroes come from: a great portal opens, and the color of its light tells how rare the hero is

**Lane:** serial

**Read:** This file, ruling R74, `client/Assets/Game/SummonScreens/README.md`, spec 9, add-on 8.2, `docs/style/look2.md`

**Borrows:** The steps, times and tests of the reveal of T-080, and the portal and frames that T-076 paints

**Owns:** `client/Assets/Game/SummonScreens/` `client/Assets/Game/UiKit/Resources/UiKit/` `strings/text/summon.en.json`, and for `Turn` (a picture that turns): `client/Assets/Game/UiKit/` `client/Assets/Game/Menu/Tests/Logic/PaperMenu.cs`

**Stays out of:** `sim/`, `server/`, ids in `config/` (an id may keep its old word, the player never sees it)

**Blocked by:** T-076, T-138

**Done when:**
1. The player opens the portal with a drag of his own: the ring turns, runes light up, light bursts out. Same steps and times as the bell had → `RevealTests.Order`
2. Rings of light still tell the truth: three, four, five, and for Ascended the portal tears open, told apart without color too → `RevealTests.TheLightTellsTheTruth`
3. A lost answer shows the same pull again; Skip stops for a new five-star, as today → `RevealTests.LostAnswer`
4. No word, picture or sound of the summon pages says bell (names of items and stages are T-140's) → `RevealTests.NoBells`
5. The sound of the moment is no bell stroke: a deep rush, then a clear high note, made by our own code → `ImpactTests.PortalSound`
6. Captures beside the seconds of the recording, outside the repo; nothing of theirs → `client/Assets/Game/SummonScreens/README.md`

**Must-hold:** 2, 3

**Notes:** Names of items, stages and events are replaced by T-140. The sounds live in `client/Assets/Game/Impact/Logic/Sounds.cs`: a new one is added there, the others stay. Small lines outside, handed over from T-076, T-138 and the review of PR 163: `client/Assets/Game/Impact/Logic/Sounds.cs` (the new sound), `client/Assets/Game/RoomScreens/Logic/RoomPage.cs`, `InvitePopUp.cs`, `ResultPopUp.cs` (tap area under the cross, names that were double), `client/Assets/Game/ShopScreens/Logic/ShopPage.cs` (sign and name at the top), `client/Assets/Game/Quests/Logic/QuestFight.cs` (two old fights), `client/Assets/Game/MenuPages/Logic/GuildPlacePage.cs` (3 units), `client/Assets/Game/BattleOverlay/Logic/CardPanel.cs` (color of one band), `client/Assets/Art/UiKit/` (three pictures). Left out: the cards of `UnitsPopUp.cs` still have the ids of the seats behind them (`Unit/0`), because the arena (T-082) taps them too. The five paintings (islands of chapters 1 to 3, clouds, banner of the guild; 0.24 dollars) came in a second PR, with `client/Assets/Art/UiKit/`, `art-src/units/menu/` and `client/Assets/Game/Quests/Logic/MapPage.cs`.
