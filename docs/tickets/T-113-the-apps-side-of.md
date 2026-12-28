## T-113 The app's side of a purchase

**User:** I am never left wondering whether my money is gone

**Lane:** parallel

**Read:** `docs/PURCHASES_AND_LINKING.md` 3.1, 3.5, 3.8; `client/Assets/Game/Net/` (waiting requests); `client/Assets/Game/Boot/README.md`; contracts of T-105

**Borrows:** The order of both makers: listen first, deliver what is unfinished, close last

**Owns:** `client/Assets/Game/Purchases/`

**Stays out of:** screens (T-114), Unity's package (T-121), the server

**Blocked by:** T-105

**Done when:**
1. The app closes a purchase at the store only after our server has booked it → `PurchaseFlowTests.ClosesLast`
2. The app is killed at each step in turn: at the next start everything unfinished is delivered, and arrives once → `PurchaseFlowTests.KilledAnywhere`
3. Waiting, then approved, declined or run out, also while the app is closed → `PurchaseFlowTests.WaitingEnds`
4. Cancelled, no store, no network, server down, refused by the gate: each ends in a clear state with a text, and none promises crystals → `PurchaseFlowTests.EveryEndHasAText`
5. Two quick taps start one purchase; a pack that waits cannot be started again → `PurchaseFlowTests.NoSecondStart`
6. An unfinished purchase of another account on this phone goes to the player of its id, and the screen says so → `PurchaseFlowTests.OtherAccount`
7. The country of the store account is sent before the first start (`SayCountry`) and is not kept on the phone → `PurchaseFlowTests.SaysTheCountry`
8. No token or signature is written to a log or a file → `PurchaseFlowTests.WritesNoSecrets`

**Must-hold:** 1, 2, 4

**Notes:** Plain C# behind an interface for the store, with a stand-in that plays all cases. The stand-in is not in a release build. Google forbids keeping the country it reports: line 7 needs a look at what the server stores (three days today), noted for T-123. Strict review (R11).

From the strict review of T-105: Apple says `.pending` without a transaction; the app then calls "this start waits" (added in T-105), so that the start is held as long as a parent may take.

If a parent declines on Apple, Apple tells the server nothing: the pack and its part of the monthly limit stay blocked until the 72 hours of T-105 end. The app says so in plain words ("waiting for a parent, until <time>") and offers the other packs.

From the closing review of T-105: call `SayPurchaseWaits` at once on `.pending` and repeat it until it is answered, a new request id after each answer; after `startOpenMinutes` it silently does nothing, so read `Waits` in the answer. Only for Apple (Google delivers its waiting purchase; saying it there blocks cancelling for 72 hours). Never finish a purchase with `MoneyBack` or `Held`.
