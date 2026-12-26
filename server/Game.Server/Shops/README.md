# Shops and events

- `ShopRules`, `ShopBook`, `ShopLoops`, `EventRules`, `EventBook`: the pure rules. What a page shows and what a purchase does come from the same call, `ShopBook.Buy`.
- `ShopContent`: what the config cannot say yet. The one place to change with T-055 is `ShopContent.From`.
- `ShopsOfConfig`, `ShopShelf`: the shops of one config, proved to fit it. The server does not start with broken ones. A broken config that goes live later changes no shop, and the log says so as critical. Its new stages open all the same, unless they belong to an event, and earn nothing.
- `ShopsService`, `ShopStore`: the calls, and the only SQL that writes `shop_purchases`, `event_leftovers` and the bought places in `players`. `ShopReplies` only copies.
- `EventEarnings`: the entrance for battles and rooms, see below. The only SQL that writes `event_fights`.
- `LeftoverJob`: turns left-over currency into gold. `EventPromises`: keeps what running events promised, also across a restart (`event_books`).

| What could go wrong | What holds |
|---|---|
| Price, goods or stock are not what the player saw, or they bought meanwhile | The purchase carries the mark of the line, compared under the player's lock. Not equal: `shops_changed` with the new line, nothing charged. This is the way of ETag and If-Match (RFC 9110, 13.1.1) |
| Two taps, two phones, two servers | The mark is another one after each purchase, so one page is bought from once. The stock is counted under the lock. Behind it a unique key on how many were bought before |
| No answer after paying | The same request again gets the first answer, also after the end or on another server |
| The shop closes while the purchase waits for the lock | The time is looked at inside the change |
| Somebody guesses what is coming, or counts what everybody buys | A shop or stage that nobody has seen yet is `not_found`, like one that does not exist. The number of a purchase counts for each player |
| The box is full | Units and equipment wait in the mail, as Box/README.md says. More currency or places than anybody can have: `shops_no_room`, before anything is paid |
| Something breaks after paying | One change: all of it or nothing |
| An event is taken out or made worth less while it runs, or an end that players have seen moves earlier (ruling R52) | `ShopBook.CheckFollows`, at the start of the server and when a config goes live |
| An event becomes longer while a server with the old config still runs | The job looks at the newest row of `event_books` under the lock and takes the later end and the better price in gold |
| A unit of which a copy has every break becomes tokens (spec 7.5) | The page says so (`Becomes`), and it is in the mark. The check for loops counts it as a trade |
| Currency is left when the shop closes | The job, for each player and event a change of its own. It takes what it pays for, so it cannot pay twice |

## For battles (T-052) and rooms (T-050): giving event currency

A battle that began in time pays after the end too. So what a win gives is written down when it begins. Ask for `EventEarnings`, and call it only inside your own `Change`:

1. **When the fight begins**, in the change that takes the energy: `await events.BeginAsync(change, fightId, stageId, paid)`, with the energy that was really paid. It refuses a closed stage with `not_found` or `events_over`, and then nothing of your change stays. `fightId` is a new Guid of the server, one for each fight. Call it for every stage, also for one that is in no event: Collection events pay for all of them.
   - A room: the change of the host, with the other players at the end, `BeginAsync(change, fightId, stageId, others)`. Call it when the fight really starts, with all who are in it.
   - **Free battles** (ruling R57): what was not paid is promised for the first win of the stage only (`OnlyFirstWin`). Which win is the first is asked when it is won, with `WonBefore` of Progress/, so two fights at once pay it once. A free first win while the event is off, or before it begins, uses it up too: once the player pays energy, every win counts again. The rule is in `EventBook.Enter`. A room leaves `paid` out: all the energy of the stage counts for everybody.
   - **Switches** (ruling R52): a fight that begins while an event is switched off is promised nothing from it. If the stage is only there for events and all of them are off, or the whole game is, `BeginAsync` refuses as the gate does (`switches_off`, `switches_maintenance`): it can go off after the gate has looked. The `Data` of the exception then has the bytes for the trailer `SwitchedOff.Trailer`; a call puts them into its answer, as `BattleService` does. A fight that began before gives what was promised.
   - In T-052 the place is `IStageCost.TakeAsync`, because it has the token of the battle. `IStageGate` has none.
2. **When it is won**, in the change that gives the goods: `await events.WonAsync(change, fightId)` returns the gifts. Give all of them in the same change, together with your own, so that the player gets one list. In T-052: return them from `IWinReport.WonAsync`. If you give nothing else, `GiveAsync(change, request, reason, fightId)` does both.
   - A room: once in the `RunForJobAsync` change of each winner.
   - A second time is `events_already_paid`, for `Game:RequestDays` after the first. A repeat of the same request never gets that far.
3. **Lost or left**: nothing to do. Old rows go away by themselves after `Game:RequestDays`; a fight must not take longer than that.

A win of which nobody said that it began gives nothing and is an error in the log. Do not show the player what `BeginAsync` returns as a sum of your own: show what `Received` says at the end.

## Left-over currency

Each server looks when a shop closes and every `Shops:LeftoverSeconds`. The name of the job holds the event, the day is that of UTC. The gold comes by mail with the reason `Shops.Leftovers`; `GetLeftovers` says which event it was from and how much became how much. If it fails for one player, the others go on and that one is tried again: at the next look, or on the next day when somebody has used up the request id of that day (ruling R45). Currency that comes later, from a long battle, is turned on the next day that the job has not used yet.

Never take an event out of the config, also not years later: a player who was away may still have its currency.

## When the config goes live or an event was wrong

- A config that a server starts with is compared with the newest row of `event_books`. If it takes back a promise, the server does not start and says what is wrong. Whoever builds the upload of configs to running servers (`ConfigStore.Upload`) must compare the new config in the same way before it goes live. `EventPromises.KeepAsync` does it for the one that is live already.
- In an emergency switch the event or shop off on the admin page (T-063), and move its end later by at least that time. An end that was shown never moves earlier (ruling R52). A shop without an end promised none: it may get one, or go.
- What may still change in a running event: `EventBook.CheckFollows`. To run one again, make a new one with a new id. The same goes for a line of a shop: a purchase counts for its id for ever.
- **A new thing that players see before paying** belongs into `ShopBook.MarkOf` too.

## Not here yet

`/config` cannot say these things, so today no shop is open and events of `events.json` stay closed (the log says so). Items in `shop.json` stop the server, because their prices would be ignored. T-055 has to bring: shops with their lines in order and their times; prices of several items; goods with counts, also places in the box; the stock and its period; the most in one purchase and the places in the box (the most one can hold of a currency or material is its `limit`); for each event its template, start, end, shop, currency, gold for what is left, currency of each stage or for each energy, coop boss and unit; for all events how long the shop stays open and how many levels, bosses and copies there must be; the worth in gold of each stage; the Luck with which a bought unit begins.
