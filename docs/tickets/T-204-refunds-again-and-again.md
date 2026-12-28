## T-204 Refunds again and again, before the shop opens

**User:** Nobody gets pulls for nothing by asking for the money back over and over, and an honest refund stays easy

**Lane:** serial

**Read:** This file, `docs/tickets/T-183*.md`, `docs/PURCHASES_AND_LINKING.md`, rulings on refunds and debts in `docs/RULINGS.md`

**Borrows:** The purchase book, the debt of refunds, the desk of T-112

**Owns:** `server/Game.Server/DirectPulls/`, `server/Game.Server/PurchaseDesk/`, `server/Game.Server.Tests/DirectPulls/`, `server/Game.Server.Tests/PurchaseDesk/`

**Stays out of:** the real stores, opening the shop

**Blocked by:** T-183

**Done when:**
1. The loop is closed for all buying: pull, refund, buy packs until the debt is paid, refund the packs, pull again. In the attack of 28 December four rounds gave 44 pulls and all money went back, by crystal packs alone too. After a number of refunds in a time (both in the config) buying pauses, with a plain sentence and the way to support; first refunds change nothing → `RefundLoopTests.FourRoundsGiveNothing`
2. A refund that we made ourselves (Google's source 1 with reasons 0, 2 and 3; ours at the desk) does not count against the player, every other one does (R109), also one after a purchase we failed to acknowledge; support can lift the pause → `RefundLoopTests.OnlyAskedRefundsCount`
3. A purchase closed because the store forgot it has words of its own, for the player and at the desk: no refund is claimed that was not made → `DeskWordsTests.ForgottenIsNotRefunded`
4. A closed purchase is not counted as "Held for support" → `PurchaseNumbersTests.ClosedIsNotHeld`
5. Noticed by a test: refund of a pull that came as crystals, card days ready but not taken, a part that came back in pieces, Apple's order question for large answers, closing only what is still open, a lock wait of 500 ms; and from the second review of T-183: the Luck line at Luck 0, tokens of units outside the pack, two token counts under one number, sandbox purchases in the count of held ones, days not taken in the deletion warning after a part refund
6. `DirectPulls/README.md` no longer says that a pack gives nobody a way round
7. An app that does not know the ticket warning (key 9) can still delete an account with an unused ticket, or is told to update first → `DeletionTests.OldAppWithATicket`

**Must-hold:** 1, 2, 3

**Notes:** Strict review (R11). The number of refunds and the time are proposed by the builder with a reason; the person confirms them before T-127. From the attack on PR 258. For large tables later: `NOT VALID`, then `VALIDATE CONSTRAINT`.
