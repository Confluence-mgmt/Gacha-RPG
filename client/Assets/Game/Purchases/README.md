# Purchases: the app's side of a purchase

`PurchaseFlow` brings a purchase from the tap to the end, without Unity. The server decides who may buy and books (`server/Game.Server/Purchases/README.md`,
`docs/decisions/0105-purchases.md`); the app only carries, repeats, and says how it stands. There is one for the whole run of the app: `PurchasesFeature.Flow`.

## The way

1. **Listen first.** The flow hears the store from the first sign-in on, before it asks or sends anything. After each sign-in, and each time the app comes to the front, it asks the store for everything unfinished.
2. A tap: the country of the store account (`SayCountry`), then `StartPurchase`. Without a yes of the server the window of the store does not open.
3. The store's window, with our purchase id in the purchase.
   Every start counts for the monthly limit until it is cancelled or over, also when a newer one of the same pack began. After a start without an answer the next tap sends the same request, so it is that very start and counts once.
4. `DeliverPurchase`. No answer: again after 15 seconds, then less and less often, at most 5 minutes apart, and at each new start.
5. **Finish at the store last**, and only when the receipt says `Finish`.

This is the order that both makers give: [Apple](https://developer.apple.com/documentation/storekit/transaction/updates),
[Google](https://developer.android.com/google/play/billing/integrate).

**The app ends in between:** nothing has to be remembered. What is paid and not finished the store tells again, and the server gives it once, by the store's own number.

## For a screen (T-114, T-115)

- `RefreshAsync` before the shop shows anything, then `Offers`. `BuyAsync(offer)` for the tap; `IsBusy` meanwhile. `DeliverAgainAsync` for "Deliver again": it says what it found.
- `News` is everything to tell, also what came long after the window or while the app was closed. Show it wherever the player is, `Text` has the words, and then call `Read`:
  what the store tells at each start is news until it was read, and then never again.
  Only `Arrived` means that something came. Then ask for the wallet again and do not add up yourself.
- `IsWaiting(offer, out until)` for the pack that waits. The others can be bought.
- `Changed` when any of it is new. Let go of it with the scene.
- `PricesAsync`: what the store asks, as it writes it. A price that is missing stays missing. What a pack counts for the monthly limit is `PurchaseOfferInfo.UsCents`.

## What waits

| | Google | Apple |
|---|---|---|
| Who knows it | The store gives a token, which is delivered like any other. The server asks Google | Only the app hears `.pending`. It says `SayPurchaseWaits` until there is an answer |
| Approved | The purchase comes again, now paid | The purchase comes for the first time |
| Declined | Google tells our server, and the pack is free | **Nobody hears it.** The pack is closed until the time is over, and the app says until when |

`SayPurchaseWaits` does nothing after `startOpenMinutes`, without a word. When `Waits` in its answer is false the parent can still say yes, so the app keeps the pack closed by itself,
for the same time. The end of the waiting is on the phone (`waits`), because the server does not say it.

## What lies on the phone

`purchases/waits`: which pack waits, our purchase id, until when; and which end was read, under a short check sum of the store's number. It belongs to the account (`AccountPlaces`). **Never a token, a signature or a country.** So `GameConnection` keeps
no copy of `DeliverPurchase`, `SayCountry`, `StartPurchase` and `SayPurchaseWaits`, as it does of every other change; this folder repeats them by itself. A log line
has only the kind of a fault and the code of our server, because the words of a store's fault could hold a token.

## The real store (T-121)

Implement `IPhoneStore` in a folder of its own and say it with `PurchasesFeature.UseStore` in a method with `RuntimeInitializeLoadType.AfterAssembliesLoaded`. Until then every start ends with "no store".

- Everything on the main thread. `BuyAsync` has to end when the window closes, or `Came` has to bring the purchase with our id. Until then no other start goes through, for
  ten minutes at most (`WindowSilence`). What the window says after that still counts.
- In doubt `Unknown`, never `Cancelled` or `Declined`: those say "nothing was paid" to the player and free the limit. "There is one already" is `Unknown` too.
- `Key` stays the same for a purchase. Apple signs anew each time, so the signature is no key.
- Finishing what is finished is no error: on Google our server does it first.
- The stand-in `Tests/Logic/PretendShop.cs` plays all cases, and lies in no build.
