## T-090 The file with my data really reaches me

**User:** When I ask for my data, I get a file that I can keep, open and send, and nothing of it stays behind on the phone

**Lane:** serial

**Read:** This file, `docs/GACHA_RPG_SPEC.md` 18.1, 18.4, `server/Game.Server/Privacy/README.md`, `client/Assets/Game/MenuPages/README.md`, `client/README.md` (how native parts are built and tested)

**Borrows:** The platforms' own way: `ACTION_CREATE_DOCUMENT` on Android, the share sheet or `UIDocumentPickerViewController` on iOS. Read the makers' pages first and write the links into the README. No plugin of anybody else

**Owns:** `client/Assets/Game/HandOver/` `client/Assets/Plugins/HandOver/`

**Stays out of:** the server, every other page of the menu

**Blocked by:** T-081, T-089

**Done when:**
1. "Get my data" is a row of the personal data page again. It asks the server, waits, and opens the phone's own window that asks where to put the file → `HandOverTests.AskWaitHandOver`, with a stand-in for the phone, red before
2. The file lies in a private folder that goes into no backup, and only while it is handed over. It is gone after that, after a cancel, at the next start, after a deletion and for another player → `HandOverTests.NothingStays`
3. Nothing goes to the clipboard, and no other app can read the file without the player → `HandOverTests.NobodyElseReads`, over the manifest and the settings of the iOS project
4. The app is ended while the window is open: nothing is lost and nothing stays → `HandOverTests.EndedInBetween`
5. A full phone, a file that is gone at the server and no connection each say what is the matter → `HandOverTests.SaysWhatIsTheMatter`

**Must-hold:** 1, 2, 3

**Notes:** Found in the review of T-081, which hides the row until this is done. Needed before the first real player: the law gives everybody a copy of their data. The last proof needs a phone or an emulator: say in the report what only a phone can show. Also touched, with leave: the export part of `client/Assets/Game/MenuPages/`. Strict review (R11).
