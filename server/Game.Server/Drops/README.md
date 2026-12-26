# Drops and Luck

- `DropTable`, `LuckRules`, `StageDrops`: the pure rules. What is rolled and what is shown come from the same objects.
- `DropBook`: makes a stage of a config into those rules, or says why it must never be played. The page and the roll both come through it.
- `StageLooter`: **the one entrance.** It rolls, counts the clear, writes the history and gives, inside the caller's change.
- `DropService`: the public page, `IDropService.GetStageDrops`. `DropStore`: all SQL. `DropReplies` only copies.
- `DropTerms`: the Luck table and the main item of each stage, and `rules` of `drops.json`. `LuckRules.From` is the one reader of Luck, also for `Growth/` and `Summon/`.

## Plugging it in

A fight is described by what the server wrote down when it began: its id, the stage, its config, and for each player the Luck of the units.
Never pass on anything that a phone sent at the end.

**A solo battle**, with the seam `IStageDrops` of T-052. The battle adds what the reports give and hands it all to the box itself, so it takes `RollAsync`:

```csharp
internal sealed class StageDropsOfBattles(StageLooter looter) : IStageDrops   // AddScoped<IStageDrops, StageDropsOfBattles>()
{
    public async Task<StageWin> RollAsync(Change change, WonBattle won)
    {
        Guid me = change.PlayerId;
        var roll = await looter.RollAsync(change, new(won.Token, won.Stage.Id, won.Config, Payer: me, [new(me, [.. won.Units.Select(unit => unit.Luck)])]));
        return new(roll.Gifts, unitXp, roll.Loot);   // unitXp is no drop, it stands at the stage. Loot goes into the reply as it is
    }
}
```

**A room**: one change for each player who gets rewards, in any order, also at one moment, also on several servers. Everybody passes the same `WonFight`:

```csharp
var won = new WonFight(order.FightId, raid.Stage, config, order.Payer, seats);   // seats: all who began, as order.Fighters has them
foreach (var player in rewarded)
    await changes.RunForJobAsync($"Rooms.Win.{order.FightId}", day, player, async (change, request) =>
    {
        var (received, loot) = await looter.GiveAsync(change, request, "Rooms.Win", won);
        ...
    }, stop);
```

- `Seats` holds everybody who began, also who left: the Luck is locked at the start (spec 13.4). Who left gets no change, so no drops and no clear.
- Put `Received` and `StageLoot` into the reply. `StageLoot` says which drops came from Luck, `Received` where each thing is now.
- After `RollAsync` give all of `Gifts` in the same change. `GiveAsync` does it for you.
- `Payer` says whose Luck counts up to the cap of a host. The order of the seats says nothing, but it is the same in every call for a fight.
- `new WonSeat(player, luck, Halved: true)` for somebody who did nothing too often today (13.4, ruling R50): each slot stays with the chance
  `DropTerms.HalvedKeepsBp`, the sure item is not rolled, the count stands still, and `StageLoot.Halved` says it. Only the mark of the player of
  the change is read. Whoever sets it halves gold, rank XP and unit XP too: those are no drops.
- Only the first call for a room takes a row that the others wait for, until its change commits. So give one fight in one change, and take rows of guilds after it.
  Whoever waits more than 5 seconds fails with nothing changed: run that player's change again.

## Which stages are out

`IStageRelease.OutFrom(config, stage)` is the one answer to "from when on may players know this stage". **The page asks it, and whoever lets players in
must ask it too** (`IStageGate` of T-052, by T-058), so that nobody fights for drops whose chances they cannot see. A stage without an answer is
closed for both. The feature that knows the times of the events (T-060) registers its own:
`services.AddSingleton<IStageRelease, EventRelease>()`. It does. A stage of a closed event has no answer: it may have drops, but nobody sees or enters it.
When an event is over is another question, for the entry alone.

## What holds

| What could go wrong | What holds |
|---|---|
| The page shows other chances than those rolled | One `StageDrops` makes both. `ShownIsRolledOnTheServer` tries all 10,000 numbers, with two configs |
| Another config goes live during the fight | The fight rolls the tables that it began with. Something that the live config no longer has is left out, logged as an error and in the history. If it is the main item, the count stays as it was |
| The same win twice | The same request gets the first answer. Another request for the same fight: `drops_already_given`, held by the key (player, fight) |
| Two wins at one moment | The player's lock. Behind it the key (player, stage, number of the clear) |
| Four players of a room at one moment | The first writes the Luck drops, the others wait and read them. If the first fails, the next one rolls for all |
| The stage or its main item leaves the config | The counter stays and goes on when it comes back. Clears without a main item to wait for do not count |
| An app shows an old page | It holds the start of the hash of its config, to compare with `GetConfigVersion` or the battle |
| The box is full | The mail, or tokens: `Box/README.md` |
| Somebody guesses the names of coming stages | The page of a stage that is not out is `not_found`, like one that does not exist |
| A guest's Luck gives something away | No answer holds the Luck or the slots of anybody |

**For support:** `drop_fights` has the config version, the best Luck of each player and every Luck slot, `drop_clears` what each player got alone, with the
counter that it was rolled with and, when it was halved, what stayed. Lines that gave nothing are in both. `box_history` has the units and items. Rows are only added.

**The server does not start** when a stage has drops but no Luck table, a stage with drops has no answer from `IStageRelease`, a table is missing or rolled by nobody, a main item is not on exactly one line,
or one win could be more than the box takes at once. A boss without a main item is a warning in the log.

**Deleting an account:** the logins first, then the counters may go. The history stays, like the ledger: it holds only random ids.
