## T-106 Purchases of Apple are checked

**User:** A forged iPhone purchase gives nobody crystals

**Lane:** parallel

**Read:** `docs/PURCHASES_AND_LINKING.md` 2.1, 3.1, 3.8; the interface of T-105; Apple's pages on the signed transaction and on the server API

**Borrows:** The checking steps of Apple's own server libraries (Swift, Java, Python, Node), written anew with .NET's own certificate and ECDSA classes

**Owns:** `server/Game.Server/StoreApple/`, `server/Game.Server.Tests/StoreApple/`

**Stays out of:** `server/Game.Server/Purchases/`, notices, the app

**Blocked by:** T-105

**Done when:**
1. A good signed purchase passes; one changed byte, a foreign root, an expired or wrong certificate, another algorithm or "none", another app id: refused → `AppleProofTests.RefusesEveryForgery`, one case for each
2. After the signature the server asks Apple about the transaction and believes that answer, so a purchase refunded meanwhile gives nothing → `AppleProofTests.AsksApple`
3. Product, amount, our id, sandbox or real and refund fields are read; unknown fields do no harm → `AppleProofTests.ReadsTheFields`
4. Slow, down, too many questions, nonsense: the purchase stays open and is tried later, nothing is lost or given → `AppleCallsTests.AStoreThatFails`
5. The server can finish a transaction, and twice does no harm → `AppleCallsTests.Finishes`
6. A production server does not start with a stand-in address or root → `AppleSettingsTests.NoStandInOutside`
7. Keys come only from the secret store and never appear in a log, an error or an answer → `AppleSettingsTests.KeysStaySecret`

**Must-hold:** 1, 2, 4

**Notes:** The stand-in of Apple's API and the certificate chain are made at run time in the test project (R34). Apple's public root certificate is a file with a source: row in `docs/BORROWED.md`. New host names since 5 May 2026. What only the real sandbox can show stands in T-122. Strict review (R11).

From the closing review of T-105: never return `Waits`. Finish is `POST /inApps/v1/transactions/{id}/finish`, the sandbox has its own host. Apple does not promise that a second call is harmless: test it in T-122. A production server refuses a stand-in store: this ticket builds and tests that.
