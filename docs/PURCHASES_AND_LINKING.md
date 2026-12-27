# Plan: buying crystals with real money, and linking an account to Apple or Google

27 December 2026. Plan only: nothing in the repo was changed, nothing was built or tested. Ticket numbers T-103 to T-127 are placeholders; the orchestrator gives the final ones and the numbers of the migrations.

**The short of it**
- Nineteen tickets need no store account. Eighteen can be built now against stand-ins of our own; one of the nineteen (T-121, Unity's package) waits for a yes of the founder.
- Six tickets need the founder's Apple and Google accounts, a public server or the lawyer. The shop for money stays closed in `config/regions.json` until the last one, T-127.
- Two things in the repo do not fit the spec yet: our wallet forbids the balance below zero that spec 18.2 asks for (T-104), and the server has no door that Apple could send a notice to (T-109).

---

## 1. What is decided, what exists, what is missing

### 1.1 Decided already

| What | Where |
|---|---|
| Purchases go through Unity IAP 5 and are verified on our server with Apple and Google | `docs/GACHA_RPG_SPEC.md` 3.2 |
| The server decides everything of value; nothing is granted twice; no balance number in code; the odds shown are the odds rolled | spec 2, laws 1, 4, 5, 6; `docs/MUST-HOLD.md` 4, 5 |
| Nothing is sold in the first session | spec 5.1 |
| Paid and free crystals have identical odds, and are counted apart | spec 9.4, 11.1 |
| Six packs, $1.99 for 5 to $99.99 for 300 crystals; the first purchase of each size gives double | spec 11.4 |
| Direct buy on every banner: a pull $1.99, 10+1 $19.99. Monthly Card $4.99: 10 crystals now, 2 a day for 30 days. Starter Pack $4.99, once: 30 crystals, a 5★ choice ticket, materials | spec 11.4 |
| Table `purchases`, calls `VerifyPurchase` and `LinkAccount` | spec 17.2, 17.3 |
| Same purchase twice gives once; a fake gives nothing; a refund removes the crystals, the balance may go below zero and spending stops until repaid, units are never deleted; no keys in the repo | spec 18.2, tests 1, 2, 3, 8 |
| Guest by default. If the login already has progress: show both, the player chooses, never merge or overwrite silently. Deletion inside the app | spec 18.3 |
| Under 13: guest only, no link, no purchases. Monthly spending limit for everyone. Paid random items off per country. Not in Brazil, Belgium, Netherlands at launch. Rating 16+. Age signals of the stores where offered | spec 18.4 |
| **No purchase with real money under 16**, one config value opens it at 13. Deletion after 14 days or at once | `docs/RULINGS.md` R46, `QUESTIONS.md` 5 |
| Purchase finished while the app was closed: granted at the next start. Store down: clear message. Deletion with crystals left: warning | spec 23 |
| Finish line: the eight tests pass, and a real sandbox purchase and refund work on both platforms. Store accounts and forms are the founder's | spec 20 (Phase 7), 22.2 |
| Strict review for wallet, purchase and account; public repo, no keys; test keys put together at run time; one form for refusals; at most about 60 files a PR | R11, R12, R34, R51, R65 |
| Screens follow the recording; what we lack gets no button | R59 |

`docs/DESIGN_ADDON.md` corrects nothing about purchases or accounts (C1 to C8). It adds that the shop also opens from the crystal counter (5.3).

### 1.2 What exists

| What | Where |
|---|---|
| Wallet with `crystals_paid` and `crystals_free`, free ones spent first, append-only ledger, nightly proof. `GivePaidCrystalsAsync` stands ready "only for the purchases of Phase 7" | `server/Game.Server/Wallet/` |
| Gate for age, country, deletion and monthly limit: `StartAsync`, `PaidAsync`, `CancelAsync`, `RefundAsync`; table `privacy_purchases` (counts for the limit, **not** a book of purchases) | `server/Game.Server/Privacy/PlayerSpending.cs`, `SpendingBook.cs`, `AccessTable.cs` |
| `purchase` and `paid_pull` closed "until phase 7"; `linking` open from 13 | `config/regions.json` |
| Calls `SayCountry`, `SetSpendingLimit`, `GetPrivacy`, `DeleteAccount`, `KeepAccount`, `ExportData` | `shared/Game.Contracts/Privacy/IPrivacyService.cs` |
| Guest login with a 32-byte secret in Keychain or Keystore; one row for each way in | `server/Game.Server/Accounts/`, `Migrations/0001_accounts.sql`, `client/Assets/Game/Net/` |
| Changes: one transaction, request id, jobs | `server/README.md`, `RunForJobAsync` |
| Shops for earned currency only | `server/Game.Server/Shops/`, `config/shop.json`, `client/Assets/Game/ShopScreens/` |
| Admin page with player panels, daily numbers, gifts, log | `server/Game.Server/Admin/` |
| Free places kept: "Move the account" in the menu, two head buttons and a banner in the shop | `client/Assets/Game/MenuPages/`, `client/Assets/Game/ShopScreens/README.md` |
| Many questions for the lawyer | `docs/FOR_THE_LAWYER.md` |

### 1.3 Missing or not fitting

1. **The wallet cannot go below zero.** `Migrations/0002_wallet.sql` has `CHECK (amount >= 0)`; spec 18.2 test 3 demands the opposite. Merged migrations are never edited, and a test refuses later ones that name the wallet. Way out: owed crystals in a table of their own (T-104).
2. No price list for money in `/config`, no book of purchases, no check with Apple or Google, no refunds, no job that catches up.
3. **No plain web door.** The server speaks only MagicOnion; Apple sends notices to an HTTPS address.
4. No card, starter pack or direct buy on the server.
5. No link to Apple or Google, no way in on a new phone, no way to sign out a lost phone. Today a lost phone is a lost account.
6. The lock on two players at once, which linking needs, is described in `server/README.md` but not built.
7. App: no purchase flow, no page for the spending limit (the call exists, no app code uses it), `SayCountry` is never sent, no store package.
8. No web page for asking for deletion, which Google wants.

---

## 2. Facts from the makers' own pages

All read on 27 December 2026. "No date" means that the page shows none.

### 2.1 Apple

| Fact | Source |
|---|---|
| Bought currency may not expire; restorable purchases need a restore way; the odds of each type of item must be shown before the purchase (3.1.1) | [Review Guidelines](https://developer.apple.com/app-store/review/guidelines/), last updated 16 Oct 2026 according to a search result |
| 4.8: an app that uses Google Sign-In for the main account must also offer an equal login that takes only name and email, lets the user hide the email and collects nothing for ads without consent. Sign in with Apple fits. Whether a game with optional linking could avoid this is not said; we offer Apple anyway | same page |
| 5.1.1(v): deletion inside the app; a way to revoke social network credentials; "may not store credentials or tokens to social networks off of the device" | same page |
| StoreKit 2: a transaction stays unfinished until `finish()` and comes again at each start. A purchase that waits is `.pending` and arrives later in `Transaction.updates`. `appAccountToken` is a UUID of ours inside the signed purchase | [updates](https://developer.apple.com/documentation/storekit/transaction/updates), [unfinished](https://developer.apple.com/documentation/storekit/transaction/unfinished), [appAccountToken](https://developer.apple.com/documentation/storekit/transaction/appaccounttoken), no date |
| App Store Server API 1.26 (16 Dec 2026). **A server can finish a transaction itself** since 1.20 (13 Apr 2026). Partial refunds carry a percentage since 1.19 (10 Dec 2025). New host names since 5 May 2026: `api.storekit.apple.com`, `api.storekit-sandbox.apple.com` | [changelog](https://developer.apple.com/documentation/appstoreserverapi/app-store-server-api-changelog) |
| Get Refund History returns all refunds of a customer, 20 a page; Get Notification History returns missed notices | same documentation |
| Notifications V2: `ONE_TIME_CHARGE`, `REFUND`, `REFUND_REVERSED`, `REFUND_DECLINED`, `CONSUMPTION_REQUEST`, `REVOKE`, `RESCIND_CONSENT`, `TEST`. V1 is deprecated. Repeats after 1, 12, 24, 48 and 72 hours, in production only; sandbox sends once | [notificationType](https://developer.apple.com/documentation/appstoreservernotifications/notificationtype) |
| A question about use before a refund (`CONSUMPTION_REQUEST`) is answered within 12 hours, and only with the consent of the customer | [Send Consumption Information](https://developer.apple.com/documentation/appstoreserverapi/send-consumption-information) |
| Apple's server library exists for Swift, Java, Python and Node, **not for .NET** | [page of the library](https://developer.apple.com/documentation/appstoreserverapi/simplifying-your-implementation-by-using-the-app-store-server-library) |
| Sandbox needs the paid programme, the signed Paid Applications Agreement, products in App Store Connect and sandbox accounts. TestFlight always buys in the sandbox | [sandbox](https://developer.apple.com/documentation/storekit/testing-in-app-purchases-with-sandbox) |
| StoreKit Testing in Xcode needs no products in App Store Connect, but a Mac; it signs with a certificate of its own | [Xcode](https://developer.apple.com/documentation/xcode/setting-up-storekit-testing-in-xcode) |
| Ask to Buy: the parent has 24 hours, after that the child asks again | [support page](https://support.apple.com/en-us/105055), 14 Sep 2026 |
| Players ask Apple for a refund, not us; an answer usually in 24 to 48 hours | [support page](https://support.apple.com/en-us/118223), 17 Sep 2026 |
| Deletion: guest accounts too; Sign in with Apple tokens must be revoked; a later date is allowed if deletion at once is offered as well | [offering deletion](https://developer.apple.com/support/offering-account-deletion-in-your-app/), © 2026 |
| Revoking needs a refresh or access token and `/auth/revoke`. Without a token: delete anyway and tell the player how to end it by hand | [TN3194](https://developer.apple.com/documentation/technotes/tn3194-handling-account-deletions-and-revoking-tokens-for-sign-in-with-apple), 3 Oct 2025 |
| Apple tells our server `consent-revoked` and `account-deleted` | [page](https://developer.apple.com/documentation/signinwithapple/processing-changes-for-sign-in-with-apple-accounts) |
| Age: Texas since 4 June 2026, California from 1 Jan 2027, Brazil; Declared Age Range API; `RESCIND_CONSENT` must be handled | [age assurance](https://developer.apple.com/support/age-assurance/) |

### 2.2 Google

| Fact | Source |
|---|---|
| **New apps need Billing Library 8 or newer** since 31 Aug 2026 (extension to 1 Nov 2026 is over). 8 lasts until 31 Aug 2027, 9 until 31 Aug 2028, each with an extension to 1 Nov | [deprecation table](https://developer.android.com/google/play/billing/deprecation-faq), no date |
| Newest: 9.2.1 (8 Dec 2026) | [release notes](https://developer.android.com/google/play/billing/release-notes) |
| Not acknowledged within three days: refunded and revoked. The three days begin when the purchase turns from PENDING to PURCHASED. Never grant or acknowledge while PENDING. A rejected purchase is refunded at once with `orders.refund` and `revoke=true` | [integrate](https://developer.android.com/google/play/billing/integrate) |
| `purchaseToken` is unique and is the key; `orderId` can be missing. Check the obfuscated account id. Consuming on the server also acknowledges. For refunds Google itself proposes a negative balance and limits until it is repaid | [security](https://developer.android.com/google/play/billing/security) |
| Server asks `purchases.productsv2.getproductpurchasev2`; notices `ONE_TIME_PRODUCT_PURCHASED`, `ONE_TIME_PRODUCT_CANCELED` | [lifecycle](https://developer.android.com/google/play/billing/lifecycle/one-time) |
| Real-time notices come through Cloud Pub/Sub, may come twice and only say that something changed. One-time products must be switched on. Test purchases can go to a topic of their own | [reference](https://developer.android.com/google/play/billing/rtdn-reference), [set-up](https://developer.android.com/google/play/billing/getting-ready) |
| The country of the player's Google account, asked through the billing library, **may not be stored** nor used to profile a player. Our server keeps the reported country for three days (`countryCountsDays`): to be settled in T-123 | [integrate](https://developer.android.com/google/play/billing/integrate) |
| A chargeback can bring a request to review; the answer is due in 24 hours | reference above |
| Voided Purchases API: only the last 30 days, 6,000 questions a day | [page](https://developers.google.com/android-publisher/voided-purchases) |
| Products can be made only after an app with the billing library is on a test track. Needed: developer account, payments profile, Cloud project, service account | [set-up](https://developer.android.com/google/play/billing/getting-ready) |
| Licence testers may install the app by hand and have cards that approve, decline, pay slowly and charge back. Test purchases that are not acknowledged are refunded after 3 minutes | [test](https://developer.android.com/google/play/billing/test/setup), [one-time](https://developer.android.com/google/play/billing/test/one-time) |
| Purchases can begin outside the app (promo codes, Play, Gemini). They may arrive without our id | [test](https://developer.android.com/google/play/billing/test) and its page on purchases outside the app |
| Odds must be shown before, and near to, the purchase. Currency may be used only in the app where it was bought | [Payments policy](https://support.google.com/googleplay/android-developer/answer/9858738), no date |
| Deletion: a way in the app **and** a web address | [page](https://support.google.com/googleplay/android-developer/answer/13327111), no date |
| Player refunds: within 48 hours perhaps through Google, later the developer decides; charges nobody knows of within 120 days | [page 1](https://support.google.com/googleplay/answer/15574908), [page 2](https://support.google.com/googleplay/answer/2479637), no date |
| Sign in through Credential Manager. Our server checks signature, `aud`, `iss`, `exp` and keeps `sub`, never the email as key | [Android](https://developer.android.com/identity/sign-in/credential-manager-siwg), [token](https://developers.google.com/identity/gsi/web/guides/verify-google-id-token) |
| Google Sign-In for iOS is at 10.1.0; the last version on CocoaPods, which is read-only since 2 Dec 2026 | [releases](https://developers.google.com/identity/sign-in/ios/release), no date |
| Age signals: Texas now, California and Brazil from January 2027 | [regions](https://developer.android.com/distribute/age-appropriate-experiences/regional-protections), no date |

### 2.3 Unity's purchasing package

| Fact | Source |
|---|---|
| 5.6.2 (4 Dec 2026) is the version released for Unity 6000.3 | [manual](https://docs.unity.com/en-us/engine/6000.3/manual/packages-list/packages-all/pack-safe/com-unity-purchasing) |
| It covers StoreKit 2 (iOS 15 and later; we need 16) and Google Billing 9.0.0, purchases that wait, unfinished purchases, account ids of ours, and hands out Apple's signed purchase and Google's token for our server | [upgrade guide](https://docs.unity.com/en-us/iap/upgrade-to-iap-v5), files of the package |
| 5.6.2 repairs a fault present since 5.0.4 (Dec 2025): a purchase that **failed** Apple's check could be handed to the game as a good one. Our server checks for itself, so this could not give crystals, but it shows why the app's word never counts | changelog inside the package |
| **From 5.4 on it sends personal data to Unity with each purchase**: purchase, device and app ids, country. "Purchase events are sent regardless of the consent state." No off-switch is documented, and Unity offers no way for a player to ask for deletion there. Versions before 5.4 collect nothing | [privacy overview](https://docs.unity.com/en-us/iap/privacy-and-consent/overview), [older versions](https://docs.unity.com/en-us/iap/privacy-and-consent/legacy-overview), [data safety](https://docs.unity.com/en-us/iap/privacy-and-consent/google-play-data-safety) |
| Last version before that: 5.3.1 (27 May 2026) with Google Billing 8.3.0, good for the store until 31 Aug 2027 | changelog |
| Free of charge. From 5.4 the IAP Additional Terms of 30 June 2026 apply; we would indemnify Unity for claims from our shop. The licence file and `package.json` name different licences | [terms](https://unity.com/legal/iap-additional-terms), files of the package |
| The package brings a folder of instructions for AI agents (`AiAssistantSkills`) | files of the package. By must-hold 6 no agent may load it, see T-121 |

### 2.4 Law: points for the lawyer (not legal advice)

1. **EU, now.** On 30 Sep 2026 the consumer authorities started actions on games of ten companies over virtual currencies, and called on all others to review theirs ([press release IP/26/2018](https://ec.europa.eu/commission/presscorner/detail/en/ip_26_2018)). Their [principles of 21 Mar 2025](https://commission.europa.eu/document/download/8af13e88-6540-436c-b137-9853e7fe866a_en?filename=Key+principles+on+in-game+virtual+currencies.pdf) ask for the price in real money, no forced amounts, and 14 days to withdraw for unused currency. **Ask:** must a banner show euros beside crystals? How do we give back unused crystals, when only Apple can refund on iPhones? Are fixed packs of 5, 13 and 27 allowed when a pull costs 5?
2. **EU, planned.** The Digital Fairness Act was proposed on 11 Nov 2026: loot boxes off for children, bought currency off by default for children until a parent agrees, an off-switch for adults ([law firm's summary, 19 Nov 2026](https://www.pinsentmasons.com/out-law/analysis/digital-fairness-act-proposal-puts-video-game-monetisation-models-in-focus)). Not law, may change. **Ask:** does "from 16" hold in the EU?
3. **USA.** The order proposed in the Genshin case (17 Jan 2025, [FTC](https://www.ftc.gov/news-events/news/press-releases/2025/01/genshin-impact-game-developer-will-be-banned-selling-lootboxes-teens-under-16-without-parental)) asks for a parent's consent for any spending under 16, a direct buy in dollars beside every random offer, odds next to it, **the range of the total cost in dollars**, and for every pack how many pulls it gives and what one costs. It binds only that company; whether the court entered it was not confirmed. **Ask:** spec 11.4 shows the worst case in pulls. We plan to show dollars too. Enough?
4. **Refunds.** May bought crystals pay back crystals owed from a refund? May crystals owed also take earned ones?
5. **Minors.** Refunds for purchases a child made without a parent; ages 16 and 17 as contract partners; what `RESCIND_CONSENT` obliges us to.
6. **Japan.** Bought balances above 10 million yen on 31 March or 30 September must be reported and half of it deposited; free crystals may count if they are not told apart ([FSA](https://www.fsa.go.jp/en/press_releases/pamphlet/2019game.en.pdf), 2019; nothing newer found). Google also wants name, address and phone number of the seller for Japan ([page](https://support.google.com/googleplay/android-developer/answer/6223646)).
7. **Brazil.** Law 15.211/2025, in force since 17 Mar 2026, bars loot boxes in games that minors are likely to use ([authority](https://www.gov.br/anpd/pt-br/assuntos/eca-digital/eca-digital-english)). It confirms the spec: not at launch.
8. **Unity as receiver** of purchase data (2.3): privacy text, contract, 16- and 17-year-olds, transfer to the USA.
9. **Accounts set aside** (3.7): how long must a guest account with bought crystals stay reachable?
10. **Keeping records of purchases** after a deletion: how long, and with what in them, for tax.

### 2.5 Not found, not checked

- The meaning of Google's codes for why a purchase was voided is not on the page read.
- Apple's own Unity plug-ins could not be looked at (their repository is not open to this session). Unity's registry has no package for Sign in with Apple under the name tried.
- A .NET port of Apple's server library exists on NuGet (`Mimo.AppStoreServerLibrary`). It is not Apple's and was not examined; the plan does without it.
- Whether Unity's package also sends data from a project that is not linked to Unity's cloud: the page does not say. T-121 measures it.
- No official text of the Digital Fairness Act was read, only reports.

---

## 3. The design in plain words

### 3.1 When crystals are booked

Only our server books, and only after it has checked with the store.

1. The player taps a pack. The app asks our server first. It checks age, country, monthly limit and a running deletion, writes down "started", and gives a purchase id of ours: a random UUID without any meaning.
2. The store's window opens. Our id travels inside the purchase (Apple `appAccountToken`, Google obfuscated account id).
3. The store reports success. The app sends the signed purchase (Apple) or the token (Google) to our server. It shows "paid, crystals are coming", no crystals yet.
4. The server checks **outside** the database change, since our rules forbid calls to others inside: signature, our app, product, state, sandbox or real, our id.
5. **One change** writes the purchase, the crystals and the monthly count together. All or nothing. The key is Apple's transaction id or Google's purchase token, so a second message about it finds the row and returns the first answer. Request ids alone would not do: they are kept only 7 days.
6. After that, and only after that, the purchase is closed at the store. On Google our server consumes it, and tries again until it works, with an alarm long before the three days are over. On Apple the app finishes it; if the app never comes back, the server does.

**The app dies in between:** three ways lead to the same booking, and the key lets only the first one count: the app sends everything unfinished at each start; the store's notice; a job that asks the stores about started purchases. A purchase paid while the phone was off is booked without the app.

**Our server is down:** the store keeps the purchase open; the app says that it is paid and will come.

**Wrong or strange purchases:**
- Forged, altered, another app: nothing, and a line in the log.
- Sandbox purchase on the real server: nothing, except for accounts marked as testers. Apple's reviewers buy in the sandbox, so one marked account is needed for them.
- Our id belongs to another player than the one who sends it: the player of the id gets the crystals.
- No id (promo code, bought outside the app): the player whose app delivers it, if the gate lets them. If not (too young, wrong country), Google's purchase is refunded at once; Apple's is held for support, because we cannot refund there.
- Money that was taken after a rightful start is always booked, also when the limit was lowered meanwhile.

### 3.2 Paid and free crystals

They stay apart in the wallet and the ledger, as built. Free ones are spent first. Everything that came through money is **paid**: the pack, the doubling, the crystals of the card and of the starter pack. Bought crystals never expire. The shop and the menu show both numbers. The admin page shows all unspent paid crystals on any date, for Japan and the books. The daily crystals of the card are not lost on a day without play: they wait and come together, since they are bought.

### 3.3 Refunds

- The store tells us; a nightly job asks as well, because notices get lost.
- The crystals of that purchase go: first paid ones, then free ones. **What is already spent becomes "crystals owed".** While something is owed the wallet holds no crystals, so nothing can be bought with them. Every new crystal, earned or bought, first pays the debt. The player sees the number and the reason, before buying too. Everything else goes on: playing, gold, units. Units are never taken.
- A partial refund takes its share, rounded down in the player's favour.
- A pull, card or starter pack that was bought directly and refunded becomes crystals owed: the price of the pull in crystals, or the crystals already received from the card or pack. Otherwise "buy, pull, ask the money back" would be free pulls. The rest of the card ends.
- Refund taken back (`REFUND_REVERSED`): exactly what was taken comes back.
- Refund notice before the purchase is booked: it is kept and applied right after.
- A refunded amount frees the monthly limit as `SpendingBook` already does.
- We do not send play data to the stores in refund disputes at launch (decision 4).

### 3.4 Monthly spending limit

The server part exists: in US dollars by our price list, lower at once, higher after 7 days, purchases that wait count. New: the page in the app, "left this month" in the shop, and the refusal **before** the store window opens. A start that never became a payment is freed after a time from the config. The player pays in local money while the limit counts dollars; the page says so.

### 3.5 While a purchase waits (cash, a parent's approval)

The pack shows "waiting for the payment" or "waiting for approval". No crystals, no reward animation, no promise of a time. Playing goes on; the same pack cannot be started twice; other packs can. When it is paid, crystals and a message come, also when the app was closed. If it is declined or runs out, the pack is free again without blame. Google's three days begin only when it is paid.

If a directly bought pull was paid late and its banner is over or its odds changed, the player gets the price of the pull in paid crystals. Never a pull with other odds than those shown.

### 3.6 Linking and a new phone

- Menu, "Move the account": Sign in with Apple, Sign in with Google. A player can link both, and we recommend it: someone who changes from iPhone to Android can then get in.
- We keep only the provider and its constant user number (`sub`). We ask for no name or email.
- The server gives a one-time number (nonce) first, then checks signature, sender, receiver, time and that number.
- New phone: "I already have an account" stands before the first guest account is made. After the sign-in the phone gets a secret of its own. All other phones get a message, and any phone can sign the others out. That is what locks a lost phone.
- Under 13 there is no link.
- The last way in can never be taken away.
- **Apple's token is not stored.** Before a linked player deletes, we ask for a new sign-in anyway. That gives a fresh code; the server trades it for a token and revokes it at once. This satisfies the guideline (no tokens off the device) and the technical note (revoke). Without it we would keep secrets of all players for years.

### 3.7 The login already belongs to another account

The screen shows both accounts side by side: name, rank, strongest units, crystals paid and free, last played. Three choices:

1. **Go on with the other account.** This phone switches. The guest account is **not** deleted and not merged; its key stays on the phone as "set aside", and the menu offers the way back. If it holds bought crystals, the screen says how many stay behind, and that this account can be linked to the other provider first.
2. **Stay here.** Nothing changes; this account stays unlinked.
3. **Cancel.**

We never pull a login away from its account in the app: that could lock somebody out of the better account with one wrong tap. Who wants that deletes the other account first, from inside it.

### 3.8 Stand-ins until the store accounts exist

Two small servers of our own in the test project, reachable on 127.0.0.1 only, answer as the makers' pages describe: purchase good, forged, waiting, refunded, slow, down. They sign with a certificate chain made at run time, so no key is in the repo. In the app a stand-in shop plays the store window. They can prove that we follow the documents. They **cannot** prove that the documents are right: that is what T-122 to T-124 are for. The addresses of the stores are settings; a test refuses the start of a production server with a stand-in address or root.

---

## 4. Tickets

T-103 to T-127, one file each in `docs/tickets/`.

### What waits for what

| Can start | After |
|---|---|
| T-103, T-104, T-116 | nothing |
| T-105 | T-103 |
| T-106, T-107, T-113 | T-105 |
| T-108 | T-104, T-105 |
| T-109 | T-106, T-107, T-108 |
| T-110, T-111, T-112 | T-105, T-108 |
| T-114 | T-110, T-111, T-113 |
| T-115 | T-105, T-108, T-113 |
| T-117, T-118, T-120 | T-116 |
| T-119 | T-116, T-117, T-118, T-098, T-100 |
| T-121 | T-113, decision 1 |
| T-122, T-123, T-124 | their parts above, T-008, T-009, the accounts |
| T-125, T-126, T-127 | the lawyer, too |

If only a little fits now: T-116, T-117, T-119 and T-120 save lost accounts and need nothing of the money part. A guest account lost during the playtest is a real loss; a missing shop is not.

---

## 5. Decisions only the founder can take

**1. May we use Unity's purchasing package, although it sends data about each purchase to Unity?**
It means accepting Unity's terms of 30 June 2026. The package sends the purchase, ids of the device and the country, and no off-switch is documented.
*Recommendation: yes, the newest version, named openly in the privacy text.* The spec already chose it, it is well tried with payments, and self-written payment code would be the bigger risk. The older 5.3.1 sends nothing, but Google accepts its billing part only until 31 August 2027.
*Undo:* yes, with one ticket for each platform. The package sits behind one interface. Data already sent stays with Unity.
*Needed by:* T-121.

**2. As a company or as a person, and when, do we open the Apple and Google accounts?**
Apple's paid agreement, bank and tax forms are needed even for test purchases. The seller's name, and for Japan the address and phone number, become public.
*Recommendation: as a company, and begin when T-105 is merged,* because forms take time and four launch tickets wait on them. Before that they are not needed.
*Undo:* hard. Moving an app from a person to a company later is a procedure of its own.
*Needed by:* T-122, T-123, T-124.

**3. Sell from 16, or in the EU only from 18?**
R46 says from 16. The EU proposal of November 2026 would switch paid loot boxes and bought currency off for everyone under 18.
*Recommendation: keep 16, let the lawyer decide for the EU before opening, and take 18 there if in doubt.* It is one value in the config.
*Undo:* at any time, without an app update.
*Needed by:* T-127.

**4. In refund disputes, do we tell Apple and Google how much the player has used?**
It can prevent unfair refunds. Apple allows it only with the player's consent, and it is personal data.
*Recommendation: no at launch.* A refund already takes the crystals back or makes them owed, so abuse gains little. Look at the numbers after three months.
*Undo:* yes, later with a consent question and a small ticket.
*Needed by:* T-127.

Not a question for the founder, but decided in this plan and open to objection from the orchestrator: a refunded direct pull makes crystals owed (3.3); missed card days are not lost (3.2); an unused choice ticket goes with a refund, a used one leaves its unit (T-110); a login is never pulled away from its account (3.7); Apple's token is not stored (3.6); the worst case is shown in money too (T-111).
