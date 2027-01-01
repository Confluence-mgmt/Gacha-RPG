## T-250 A calmer kit: what matters stands out

**User:** My eye finds the button and the number at once, also on a small phone

**Lane:** serial

**Read:** This file, `docs/tickets/round-2-look.md` (the finds named below, with places and sizes), `docs/POLISH_GUIDE.md`, `docs/KIT.md`, R59, R85, R110, R112

**Borrows:** Pictures we already own and parts the kit already has

**Owns:** `client/Assets/Game/UiKit/`, `client/Assets/Art/UiKit/`, `client/Assets/Game/Menu/Logic/MenuPage.cs`, `client/Assets/Game/Menu/Logic/LongList.cs`, `client/Assets/Game/Menu/Logic/MessagePopUp.cs`

**Stays out of:** any purchase, new art, places of pages

**Blocked by:** T-244, T-245, T-246, T-247, T-248, T-249, T-251

**Done when:**
1. Ground, row, plate and button differ in color: five pages before and after, then all; contrast of 4.5 to 1 holds (find 14)
2. Short lists never end in a dark half page, by one rule (find 8); message boxes fit their words (find 22)
3. Every button can be hit: at least 48 dp on a phone 360 dp wide, drawn size may be smaller -> `KitTests.EveryTouchIsLargeEnough`
4. No text under 11 points on a phone 375 points wide -> `KitTests.NoTextIsTooSmall`; what does not fit is laid out again, never cut
5. Fresh blind judges (pictures only, before and after in changed order): after is better on every changed page, at least 12 of 14 or only an artist's skin missing

**Must-hold:** 1, 3, 4

**Notes:** Round 2 of the test team, 1 January 2027, on commit a5891a12. The sizes in the finds are starting values: the picture decides. Alone and last: it changes every page. T-233's style page names these colors.
