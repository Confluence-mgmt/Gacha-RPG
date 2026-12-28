## T-186 Apple tells us when somebody ends a login

**User:** When I end the game's login on my iPhone, or delete my Apple account, the game knows

**Lane:** serial

**Read:** This file, `server/Game.Server/LinkEnding/README.md`, `server/Game.Server/StoreNotices/README.md`, rulings R92, R93 and R99

**Borrows:** The web door of T-109 and `TakeAsync` of the ending of a login

**Owns:** `server/Game.Server/LinkEnding/`

**Stays out of:** purchases, refunds, the deletion of accounts

**Blocked by:** T-109

**Done when:**
1. `consent-revoked` and `account-deleted` come in over the web door of T-109, signature checked, and do what the table in the README says → `LoginNoticeTests.DoesWhatTheTableSays`
2. A forged, old or repeated notice changes nothing → `LoginNoticeTests.Forged`, `LoginNoticeTests.Twice`
3. No thief gets an account that way: the owner can still come back within the days → `LoginNoticeTests.TheOwnerComesBack`

**Must-hold:** 1, 2, 3

**Notes:** The README on main says that T-109 brings this. It does not, and nothing calls `TakeAsync` (review of PR 224). Needed before linking with Apple opens; Apple comes after Android (R99).

**From the reviews of T-109:** this ticket also owns `server/Game.Server/StoreNotices/AppleDoor.cs`; `LinkEnding/README.md` line 42 and `LinkEnding/AppleNotices.cs` line 28 still say that T-109 brings the door.
