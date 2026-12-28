## T-119 "Move the account" and "I already have an account"

**User:** I find in the menu how to save my account, and on a new phone how to get it back

**Lane:** serial

**Read:** `docs/PURCHASES_AND_LINKING.md` 3.6, 3.7; `client/Assets/Game/MenuPages/`, `client/Assets/Game/Boot/README.md`, `client/Assets/Game/Net/Logic/DeviceAccount.cs`; contracts of T-116 to T-118

**Borrows:** The start screens of other mobile games; the makers' rules for their buttons

**Owns:** `client/Assets/Game/MoveAccount/`, `client/Assets/Game/Net/Logic/DeviceAccount.cs`

**Stays out of:** the native sign-in (T-120), the server

**Blocked by:** T-116, T-117, T-118, T-098, T-100

**Done when:**
1. The menu page shows what is linked, links, unlinks, and signs out other phones → `MoveAccountTests.EachState`
2. "I already have an account" stands at the first start before a guest account exists; cancelling goes on as a guest → `FirstStartTests.NoGuestLeftBehind`
3. With two accounts both are shown side by side, no choice is marked, and switching asks once more with the bought crystals that stay behind → `TwoAccountsTests.NothingByAccident`
4. The key of the account set aside stays safe on the phone, and the menu offers the way back; a crash in the middle of switching loses neither key → `TwoAccountsTests.NoKeyIsLost`, killed at each step
5. After switching nothing of the old account is left on screen or in waiting requests → `TwoAccountsTests.NothingLeaksOver`
6. Under 13 the page is not there → `MoveAccountTests.NotForChildren`
7. Deleting with a link asks for the sign-in again → `MoveAccountTests.DeletionAsksAgain`
8. On an iPhone, Apple's button is at least as large and as high as Google's → `MoveAccountTests.AppleIsEqual`
9. After some days of play the app reminds once, kindly, that an unlinked account is lost with the phone → `MoveAccountTests.RemindsOnce`

**Must-hold:** 1, 2, 4

**Notes:** Uses the kept text `menu_pages.button.linking`. Waiting requests belong to an account: `AccountPlaces` gets the new places. A few lines in `Boot/` and `MenuPages/`: list them. Strict review (R11), because of line 4. From the review of T-117: the app must make a truly fresh secret for `GoOn`; one the server remembers as a teenager's is answered with `account_choice_changed` each time. From the review of T-082: `ResendWaitingAsync` in `client/Assets/Game/Net/Logic/GameConnection.cs` must stop as soon as another player is signed in; today the remaining waiting requests of the old player go out under the new token (tiny window). With a test.

**From the review of T-118:** words for: how to end a link by hand (`LiveLinks`), news kinds 4 and 5, `OnlyThisPhone`, `EndLogin`, "ended by support", a deletion taken back.
