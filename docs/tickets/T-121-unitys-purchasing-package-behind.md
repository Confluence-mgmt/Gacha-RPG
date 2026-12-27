## T-121 Unity's purchasing package behind our interface

**User:** The real store window opens in the app

**Lane:** serial

**Read:** `docs/PURCHASES_AND_LINKING.md` 2.3; T-113; the documentation of the package; R24

**Borrows:** Unity IAP `com.unity.purchasing` 5.6.2 or the newest then; its sample for checks on an own server

**Owns:** `client/Assets/Game/UnityStore/`, `client/Packages/manifest.json`, `client/Packages/packages-lock.json`

**Stays out of:** the flow of T-113, the server, all parts for web shops and payment outside the stores

**Blocked by:** T-113 and decision 1 of the founder

**Done when:**
1. The package is pinned and nothing in the game but this folder uses it → `UnityStoreTests.OnlyHere`
2. All cases of T-113 run against the package's own test store in the editor → `UnityStoreTests.SameCasesAsOurStandIn`
3. The app waits for our server before it confirms; "already closed by the server" counts as done → `UnityStoreTests.ConfirmsLast`
4. Our purchase id goes into the purchase on both platforms → `UnityStoreTests.CarriesOurId`
5. The Android build contains Google Billing 8 or newer → `UnityStoreTests.BillingIsNewEnough`
6. Advertising ids are refused before the first purchase; the analytics parts that can be switched off are off → `UnityStoreTests.NoAdvertisingIds`
7. Its instructions for AI agents are in no folder of the project, and the lint refuses them → `UnityStoreTests.NoAgentInstructions`

**Must-hold:** 1, 2, 6

**Notes:** Taking the package means accepting Unity's terms, so no agent adds it before the yes. The report lists what the package really sends in a test purchase, seen with a listener on 127.0.0.1, for the privacy text. If the answer to decision 1 is "own bridges", this ticket becomes two: one over StoreKit 2, one over Google Billing 9, behind the same interface. Strict review (R11).
