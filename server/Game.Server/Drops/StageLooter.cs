using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Hosting;
using Grpc.Core;

namespace Game.Server.Drops;

/// <summary>A fight that was won. All of it comes from what the server wrote down when the fight began, nothing from the phone.</summary>
/// <param name="Id">The token of the battle or the id of the fight in the room: the same for everybody in it, and never used for another fight.</param>
/// <param name="Config">The one that the fight began with, also if another one is live by now.</param>
/// <param name="Seats">Everybody who began it, the one who paid first: also who left, because the Luck is locked at the start (13.4).</param>
public sealed record WonFight(Guid Id, string Stage, GameConfig Config, IReadOnlyList<WonSeat> Seats);

/// <param name="PartyLuck">The Luck of each unit that this player brought. The highest counts, and the caps are worked out here.</param>
public sealed record WonSeat(Guid Player, IReadOnlyList<int> PartyLuck);

/// <param name="Gifts">Still to give.</param>
/// <param name="Loot">For the answer.</param>
public sealed record StageRoll(IReadOnlyList<Gift> Gifts, StageLoot Loot);

/// <summary>
/// The one way to the drops of a won fight, alone or in a room, always inside the change of the player who gets them. How to use
/// it: README.md in this folder.
/// </summary>
public sealed class StageLooter(DropBook book, DropDice dice, PlayerBox box, GameConfig live, ILogger<StageLooter> log)
{
    /// <summary>Rolls, counts the clear and gives everything. In a room: once in the change of each player.</summary>
    /// <param name="reason">A fixed name, best the name of the call.</param>
    /// <returns>Both for the reply.</returns>
    public Task<(Received Received, StageLoot Loot)> GiveAsync(Change change, IChangeRequest request, string reason, WonFight won) =>
        change.MustSucceedAsync(async () =>
        {
            var roll = await RollAsync(change, won);
            // The fight may have begun with an older config. One thing that is gone must not keep back all the rest.
            var gone = roll.Gifts.Where(gift => gift.Problem(live) is not null).ToArray();
            foreach (var gift in gone) log.LogError("Fight {Fight} should give {Player} {Gift}, but: {Problem}", won.Id, change.PlayerId, gift, gift.Problem(live));
            if (gone.Length > 0) (roll.Loot.Own, roll.Loot.Luck) = (Given(roll.Loot.Own), Given(roll.Loot.Luck));
            return (await box.GiveAsync(change, request, reason, [.. roll.Gifts.Where(gift => !gone.Contains(gift))]), roll.Loot);

            DropThing[] Given(DropThing[] things) => Array.FindAll(things, thing => !Array.Exists(gone, gift => gift.Id == thing.Id));
        });

    /// <summary>
    /// The same without the giving, for a caller who gives more with it: all of Gifts, in this same change. The clear is counted
    /// and the drops are in the history.
    /// </summary>
    public Task<StageRoll> RollAsync(Change change, WonFight won) => change.MustSucceedAsync(async () =>
    {
        if (won.Id == Guid.Empty) throw new ArgumentException("A fight without an id", nameof(won));
        if (won.Seats.Count(seat => seat.Player == change.PlayerId) != 1 || won.Seats.DistinctBy(seat => seat.Player).Count() != won.Seats.Count)
            throw new ArgumentException($"Fight {won.Id}: the player of this change is not in it, or somebody is in it twice", nameof(won));
        if (!won.Config.Tables.StageTable.TryFindById(won.Stage, out var stage)) throw new ArgumentException($"Fight {won.Id}: its config has no stage {won.Stage}", nameof(won));
        if (book.RulesOf(won.Config, stage) is not { } rules) return new([], new());

        int[] luck = [.. won.Seats.Select(seat => LuckRules.Highest(seat.PartyLuck))];
        var shared = await DropStore.FightAsync(change, won, luck, rules.RollLuck(dice.Below, luck[0], luck[1..]));

        var before = await DropStore.CounterAsync(change, won.Stage);
        var own = rules.RollOwn(dice.Below, before.WithoutMain);
        var gotMain = own.GotMain || shared.GotMain;
        // Without a main item there is nothing to wait for. What was counted before stays, should it come back.
        var after = new ClearCounter(before.Clears + 1, !rules.HasMain ? before.WithoutMain : gotMain ? 0 : before.WithoutMain + 1);
        if (!await DropStore.SaveAsync(change, won, own.Normal, gotMain, before, after))
            throw new RefusedException(StatusCode.FailedPrecondition, DropsErrorCodes.AlreadyGiven);

        var newLuck = book.LuckOf(won.Config);
        return new StageRoll(
            Gift.Of([.. own.Normal, .. shared.Rewards], () => newLuck.Start(dice.Below)),
            new() { Own = DropReplies.Loot(own.Normal), Luck = DropReplies.Loot(shared.Rewards), GotMain = gotMain, ClearsWithoutMain = after.WithoutMain });
    });
}
