# Purchases at Apple

Apple behind the book of purchases (`Purchases/IStore.cs`). A phone brings Apple's signed text. It only says **which** purchase it is, and only if Apple signed it. **What counts is what Apple says about that one now.**

1. `AppleSignature`: three parts, `ES256`, three certificates that lead to the root in this folder and carry Apple's two marks, all good on the day of the signature, then the signature itself.
2. `AppleTransaction.KeyOf`: our app, real or sandbox, the number.
3. `AppleApi.GetAsync` asks Apple (Get Transaction Info) at the address of that side. The answer goes through 1 and 2 again, this time with certificates that are good today, and must be about the same purchase.
4. `AppleTransaction.Read` and `ToPurchase`: product, amount, our id, refund.

| What happens | The book hears |
|---|---|
| Not signed by Apple, another app, something else that Apple signs, a test in Xcode | null: `purchases_not_good`, Apple is not asked. The log says which check failed |
| Paid | `Paid` |
| Refunded in full; shared by the family or a group; restored or renewed (another original number) | `Over`: nothing is given |
| **A part was refunded** | `Paid` with `PaidBack`. The book gives all of it, and `Refunds/` takes that share again |
| Sandbox | `Sandbox` in the key. The book gives it only to testers |
| Apple is slow, down, does not know it, answers 401, 429, or anything that its pages do not describe | An error, so it stays open: `purchases_store_away`, and the app brings it again |

- **An honest purchase is never called forged because Apple stumbles.** Only what the phone brought can be "not good". That includes 404: Apple's page says not to give anything then, and that it can happen for numbers that it knew before.
- **429:** that question is left alone until the moment in `Retry-After` (Apple writes milliseconds since 1970), ten minutes at most, a minute if there is none.
- **Finish** is any answer of success. Apple does not promise that a second one is harmless (T-122). If it were an error, `ClosingJob` would go on trying and ring the alarm, and no player would notice.
- **Revoked certificates are not looked up** (OCSP; in Apple's library a choice). Whoever stole a key of Apple would still have to name a purchase that Apple itself confirms, over a connection of its own.
- **An order number** (`AppleApi.OrderAsync`, Look Up Order ID) is for support. Status 1: Apple knows no such order in our app. Status 0 without a list, or another status, is no answer. Only at the address of the real purchases: Apple's page says that the sandbox does not have it, so it cannot be tried before the first real purchase (T-122).
- **Notices, and the histories of Apple** (`AppleApi.NoticesAsync`, `RefundsAsync`): `StoreNotices/README.md`. They have the same signature: `AppleSignature.Read`.

## Settings

All empty, as today: Apple is off, nothing can be started there. Some but not all: the server does not start.

| `StoreApple__` | |
|---|---|
| `BundleId` | The bundle id of the app |
| `IssuerId`, `KeyId` | From App Store Connect, no secrets |
| `PrivateKey` | **Secret.** The whole text of the `.p8` file with its line breaks. Only from the secret store into this environment variable |
| `Address`, `SandboxAddress`, `Root` | Leave them empty. They are for a stand-in, and whoever plays Apple can give crystals to everybody. A server with one does not start, unless `ASPNETCORE_ENVIRONMENT` is `Development`, and then only on `127.0.0.1` |

**What the owner makes at Apple later** (T-122): the paid programme with the signed Paid Applications Agreement; the app with its bundle id; the products of `config/money.json` as **consumables** with the same ids; then in App Store Connect, Users and Access, Integrations, **In-App Purchase**: one key. Its `.p8` file can be downloaded once. It goes straight into the secret store and never through a chat or a file here. A key of the kind "App Store Connect API" is another one.

## Where it stands

Read on 28 December 2026, under `developer.apple.com/documentation/appstoreserverapi/`:

- `jwstransaction`, `jwsdecodedheader`, `x5c`: ES256, the three certificates and the mark of the middle one. `jwstransactiondecodedpayload` and the pages of its fields: "tolerate unknown fields".
- `get-transaction-info`, `finish-transaction`, `error-codes`, `transactionidnotfounderror`, `identifying-rate-limits`, `look-up-order-id`, `orderlookupresponse`, `orderlookupstatus`. `app-store-server-api-changelog`: 1.26, and the host names since 5 May 2026.
- `generating-json-web-tokens-for-api-requests`: the token.
- The order of the checks and the mark of the signer (`1.2.840.113635.100.6.11.1`): Apple's own library for Python, 4.0.0, `signed_data_verifier.py`, MIT. Read, not copied.
- `AppleRootCA-G3.cer`: `https://www.apple.com/certificateauthority/AppleRootCA-G3.cer`, linked from Apple PKI. SHA-256 `63343abfb89a6a03ebb57e9b3f5fa7be7c4f5c756f3017b3a8c488c3653e9179`, good until 30 April 2039. If Apple ever changes its root, every purchase is "not signed by Apple" in the log until the new one is here.

The tests play Apple on `127.0.0.1` with certificates made at run time. They prove that we follow the pages, not that the pages are right: that is T-122.
