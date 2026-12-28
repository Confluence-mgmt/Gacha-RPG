# What the stores tell us by themselves

A purchase that was paid at the kiosk arrives although the app is closed, and a refund is settled although nobody told the app.

**A notice is only a hint.** It says about which purchase we have to ask the store. What the store answers goes the same way as when the app brings the purchase: `RefundJob.HearAsync`, then `PurchaseDesk.BookAsync`. So a notice can come twice, late, in any order or forged, and the end is the same.

1. **It comes in.** Apple knocks at `AppleDoor`, a web door with a port of its own. Google's are fetched by `GoogleNoticeJob` from Pub/Sub, so there is no second door.
2. **It is kept** in `store_notices`, once for each number of the store. Only then Apple hears 200 and Google "we have it".
3. **`NoticeJob` asks the store** about that purchase, says what is paid back, books, and notes that it is done, in this order. If the server dies anywhere, all of it is done again. A store that is away is asked again after 1, 2, 4 ... 60 minutes, for ever, and after `closingAlarmHours` there is a critical line each hour.
4. **`CatchUpJob`** asks both stores every `CatchUpHours` for what never came in. What it finds is kept as a notice too.

| What | What happens |
|---|---|
| Not signed by Apple, for another app, too long, no notice | 400 and nothing else, whatever was wrong. A line in the log says which check failed. Nothing is written and Apple is not asked |
| A kind that we do not know | Kept, answered with 200. If it names a purchase, the store is asked about it |
| Apple asks how much the player has used (`CONSUMPTION_REQUEST`), a parent takes a permission back (`RESCIND_CONSENT`), Google wants a chargeback reviewed (`refund_review`) | Kept for the admin page: "Questions of the stores" on the page of the player, and on `/Purchases` what names no player, as `RESCIND_CONSENT` does. **Never answered** (decision 4 of the plan). No data about the play leaves. What `RESCIND_CONSENT` asks of us is a question in `docs/FOR_THE_LAWYER.md` |
| A purchase without our id | Only the app can say whose it is, so it waits for the app. Google pays it back after three days |
| A purchase for an account that is gone | Written into the book. Google's money goes back, Apple's is held for support |
| The sandbox | As in the book: only for `Purchases:Testers` |
| Google no longer knows a purchase that we booked | It stays open and rings |

## What the job asks

| Mark in `store_marks` | Question | How far back the store answers |
|---|---|---|
| `apple_notices`, `apple_notices_sandbox` | Get Notification History, a day at a time | 180 and 30 days |
| `apple_refunds` | Get Refund History, once a day for each player with an Apple purchase in 180 days, by the newest one | all |
| `google_voided` | Voided Purchases, with refunds of single pieces, a day at a time. Only here Google says who gave the money back, for the pause in `Refunds/` | **30 days** |
| `open` | Every purchase that waits or is held, for 30 days, and once a day each refund of the last 180 days: Google has no notice for a refund that it took back | |

- **A mark is how far it has asked.** After days without a server it goes on from there, always a day before it. From 7 days on somebody is called each hour. If Google's 30 days are over, a critical line names the days that are lost to us.
- **No store can be asked by our own id.** A start of which no store ever said a word cannot be asked for. At Apple the history of notices has it. At Google, Pub/Sub keeps a message for 7 days; if it was lost for good and the app never comes, nobody consumed it, so Google gives the money back after three days.
- **A player with two Apple accounts:** the refund history shows only the customer of the newest purchase. The other one's refunds are in the history of notices.
- One server at a time asks one question. If it dies, another one goes on after ten minutes.

- **What cannot be answered is asked about once.** While a notice of a purchase is open, `open` makes no second one.
- **A list that never ends** (the same next page again, or 2,000 pages) is left. For the histories the mark stays and it is tried again; for one customer's refunds, and for an entry that cannot be read, there is a line in the log and the others go on.
- **A deleted account** takes its notices with it. What the job fetches again afterwards is kept without a player.

## Settings

| `StoreNotices__` | |
|---|---|
| `ApplePort` | The port of the door. Empty: none, and what Apple says is heard only by the job. It must be another one than the game's |
| `AppleAddress` | `127.0.0.1`. The program that has the certificate stands in front. It passes `/apple/notices` and `/apple/logins` on and nothing else, with a limit for each caller: only there can one be told from another. Without the second one we never hear of logins that ended at Apple (`LinkEnding/README.md`) |
| `AppleNoticesPerSecond` | 50 at each of the two paths, for everybody together: behind that program all have one address. Junk at `/apple/logins` holds up no notice of a purchase. Whoever floods `/apple/notices` itself delays Apple, which comes again after 1, 12, 24, 48 and 72 hours, and the job asks too |
| `GoogleSubscription` | `projects/NAME/subscriptions/NAME`. Empty: nobody fetches them. The account is that of `StoreGoogle__Key` |
| `CatchUpHours` | 6 |

**Fill the settings of the stores only when no old server runs any more** (`server/README.md`, "For the ticket that puts this online"): from then on refunds are settled.

**At Apple** (T-122): App Store Connect, the app, App Information, App Store Server Notifications: `https://<our name>/apple/notices`, version 2, for production and for the sandbox. The door needs a certificate of a known authority in front of it (TLS 1.2 or newer).

**At Google** (T-123):
1. In the Cloud project of the service account switch on the Pub/Sub API and make a topic. Give `google-play-developer-notifications@system.gserviceaccount.com` the role "Pub/Sub Publisher" on it.
2. Make a **pull** subscription. Set it to **never expire**: else it is gone after 31 days in which no server asked. Retention 7 days or more, ack deadline 60 seconds.
3. Let the service account of the server subscribe to this one subscription, and nothing else (the role is "Pub/Sub Subscriber", to be checked there).
4. Play Console, Monetization setup: tick "Enable real-time notifications", then the topic, and "Subscriptions, voided purchases, **and all one-time products**". Then "Send test notification": a row with `testNotification` comes into `store_notices`.

## For later

- **The player is not told** that something arrived while the app was closed: the crystals are there, and the app gets the first answer if it still brings the purchase. The plan (3.5) wants a message. It needs a text and a line in the mail.
- **Another kind of offer** (T-110, T-111) needs nothing here.
- If we ever answer the questions of the stores: Apple waits 12 hours and wants the consent of the player, Google waits 24. Google's `pendingRefundToken` is not kept.

## Where it stands

Read on 28 December 2026.
- `developer.apple.com/documentation/appstoreservernotifications/`: `responsebodyv2`, `responsebodyv2decodedpayload`, `data`, `notificationtype`, `responding-to-app-store-server-notifications` (200 to 206 is heard, 40x and 50x make Apple come again).
- `developer.apple.com/documentation/appstoreserverapi/`: `get-notification-history` (180 and 30 days, 20 on a page, the same body with the next token), `get-refund-history` (20 on a page, `revision`), `identifying-rate-limits` (150 and 10 questions a second; the sandbox has a tenth).
- [Real-time developer notifications](https://developer.android.com/google/play/billing/rtdn-reference): "Don't strictly parse", notices come twice. [Set-up](https://developer.android.com/google/play/billing/getting-ready).
- [Voided purchases](https://developers.google.com/android-publisher/voided-purchases): 30 days, 6,000 questions a day, 30 in 30 seconds.
- Pub/Sub: [pull](https://docs.cloud.google.com/pubsub/docs/reference/rest/v1/projects.subscriptions/pull), [acknowledge](https://docs.cloud.google.com/pubsub/docs/reference/rest/v1/projects.subscriptions/acknowledge), [subscriptions](https://docs.cloud.google.com/pubsub/docs/subscription-properties).

Not on any page, to be seen in T-122 and T-123: whether test purchases are in Google's list; what Google says by itself when it takes a refund back; whether Apple's refund history still shows a refund that was taken back (it does no harm: we ask about that one again).

The package `Google.Apis.Pubsub.v1` calls itself the older one, beside `Google.Cloud.PubSub.V1`. We take it because it is of the same family as the one for purchases, with the same login and the same checks in our tests, and needs no gRPC client. We use two calls of it.
