## T-182 Small gaps from the reviews are closed

**User:** Faults that a reviewer could plant unnoticed are noticed from now on

**Lane:** serial

**Read:** This file, `docs/handoff/followups.md`

**Borrows:** The lists of the reviewers

**Owns:** `server/Game.Server.Tests/PlayerNames/`

**Stays out of:** what other running tickets change: `client/Assets/Game/BattleOverlay/`, `client/Assets/Game/Impact/`, `client/Assets/Game/Effects/`, `server/Game.Server/Purchases/`, `tools/art/`, `client/ci/`, `tools/validator/` (T-146 takes that section)

**Blocked by:** T-133, T-176, T-177
**Done when:**
1. Each line of these sections of `followups.md` is either repaired with a test that was red first, or already repaired, or named with the reason why not: "From the last review of PR 174", "From the last review of PR 176", "From the review of PR 187" → the tests named in the report
2. `StoreClosingTests.ABrokenStoreDelaysNoOther` no longer depends on how fast the machine is, with the cause named, not with a longer wait → 50 runs under load
3. Every PNG under a `Resources` folder of the client has a rule that says it is a flat picture, and a new folder without one is red → `ArtImportTests.EveryPictureHasARule`

**Must-hold:** 1

**Notes:** Many lines are perhaps done by T-129 to T-133 and T-176: look before you build. Never weaken a test.
