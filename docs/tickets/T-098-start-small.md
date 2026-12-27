## T-098 First start: what the last review left over

**User:** Nobody gets stuck on the start page after deleting an account, and nothing of the old account stays on the phone

**Lane:** parallel

**Read:** This file, `client/Assets/Game/Boot/README.md`

**Borrows:** T-089

**Owns:** `client/Assets/Game/Boot/` `client/Assets/Game/Impact/Logic/` `client/Assets/Game/Results/Logic/` `client/Assets/Game/BattleOverlay/Logic/CardPanel.cs` `client/Assets/Game/BattleOverlay/Logic/Numbers.cs`

**Stays out of:** the server

**Blocked by:** T-089, T-029

**Done when:**
1. Files of a deleted account that cannot be removed: after three tries the player goes on, the note stays, later starts clean up. Start that ignores leftover files is noticed → `StartFlowTests.LeftoverFilesStopNobody`
2. After a deletion the counts of cut-ins already seen are gone, on the phone and in memory, and the setting stays → `StartFlowTests.TheCountsOfCutInsGo`
3. On the last day the page says that the account is to be deleted on that day, not that it was → `StartFlowTests.TheLastDayIsStillAhead`
4. A session that ends beside a deletion nobody is sure of keeps the waiting age answer → `StartFlowTests.AnUnsureDeletionKeepsTheAnswer`
5. When the account goes, the kept result of its last fight is emptied from memory too (`ResultKeeper`); already out of reach, but there until the app closes → `StartFlowTests.TheOldFightLeavesTheMemory`

**Must-hold:** 4

**Notes:** Found in the last review of T-089 (PR 122). Before the first real player.

**From T-076 (27 December):** The words True Arts and Super Arts on a ready card are plain white; the reference has an emblem that blazes, and the blind judge called this our weakest place in the fight. `BattleOverlay/Logic/CardPanel.cs:119` and `:126` set picture and color themselves, so the look cannot do it alone. A damage number that fades loses its dark rim (`BattleOverlay/Logic/Numbers.cs:121`): keep it readable, then let it go quickly. The five signs still cover the collar on a card (`CardPanel.cs:54`).
