# The box: giving, using up and changing units and equipment

`PlayerBox` is the one way, always inside a change (see `server/README.md`). Never write SQL for `units`, `equipment`, `teams` or `mail` elsewhere: a test refuses it.

```csharp
public sealed class SummonService(ChangeHandler changes, PlayerBox box) : ...
    await ChangeAsync("Summon.Pull", request, async change =>
    {
        var result = banner.Pull(counters, request.Count, RandomNumberGenerator.GetInt32);
        return new PullReply { Received = await box.ExchangeAsync(change, request, "Summon.Pull",
            costs: [new(WalletItems.Crystals, price)],
            gifts: [.. result.Results.Select(p => Gift.Unit(p.Id, luck.Start(RandomNumberGenerator.GetInt32)))]) };
    });
```

```csharp
// Growth: a break with a duplicate. Read, let the rules decide, then use up and save.
var units = await box.UnitsAsync(change, [request.UnitId, request.DuplicateId]);
...
await box.UseUpAsync(change, request, "Units.LimitBreak", [Thing.Unit(done.Used.Id)]);
await box.SaveAsync(change, request, "Units.LimitBreak", unit.Id, after);
```

| To do | Call |
|---|---|
| Give any list | `GiveAsync`, with a price `ExchangeAsync` |
| Rewards of the config | `Gift.Of(rewards, newLuck)` |
| Something crafted | `Gift.Item(made.Kind, made.Count, made.State)` |
| Use up | `UseUpAsync` with `Thing.Unit(id)` and `Thing.Item(id)`, one call for all |
| Read for the rules | `UnitsAsync`, `ItemsAsync`, `AllItemsAsync` |
| Save what the rules worked out | `SaveAsync` with a `UnitState` or an `ItemState`, `WearAsync` with a `WearChange` |
| Send mail on purpose | `MailAsync` |

- **Await everything**, one after the other: there is one connection.
- **Put the `Received` into the reply.** It has one line for each thing, in the order of the list: in the box, in the mail, or turned into tokens. Never tell the player "you have a new unit" without looking at it. Its `Balances` hold what was paid and given.
- **A list is all or nothing.** After any refusal or error in the box the whole change is undone, also when you catch it. An unknown id, a count below zero or more than 1,000 things at once is a fault of ours.
- **Used up is refused** with `not_found`, `box_unit_locked`, `box_unit_in_team`, `box_unit_equipped`, `box_item_locked` or `box_item_worn`. Growth and equipment have reasons of their own for the preview; this one holds in any case.
- Use up first, then give: that makes room.
- **Ids** of units, items and mail come from one row of numbers. The wrong kind of id is `not_found`, never another thing.
- **Tokens:** once a copy has every break it can ever have (5, or 7 for an Ascended), one more of that unit becomes tokens. A unit in the mail is judged when it is claimed.
- **History:** each coming, change and going is a row in `box_history` with reason and request id, in the same statement. Rows are only added. The newest row of a thing is its state now, and a used-up thing is still there with all it had. Claimed mail stays in `mail`, with the request that claimed it.
- **Numbers:** `BoxRules`. They move to `/config` with T-055.

How others do it: PlayFab takes a list of operations as one step that happens whole or not at all (`ExecuteInventoryOperations`, learn.microsoft.com/rest/api/playfab/economy/inventory). "Claim all" takes what fits and leaves the rest, as in most games with a mailbox. The history follows our own ledger.
