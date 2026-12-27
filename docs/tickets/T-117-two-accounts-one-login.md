## T-117 Two accounts, one login: server

**User:** If I already have an account, I see both and choose. Nothing disappears behind my back

**Lane:** serial

**Read:** `docs/PURCHASES_AND_LINKING.md` 3.7; T-116; `server/README.md` (locks on two players); spec 18.3

**Borrows:** The usual window of mobile games, "progress on this device or in the account", but without overwriting

**Owns:** `server/Game.Server/AccountChoice/`, `server/Game.Server.Tests/AccountChoice/`, `shared/Game.Contracts/AccountChoice/`, `server/Game.Server/Migrations/<number>_account_choice.sql`

**Stays out of:** merging anything

**Blocked by:** T-116

**Done when:**
1. The call shows both accounts: name, rank, strongest units, crystals paid, free and owed, last played; the other one only after its login is proven → `AccountChoiceTests.ShowsBoth`
2. "Go on with the other" gives this phone a way into it and changes nothing in either account: every table is compared before and after → `AccountChoiceTests.NothingMovesOrMerges`
3. "Stay here" and closing the app leave everything as it was → `AccountChoiceTests.DoingNothingIsSafe`
4. The choice names the two accounts that were shown; if one changed hands meanwhile it is refused and shown anew → `AccountChoiceTests.OnlyWhatWasShown`
5. The account set aside opens again with its own secret from this phone → `AccountChoiceTests.WayBack`
6. An account set aside with bought crystals or a running card is named in the answer, so that the app can warn → `AccountChoiceTests.WarnsAboutBoughtThings`
7. Two players are locked in one statement in the order of their ids; two crossing choices never block each other → `TwoPlayersTests.NoDeadlock`, many runs
8. A login cannot be pulled away from its account by any call → `AccountChoiceTests.NoTakingAway`

**Must-hold:** 1, 4

**Notes:** Brings the change on two players into `ChangeHandler`, as `server/README.md` foresees: list those lines. Strict review (R11).
