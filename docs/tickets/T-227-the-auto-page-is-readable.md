## T-227 The Auto page is readable in Unity

**User:** I can read every rule on the Auto page

**Lane:** serial

**Read:** This file, `client/Assets/Game/UiKit/README.md` (contrast), `docs/LESSONS.md`

**Borrows:** The measure of contrast of the Unity run

**Owns:** `client/Assets/Game/AutoSettings/Logic/AutoSettingsPage.cs`, `client/Assets/Game/AutoSettings/Tests/`

**Stays out of:** the limit of 4.5, the list of pictures, the old check pictures

**Blocked by:** none

**Done when:**
1. On all three sizes and with the largest words every text of the page has at least 4.5 to 1 also over the brightest place of the backdrop, with room to spare (5 or more), because the backdrop lies lower or higher on another phone -> `EveryWordOnAutoIsReadable`
2. The test measures it without Unity, over the brightest part that can lie behind the words, for this page and for any other with quiet words straight on the backdrop

**Must-hold:** 1

**Notes:** Unity run 52366093248 on main `690c280e`: all tests passed; of 354 pictures one is red: `unit-auto`, tall, "then use" 4.15 and "Super Arts" 4.11. T-206 later puts a quiet ground behind all lists; this here is the small repair until then.
