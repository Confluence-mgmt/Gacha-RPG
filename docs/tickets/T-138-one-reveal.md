## T-138 A summon is shown once, and no news gets lost

**User:** Sees each summon exactly once, however he moves through the menus, and always hears when an old fight was closed

**Lane:** parallel

**Read:** This file, `client/Assets/Game/SummonScreens/README.md`, `client/Assets/Game/Menu/README.md`, `client/Assets/Game/Quests/README.md`

**Borrows:** `MenuPage.Stands` and `Covered` of T-101, `PullsBefore` of T-080

**Owns:** `client/Assets/Game/SummonScreens/Logic/BannerView.cs` `client/Assets/Game/SummonScreens/Logic/PullsBefore.cs` `client/Assets/Game/Quests/Logic/QuestFight.cs` and their tests

**Stays out of:** `server/`, `sim/`, `config/`

**Blocked by:** T-101

**Done when:**
1. Going on and back while a pull is under way shows it once, whichever answer comes late, also after the app was away → `BannerViewTests.ShownOnce`
2. If the answer to Battle says that an older fight was closed and its energy came back, the player reads it, at the latest when he is back → `PrepareTests.TheNewsWaits`
3. The four lines that no test held after T-101 (`Leaves` kept at Retry, `Waits`, `_later`, the last check in `PullsBefore`) are held or gone → report, with each line broken once

**Must-hold:** 1

**Notes:** Found by the review of T-101. In `BannerView.Pull` the page loads itself a second time (`_later`) after coming back, so two `PullsBefore.ShowAsync` run side by side; the reviewer's proposal is `if (Stands && !PullsBefore.Open(...)) _later = true;` and a look whether the memory still holds the pull right before `Open`. Whether a covered banner should let go of its pictures is measured on a phone first.
