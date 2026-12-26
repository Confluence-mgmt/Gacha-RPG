# Selling items (ruling R61)

By hand: `SellingBook.Plan` is the one rule, without a database. The preview shows its plan, the sale does it under the lock of the player.
By itself, after a won battle or room: `AutoSeller.PlaceAsync`. Units and materials are not sold.

## For the app

1. `GetSelling`: what an item sells for by its stars, and what the player wants sold by itself (`ChooseAutoSell`). Off at first.
2. Make the `SellRequest` once and send it to `GetSellPreview`. `Blocked` names every item of the list that cannot go, and why. One of them keeps the
   whole list from being sold. Ask the player with `Step`: `Grown` (levels or breaks, which bring nothing) and `LastOfKind` deserve a second question.
3. Yes: put the `Seen` of that preview into the same request and send it to `Sell`. `selling_changed`: something is different by now, also a price.
   Nothing was sold. Show the preview again and let the player decide anew. `SellingRefused.Of(refusal)` has the items as they are.
4. No answer came? Send the same object again.
5. `FinishBattleReply.Sold`: what was sold by itself, and for how much. It is not in `Received`, only its gold is in `Received.Balances`.

A sale is for good, nothing buys an item back. An item of somebody else and one that is gone are the same answer.

## For whoever gives something

- **A won battle or room calls `AutoSeller.PlaceAsync`**, once and in its own change: `drops` are `StageRoll.Gifts`, `rewards` is all that comes with the
  same win for another reason (events, goals). Only `drops` can be sold.
- **Everything else calls `PlayerBox`:** mail, shops, crafting, goals, missions, raids. So nothing of theirs is ever sold by itself.

Sold by itself is only an item with 3 or 4 stars, new (level 1, no break), of a kind that was in the box before the win. Never the main item of a stage: it
comes for sure after enough clears, and nobody can see on it which one that was. Never from a stage of an event. Never while `Selling` or the
whole game is switched off: the fight still ends, and the items come. Copies that are sold need no place, so a full box sends nothing to the mail.

In the ledger: `Selling.Sell` and `Selling.Auto`. The items sold by hand are in `box_history`. Those sold by itself were never in the box: the drop
history of the fight has them.

**Rooms wait for PR 82**, which rewrites the same line. Then `RoomEnder.PayAsync` takes an `AutoSeller seller` instead of the `PlayerBox`, `RoomReward` gets
`[Key(7)] public AutoSold? Sold`, and the line is:

```csharp
(reward.Received, reward.Sold) = await seller.PlaceAsync(change, request, Win, config!, saved.Stage, roll.Gifts, [.. earned]);
reward.Loot = roll.Loot;
```

`SellTests.RoomsGoTheSameWay` is red from PR 82 on until that is there.

## Where the guards come from

Looked at on 2026-12-26. Epic Seven does not sell what is worn, offers the lock at once, has selling by itself in a setting that is chosen before
([guide](https://gamesaddaac.pages.dev/posts/how-to-sell-equipment-in-epic-seven)). Seven Knights Re:BIRTH: filter, then lock
([GameWith](https://gamewith.net/sevenknights-rebirth/70777)). Lost Ark: what is locked cannot be sold, taken apart or used
([guide](https://progameguides.com/lost-ark/how-to-lock-items-in-lost-ark/)). All of them warn that a sale is for good. From us: the last of a kind and
what has grown are marked, and a price that changed after the look stops the sale.
