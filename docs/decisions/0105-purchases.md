# 0105: What makes a purchase the same one, and in which order is it booked?

**Status:** proposed (T-105; its reviewer and the orchestrator accept it)

## The question

What a player paid for must arrive exactly once, also when the app or the server dies in the middle, two phones bring it at once, or the store tells us months later. The key of a purchase and the order of the steps are hard to change once real money is in the book. T-106 to T-111 build on them.

## Options

| | A: the store's own number, all in one change | B: our purchase id is the key | C: the request id of the app, as for everything else |
|---|---|---|---|
| What it is | Apple's transaction id or Google's purchase token is the primary key. Payment, start, monthly count, goods and the note "tell the store" are one change | The random id that we gave at the start | `ChangeHandler` already gives the first answer to a repeat |
| What can go wrong | A store that gives two purchases one number, or one purchase two. Both say that they do not | A purchase without our id (promo code, bought outside the app) has no key, and two payments with one id would be one | Request ids live for 7 days, and each start of the app makes a new one: the crystals come again |
| Cost to build and keep | One table that only grows | The same, and a second way for purchases without an id | None |

## The choice

**A.** It is what both makers describe, and the only key that every way to us has in common: the app, a notice of the store, and a job that asks. The primary key is (store, sandbox or real, number), because the sandbox has numbers of its own.

The order, and why:

1. **Start.** Our server checks age, country, a running deletion and the limit, and gives a random id. The gate is asked here, before money moves, and not again when the money is there: whoever was let in gets what was paid.
2. **The store is asked**, before and outside the change. The phone only carries the proof.
3. **One change** under the lock of the player whose it is. First the payment row, which lets only one through, then the rest. Nothing of it can be there without the other.
4. **The store is told, only after that**, by a job that reads the note from step 3. Told first and then crashed, the player would have paid for nothing. Booked first and then crashed, the note is still there. So a store may hear it twice, which harms nobody.

A payment that cannot be given is still written down, as held or to be paid back, with the reason. "Held" is not final: each new delivery looks at it anew, because Apple offers an unfinished purchase again at every start of the app. Given and paid back are final, the database refuses to change them.

One start is good for one payment. The first one must be for the pack that was started: another product gives nothing and is held ("Done when" 4 of the ticket). Once the start is paid, its id only says whose a payment is. A second payment with it is judged like one without an id: for the player of the id, by the product that was really paid, also when that is another pack.

**What decides about money that was taken without a usable start: age, country and a running deletion. Never the monthly limit that players set for themselves.** It is given and counted, also above the limit, and then further starts are refused. The limit stops purchases before they start. To refuse money that is already gone would help nobody.

What waits for cash or a parent counts for the limit and holds up a deletion: the money may still come. That is never refused by the limit. It happens once for each start, and ends after `waitingOpenHours`. The two stores differ in how we hear of it:

- **Google** gives a token that we can check. So it counts also when its start was over or cancelled here, with all its pieces.
- **Apple** says only `.pending` to the app: no transaction, nothing to check. The app tells us with `SayPurchaseWaits`. Because that is only its word, it works for an open start of the same player and wakes nothing that is over or paid. Whoever says it falsely only blocks a pack and a part of their own limit.

A waiting purchase that has no start of ours, or another product than its start, is not counted: nobody is known for it until it is paid. Nor is one whose start has had its time to wait: else a store that never answers would hold up a deletion for ever. If the money comes after all, it is booked like any other.

A purchase whose money goes back is not finished by the app. Only our server tells the store to give it back, and if that never gets through, Google does it by itself after three days, but only for what nobody consumed.

## What would change it

- A store that changes the number of a purchase. Google gives a new token for a changed subscription; we sell none.
- A key that is needed after a refund that was taken back: today it is the same number at both stores.
- Real purchases in the sandbox (T-122, T-123) that show something else than the documents.
