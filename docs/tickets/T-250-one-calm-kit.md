## T-250 A calmer kit: what matters stands out

**User:** My eye finds the button and the number at once, also on a small phone

**Lane:** serial

**Read:** This file, `docs/tickets/round-3-look.md` (causes 2, 3 and 4, and the rulebook at its end), `docs/tickets/round-2-look.md` (finds 8, 14, 22), `docs/POLISH_GUIDE.md`, `docs/KIT.md`, R59, R85, R110, R112

**Borrows:** Pictures we already own and parts the kit already has

**Owns:** `client/Assets/Game/UiKit/`, `client/Assets/Art/UiKit/`, `client/Assets/Game/Menu/Logic/MenuPage.cs`, `client/Assets/Game/Menu/Logic/LongList.cs`, `client/Assets/Game/Menu/Logic/MessagePopUp.cs`

**Stays out of:** any purchase, new art, places of pages

**Blocked by:** none

**Done when:**
0. First half, the kit alone, goes in at once; points 2 to 4 follow on the pages. In the kit: three tiers and no more. Cells, rows and tabs: one thin edge, no gem. Buttons: thin edge, one hard band of light across the upper half, a darker foot, a pressed state. One main call for a page: wings or gem. At most one part of the top tier on a page -> `KitTests.OneJewelForAPage`. Four roles of letters (title, button, text in normal weight, small), no outline on text inside a box, labels in a quiet tint, HP, ATK and DEF each a color, gains green or yellow -> `KitTests.FourRolesOfLetters`. Grounds near black or grey, rows and buttons a clear step brighter, each kind of page one color of its own
1. Ground, row, plate and button differ in color: five pages before and after, then all; contrast of 4.5 to 1 holds (find 14)
2. Short lists never end in a dark half page, by one rule (find 8); message boxes fit their words (find 22)
3. Every button can be hit: at least 48 dp on a phone 360 dp wide, drawn size may be smaller -> `KitTests.EveryTouchIsLargeEnough`
4. No text under 11 points on a phone 375 points wide -> `KitTests.NoTextIsTooSmall`; what does not fit is laid out again, never cut
5. Fresh blind judges (pictures only, before and after in changed order): after is better on every changed page, at least 12 of 14 or only an artist's skin missing

**Must-hold:** 1, 3, 4

**Notes:** Round 2 of the test team, 1 January 2027, on commit a5891a12. The sizes in the finds are starting values: the picture decides. The founder on 1 January 2027: the UI is the worst part. So the kit comes first and the rules for pages after it, and no longer last of all. T-233's style page names these colors.
