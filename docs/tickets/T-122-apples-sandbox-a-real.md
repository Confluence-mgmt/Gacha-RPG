## T-122 Apple's sandbox: a real purchase and a real refund

**User:** Buying and refunding work on a real iPhone, not only against our stand-in

**Lane:** serial

**Read:** T-106, T-109, T-121; Apple's pages on the sandbox

**Borrows:** Apple's sandbox, its test for Ask to Buy and for interrupted purchases, its test notice

**Owns:** `server/Game.Server.Tests/StoreAppleReal/`, `docs/stores/apple.md`

**Stays out of:** opening the shop for players

**Blocked by:** T-109, T-114, T-121, T-008, T-009, the founder's Apple account with signed Paid Applications Agreement, bank and tax forms

**Done when:**
1. All products of `config/money.json` exist at Apple with the same ids and prices, checked by asking Apple → `AppleRealTests.ProductsAgree`
2. On an iPhone: purchase, app killed after paying, Ask to Buy approved and declined, interrupted purchase, no network. Each arrives once or not at all; recorded with pictures → `AppleRealTests.BookedPurchasesAgree` compares our book with Apple's answer
3. A real sandbox refund and a refund taken back arrive as notices and through the nightly job → `AppleRealTests.RefundArrives`
4. Apple's test notice reaches the public address → `AppleRealTests.TestNotice`
5. Every difference between our stand-in and Apple becomes a case of the stand-in → `AppleProofTests.LearnedFromTheRealStore`

**Must-hold:** 1, 2, 4

**Notes:** Tests that need Apple run on demand, not in `check.sh`. The founder makes keys and puts them into the secret store; they never pass through a chat or a file. Strict review (R11).
