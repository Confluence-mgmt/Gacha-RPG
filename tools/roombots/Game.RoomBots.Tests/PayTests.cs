using Game.Contracts;

namespace Game.RoomBots.Tests;

/// <summary>One won fight, one lost, and what two players have after them. Each harm is one that a server could do.</summary>
public sealed class PayTests
{
    private const int Level = 69;

    private static readonly Guid Host = Guid.NewGuid(), Guest = Guid.NewGuid();

    private static readonly Prizes Prizes = new(new Dictionary<string, Prize> { ["st"] = new(15, 1_001, 150) }, [100, 300]);

    [Fact]
    public void WhatTheRulesSayIsGood() => Assert.Empty(Judge(Good));

    public static TheoryData<string, Func<Ledger, Ledger>> Harms => new()
    {
        { "nobody was paid", all => Seats(all, 0, seat => seat with { State = "owed", Reward = null, HasDrops = false }) },
        { "no reward is written down", all => Seats(all, 0, seat => seat with { Reward = null }) },
        { "no drops", all => Seats(all, 0, seat => seat with { HasDrops = false }) },
        { "drops for a defeat", all => Seats(all, 1, seat => seat with { HasDrops = true }) },
        { "a win for a defeat", all => Seats(all, 1, seat => seat with { Reward = Won(all.Fights[1].Fight, 150) }) },
        { "rank XP for another stage", all => Seats(all, 0, seat => seat with { Reward = Won(all.Fights[0].Fight, 151) }) },
        { "half without a reason", all => Seats(all, 0, seat => seat with { Reward = Won(all.Fights[0].Fight, 75, isHalf: true) }) },
        { "the energy of a defeat stays away", all => Fight(all, 1, fight => fight with { Back = null }) },
        { "less energy came back", all => Fight(all, 1, fight => fight with { Back = 14 }) },
        { "energy for a win", all => Fight(all, 0, fight => fight with { Back = 15 }) },
        { "the fight was too cheap", all => Fight(all, 0, fight => fight with { Paid = 14 }) },
        { "energy twice", all => Purse(all, purse => purse with { Energy = purse.Energy + 15 }) },
        { "rank XP twice", all => Purse(all, purse => purse with { RankXp = 200 }) },
        { "a rank for nothing", all => Purse(all, purse => purse with { Rank = 3 }) },
        { "no unit XP", all => Purse(all, purse => purse with { Units = new Dictionary<long, (int, long)> { [7] = (Level, 0) } }) },
        { "unit XP twice", all => Purse(all, purse => purse with { Units = new Dictionary<long, (int, long)> { [7] = (Level, 2_002) } }) },
        { "a level for nothing", all => Purse(all, purse => purse with { Units = new Dictionary<long, (int, long)> { [7] = (Level, 1_001), [8] = (Level + 1, 0) } }) },
    };

    [Theory]
    [MemberData(nameof(Harms))]
    public void AnythingElseIsWrong(string what, Func<Ledger, Ledger> harm) => Assert.True(Judge(harm(Good)).Length > 0, what);

    /// <summary>13.4: three wins of a day in full, then half.</summary>
    [Fact]
    public void WhoDoesNothingGetsHalfFromTheFourthWinOn()
    {
        Assert.Empty(Judge(Idle(day => 0, 150, 150, 150, 75)));
        Assert.NotEmpty(Judge(Idle(day => 0, 150, 150, 150, 150)));
        Assert.NotEmpty(Judge(Idle(day => 0, 150, 150, 75, 75)));
        Assert.Empty(Judge(Idle(day => day / 2, 150, 150, 150, 150)));
    }

    [Fact]
    public void WhoLeftHasNothing()
    {
        var all = Good;
        Assert.Empty(Judge(new([all.Fights[0] with { Seats = [all.Fights[0].Seats[0], new(Guest, [9], "none", false, null, false)] }], [all.Players[0] with { Energy = Pay.Energy - 15 }, new(Guest, Pay.Energy, 1, 0, new Dictionary<long, (int, long)> { [9] = (Level, 0) })])));
        Assert.NotEmpty(Judge(new([all.Fights[0] with { Seats = [all.Fights[0].Seats[0], new(Guest, [9], "none", false, null, true)] }], [])));
    }

    private static string[] Judge(Ledger all) => [.. Pay.WhatIsWrong(all, Prizes, Level)];

    private static Ledger Good
    {
        get
        {
            var (won, lost) = (Guid.NewGuid(), Guid.NewGuid());
            return new(
                [
                    new(won, "won", 900, 7) { Stage = "st", Payer = Host, Paid = 15, Seats = [new(Host, [7], "paid", true, Won(won, 150), true)] },
                    new(lost, "lost", 900, 7) { Stage = "st", Payer = Host, Paid = 15, Back = 15, Seats = [new(Host, [7], "paid", true, new() { Fight = lost, Outcome = RoomOutcome.Lost }, false)] },
                ],
                [new(Host, Pay.Energy - 15, 2, 50, new Dictionary<long, (int, long)> { [7] = (Level, 1_001), [8] = (Level, 0) })]);
        }
    }

    private static Ledger Idle(Func<int, int> dayOf, params int[] ranks) => new(
        [.. ranks.Select((rank, i) => Guid.NewGuid() is var id ? new SavedFight(id, "won", 900, 7)
        {
            Stage = "st", Payer = Guest, Paid = 15, EndedAt = new DateTimeOffset(2026, 12, 1, 5, i, 0, TimeSpan.Zero).AddDays(dayOf(i)), Seats = [new(Host, [7], "paid", false, Won(id, rank, rank == 75), true)],
        } : null!)], []);

    private static RoomReward Won(Guid fight, int rank, bool isHalf = false) => new()
    {
        Fight = fight,
        Outcome = RoomOutcome.Won,
        Rank = new() { Gained = rank },
        Units = [new()],
        Loot = new() { Own = [new()], Halved = isHalf },
    };

    private static Ledger Fight(Ledger all, int which, Func<SavedFight, SavedFight> harm) => all with { Fights = [.. all.Fights.Select((fight, i) => i == which ? harm(fight) : fight)] };

    private static Ledger Seats(Ledger all, int which, Func<SavedSeat, SavedSeat> harm) => Fight(all, which, fight => fight with { Seats = [.. fight.Seats.Select(harm)] });

    private static Ledger Purse(Ledger all, Func<Purse, Purse> harm) => all with { Players = [.. all.Players.Select(harm)] };
}
