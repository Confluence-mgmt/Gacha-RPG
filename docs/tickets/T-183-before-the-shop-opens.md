## T-183 Loose ends of the packs and the limit, before the shop opens

**User:** My limit holds whatever I do, and nothing I paid for is lost without a word

**Lane:** serial

**Read:** This file, `docs/tickets/T-110*.md`, `docs/tickets/T-115*.md`, `server/Game.Server/Packs/README.md`, `server/Game.Server/Purchases/README.md`, R11, R59, R88

**Borrows:** What T-104, T-105, T-108, T-110 and T-115 built

**Owns:** `server/Game.Server/Packs/`, `server/Game.Server/Purchases/`, `server/Game.Server/Refunds/`, `server/Game.Server/StoreApple/`, `client/Assets/Game/Purchases/`, `docs/FOR_THE_LAWYER.md`

**Stays out of:** the shop on screen (T-114), the stores' notices (T-109), prices and amounts

**Blocked by:** T-109, T-110, T-111, T-112, T-114, T-115

**Done when:**
1. Two windows of the same pack under one limit can never be paid beyond it: an old start counts until it is cancelled or over → `SpendingLimitTests.TwoWindowsOneLimit`
2. An unused paid ticket is named before a deletion and on the card that chooses an account → `PackTests.TheTicketIsNamed`
3. The chosen ticket holds no chance: the first Luck is fixed and said before the purchase; a hero who has all breaks says that he comes as tokens → `PackTests.NoChanceInTheTicket`
4. A purchase that is held stands once in the list, never also as "not paid" → `MyPurchasesTests.HeldStandsOnce`
5. The limit can be typed on a keyboard with other digits → `LimitPageTests.OtherDigits`
6. The mail of a refund says that days of the card or the ticket are gone, also for a part refund → `RefundMailTests`
7. Migrations that lock busy tables wait shortly and try again instead of standing in a deadlock → `MigrationTests.ShortWaits`
8. Every break the reviewers of PR 217, PR 220, PR 221 and PR 225 found unnoticed has a test. Only partly proven: the ten that could still be found have tests, the rest of those lists is lost (28 December)
9. Support can look up and give a held purchase of Apple too: `CheckKnownAsync` and `FindOrderAsync` in `AppleStore` → `AppleDeskTests`
10. The list of held purchases shows the newest first in pages, and one the store calls over can be closed, with the reason in the log → `HeldListTests`
11. The words of support fit: a deleted account, a crash, a held purchase whose refund was known before → `DeskWordsTests`
12. Who owes crystals after a refund cannot buy another direct pull, refund it, and so on: decide with the numbers of T-108, and write the ruling's proposal → `DirectPullTests.OwedAndAgain`

**Must-hold:** 1, 2, 3, 9

**Notes:** Nothing of this can happen while buying is closed in `config/regions.json`. Strict (R11). The lawyer list gets: card days and ticket end with the account, no second Starter Pack after a refund.

**From the review of T-119:** a test for a key that becomes readable again just before "Start a new account" (`DeviceAccount.StartAnew`).

**From the reviews of T-109, T-111 and T-114:** tests for a wrong clock in `PurchasesService` and `SupportPurchases` and for the words of `NotKnownYet`; `NoticeJob.BookAsync` closes a notice on every `FailedPrecondition`, it should only do so for `NotGood`; `WatchAsync` locks every notice without a player at each look; Apple's `CheckKnownAsync` is done already, only `FindOrderAsync` is left; for a pull that was rolled the desk says "given, with 0 crystals"; in the shop: labels of one table in different sizes, "You choose one of these" belongs higher, the pile of 300 spills over its edge, the plus floats loose.
