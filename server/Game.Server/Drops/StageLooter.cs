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
/// <param name="Payer">The host, whose Luck counts most. Alone: the player. One of the seats, whichever.</param>
/// <param name="Seats">Everybody who began it, always in the same order: also who left, because the Luck is locked at the start (13.4).</param>
public sealed record WonFight(Guid Id, string Stage, GameConfig Config, Guid Payer, IReadOnlyList<WonSeat> Seats);

/// <param name="PartyLuck">The Luck of each unit that this player brought. The highest counts, and the caps are worked out here.</param>
/// <param name="Halved">
/// Did nothing, and that too often today (13.4, ruling R50). Only read for the player of the change, so whoever gives to one
/// player need not know it of the others.
/// </param>
public sealed record WonSeat(Guid Player, IReadOnlyList<int> PartyLuck, bool Halved = false);

/// <param name="Gifts">Still to give. All of them can be given with the live config.</param>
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
            return (await box.GiveAsync(change, request, reason, roll.Gifts), roll.Loot);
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
        if (won.Seats.All(seat => seat.Player != won.Payer)) throw new ArgumentException($"Fight {won.Id}: who paid is not in it", nameof(won));
        if (!won.Config.Tables.StageTable.TryFindById(won.Stage, out var stage)) throw new ArgumentException($"Fight {won.Id}: its config has no stage {won.Stage}", nameof(won));
        if (book.RulesOf(won.Config, stage) is not { } rules) return new([], new());

        var terms = book.TermsOf(won.Config);
        int[] luck = [.. won.Seats.Select(seat => LuckRules.Highest(seat.PartyLuck))];
        var host = won.Seats.ToList().FindIndex(seat => seat.Player == won.Payer);
        var shared = await DropStore.FightAsync(change, won, luck, rules.RollLuck(dice.Below, luck[host], [.. luck[..host], .. luck[(host + 1)..]]));

        var before = await DropStore.CounterAsync(change, won.Stage);
        var halved = won.Seats.Single(seat => seat.Player == change.PlayerId).Halved;
        // Halved: the sure item waits for the next win, so that it cannot be halved away.
        var own = rules.RollOwn(dice.Below, halved ? 0 : before.WithoutMain).Normal;
        var kept = halved ? own.Concat(shared.Rewards).Select(_ => DropTable.Happens(dice.Below, terms.HalvedKeepsBp)).ToArray() : null;

        // The fight may have begun with an older config. One thing that is gone must not keep back all the rest.
        Reward[] givenOwn = [.. Given(own, kept)], givenLuck = [.. Given(shared.Rewards, kept?[own.Count..])];
        var gotMain = givenOwn.Concat(givenLuck).Any(rules.IsMain);
        // Rolled and yet not given, because the game has it no longer: as if this clear had not been. It would be used up for nothing.
        var mainIsGone = !gotMain && own.Concat(shared.Rewards).Any(rules.IsMain);
        var stands = !rules.HasMain || halved || mainIsGone;
        var after = new ClearCounter(before.Clears + 1, stands ? before.WithoutMain : gotMain ? 0 : before.WithoutMain + 1);
        if (!await DropStore.SaveAsync(change, won, own, kept, gotMain, before, after))
            throw new RefusedException(StatusCode.FailedPrecondition, DropsErrorCodes.AlreadyGiven);

        return new StageRoll(
            Gift.Of([.. givenOwn, .. givenLuck], () => terms.Luck.Start(dice.Below)),
            new()
            {
                Own = DropReplies.Loot(givenOwn),
                Luck = DropReplies.Loot(givenLuck),
                GotMain = gotMain,
                ClearsWithoutMain = after.WithoutMain,
                Halved = halved,
            });

        IEnumerable<Reward> Given(IEnumerable<Reward> rewards, bool[]? stays) => rewards.Where((reward, slot) => stays?[slot] != false && IsThere(reward));

        bool IsThere(Reward reward)
        {
            if (Gift.Of([reward], () => 0).Select(gift => gift.Problem(live)).FirstOrDefault(why => why is not null) is not { } problem) return true;
            log.LogError("Fight {Fight} should give {Player} {Reward}, but: {Problem}", won.Id, change.PlayerId, reward, problem);
            return false;
        }
    });
}
