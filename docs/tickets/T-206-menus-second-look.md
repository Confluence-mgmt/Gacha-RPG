## T-206 The menus, second look

**User:** No line runs through a word, no list ends in a cut row, no arrow points the wrong way

**Lane:** serial

**Read:** This file, `docs/tickets/T-195*.md`, `docs/tickets/T-200*.md`, `docs/tickets/T-192*.md`, `docs/tickets/T-189*.md`, R95, R106

**Borrows:** The shared header, the kit and the preview

**Owns:** `client/Assets/Game/Menu/`, `client/Assets/Game/MenuPages/`, `client/Assets/Game/UiKit/`, `client/Assets/Game/AutoSettings/`, `client/Assets/Game/ArenaScreens/`

**Stays out of:** the server, painted art, the Unity picture list

**Blocked by:** T-189, T-192, T-195, T-200, T-205, T-215, T-227, T-234

**Done when:**
1. The gold line of the shared header runs through no word on any phone or tablet (`Menu/Logic/TopBar.cs`, part `Top`: "roof" to "top", first checked on glasses with more than 140 above the safe area) → `TopBarTests.NoLineThroughWords`
2. The page of one licence: the arrow "earlier" stands on the left, and is hidden on page 1; no padlock → `LicencePageTests.Arrows`
3. A list that goes on ends softly or shows a mark, on every page → pictures, and `ListTests.TheEndIsSoft`
4. The badge of the Menu tab stands clear
5. A saved Auto rule that a newer config forbids can still be replaced; adding a rule while another phone fills the fifth place; "Reset all" keeps the line about the Arena defence → `AutoSettingsTests`
6. The preview finds `edge_top` and `edge_foot` in `MoneyShop/Resources`
7. (went to T-209)
8. Noticed: two lines both keeping the strip they share (`Larger.OneUnderTheOther`), `WordRoom` ignoring the text size
9. Two fresh blind judges on Options, Help, Licences (list and one text), Auto settings and the ranking: at least 12 of 14, or only painted art missing (R106)
10. The ranking read anew far down (14 pages and more) leaves nobody out when a player moves meanwhile: today 9 of 100 lists miss somebody → `RankingListTests.NobodyIsLostFarDown`
11. The seven breaks the review of T-200 found unnoticed have a test (digits while scrolling first), and the two of its second look: the ground behind a card growing with it, `PaperMenu` scrolling a taller list by its own height
12. A quiet ground behind lists, growing pages, results and the shop, made by code from the same picture (dark, soft, about a quarter of its light, a faint ring); the bright one stays for Home, the portal and rooms. Files: `MenuPage.cs`, `MenuFrame.cs`, `AfterPage.cs`
13. Back and the main button never lie on a row: unit list, items, raid, login rewards, and rows are not cut through their words
14. A new page comes from the right as one block in about .17 s after the old one has left to the right (film 326.8), rows stay one after another, and the ring of a tap starts at the press, not at the release
15. Words and marks from the tester Days: the two login rows have their own names (the texts are for `login_new` and `login_month`, the config says `start` and `week`); a friend request shows a mark on Menu and Home; the guild page without guilds does not say "Try fewer letters" before anybody typed

**Must-hold:** 1, 2, 9, 10, 12

**Notes:** On 28 December fresh judges gave the largest text 11 and 9, the licences 10 and 7, and blamed layout.

From the review of T-227: `MoneyShopPage` still has the old fades at both ends of its list: measure and repair them the same way; the ends of the Auto list are now cut a little hard: a fresh judge looks.

From T-218 (29 December): Prepare still shows the bright landscape between the team strip and the energy band; the tour has the band for item, food and energy there.
