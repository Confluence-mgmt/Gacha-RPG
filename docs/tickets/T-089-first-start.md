## T-089 The first start, and the start after a deletion

**User:** When I open the game for the first time it asks what the law wants, and when I delete my account it stays deleted

**Lane:** serial

**Read:** This file, `docs/GACHA_RPG_SPEC.md` 14 (Boot), 18.1, 18.4, `docs/RULINGS.md` R46, `client/Assets/Game/Boot/`, `server/Game.Server/Privacy/README.md`, the page for personal data of T-081 (`client/Assets/Game/MenuPages/`)

**Borrows:** What Apple and Google ask of an age question and of deleting an account in the app: look it up at the source, and write the links into the README

**Owns:** `client/Assets/Game/Boot/` `client/Assets/Game/MenuPages/Logic/PersonalData*` `client/Assets/Game/Net/Logic/GameConnection.cs` with its tests, and taking out `GonePopUp` with its place in `MenuDesk`

**Stays out of:** the server, every other page of the menu

**Blocked by:** T-081

**Done when:**
1. After a deletion the app shows its first page and signs in nobody by itself: not when it comes back to the front, not when it is started again. Only a tap on Start makes a new account → `StartFlowTests.ADeletedAccountStaysDeleted`, red before
2. What belonged to the deleted account is gone from the phone: its session and login, waiting requests, the age band, an export file, what the menus remember → a test looks at each place
3. The deletion's answer gets lost: the next start says what happened, and deletes nothing a second time → a test with a lost answer
4. The first start asks for month and year of birth, without a hint about what is allowed. Only the band is kept, on the phone and at the server. Whoever answers cannot go back and try another date until the app was deleted → a test, red before
5. An account from before this question is asked once. No answer counts as the youngest band → a test
6. The page stands on the three glasses with no fault of `tools/ui`

**Must-hold:** 1, 2, 4

**Notes:** Found by the builder of T-081. Today `StartFlow` signs in by itself whenever the app comes back. The monthly spending limit comes with real purchases, which have no ticket yet. Strict review (R11). The secret of the device stays, as the contract says: the server remembers the age band by it. New texts go into `strings/text.en.json`, new lines only.
