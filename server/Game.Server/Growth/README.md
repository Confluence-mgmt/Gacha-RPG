# Growing a unit

`UnitGrowth` holds the rules, without a database. `GrowthBook` has them with the units of the live config and draws the screen. `GrowthService` reads, asks, takes, gives and saves. A rule stands only in `UnitGrowth`.

## For the app

1. `GetGrowth` when the screen opens: the unit, its stats, what the next tier, a stone and each item cost or give, what is there and what is missing.
2. `Get...Preview` with the request of the step says what the step would answer, or why it would be refused, and changes nothing: before and after side by side, what comes back, what a duplicate gives and what is lost with it. The app needs no rule of its own. With a duplicate the preview has to come first.
3. Every step sends back `Seen` of the preview, or of the screen if no duplicate is used up, as it is, with a new request id. It stands for all units that the step touches and for the prices, like an ETag with If-Match (RFC 9110, 13.1.1).
4. Every answer has the next screen in `Now`. Nothing else has to be asked.
5. A refused step has a code and, in a trailer, `GrowthRefused.Of(exception)`: what is missing, and the screen as it is now. Nothing was charged. `growth_changed`: draw it and let the player tap again, never tap for them.

No answer came? Send the same object again (server/README.md). A second tap is another request with the same `Seen`, so it is refused and never a second step.

## For other features

XP from a battle (T-052). The one that is over the cap is lost (R41):

```csharp
var owned = await box.UnitsAsync(change, team);
foreach (var unit in owned)
{
    var after = book.Rules.AddBattleXp(book.Owned(unit), xp).After;
    if (after != unit.State) await box.SaveAsync(change, request, "Battle.Finish", unit.Id, after);
}
```

What a unit has in a battle, before equipment: `book.Rules.StatsOf(owned.Kind, owned.State)` with `owned = book.Owned(unit)`. It is what the app sees in `GrowthInfo.Stats`. T-052 puts these three, with the items worn, into `PlayerUnit` of `Game.Sim.FromConfig`.

## The numbers

Levels, prices, boosts and tokens stand in `config/growth.json`, the fragment of its Giant Boss at each unit. What is ours and not from the spec stands in `config/README.md`. `GrowthTerms.From` reads them, and `EconomyIsReadTests` changes each once to see that it counts. The server does not start when a price names an item that the config lacks.

Not in the config yet: Luck, and which units count as farmed. Now that is a unit that no banner holds, that is no starter and has no `unearnable`.
