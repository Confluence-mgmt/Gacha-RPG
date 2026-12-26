using Game.Server.WeeklyRaid;
using static Game.Server.Tests.WeeklyRaid.RaidSamples;

namespace Game.Server.Tests.WeeklyRaid;

public sealed class RaidRewardTests
{
    private static readonly RaidBook Book = RaidSamples.Book();
    private static readonly Guid Ann = Guid.NewGuid(), Bob = Guid.NewGuid(), Guild = Guid.NewGuid();
    private static readonly RaidState New = RaidState.New(Ann, Monday);

    /// <summary>
    /// Cores and stones three times, gold and dust always. Two rooms that began together and end together come here one after the
    /// other, because the player is locked: the second one gets what the first has left.
    /// </summary>
    [Fact]
    public void ThreeAWeek()
    {
        RaidEntry[] all = [.. Enumerable.Range(0, 6).Select(_ => Entry("wyrm_2"))]; // all of them began before the first ended
        var state = New;
        for (var win = 1; win <= all.Length; win++)
        {
            var end = Did(Book.End(state, all[win - 1], Won(), NoDice));
            Assert.Equal(win <= 3, end.IsFull);
            Assert.False(end.IsHalved);
            Assert.Equal(win, end.After.Wins);
            Dictionary<string, long> gives = new() { ["gold"] = 2_002, ["dust"] = 20 };
            if (win <= 3) (gives["raid_core"], gives["break_stone"], gives["crystals"]) = (2, 1, win < 3 ? 3 : 1);
            Assert.Equal(gives, Of(end));
            state = end.After;
        }

        // The next week begins with all of them again, and a level counts like any other.
        var next = Did(Book.End(RaidState.New(Ann, Monday.AddDays(7)), Entry("kraken_1", week: 1), Won(), NoDice));
        Assert.True(next.IsFull);
        Assert.Equal(1, Of(next)["raid_core"]);

        // Another number in the config.
        var odd = RaidSamples.Book(Odd);
        var entry = Entry("wyrm_1", odd, new(2027, 3, 5, 0, 0, 0, TimeSpan.Zero));
        var used = RaidState.New(Ann, entry.Week);
        Assert.True(Did(odd.End(used with { Wins = 1 }, entry, Won(), NoDice)).IsFull);
        Assert.False(Did(odd.End(used with { Wins = 2 }, entry, Won(), NoDice)).IsFull);
    }

    [Fact]
    public void SevenCrystals()
    {
        // 3 + 3 + 1, over two levels, and the frame with the first win of level 5.
        var first = Did(Book.End(New, Entry("wyrm_4"), Won(), NoDice));
        Assert.Equal((3L, 3L, null), (Of(first)["crystals"], first.After.Crystals, first.Frame));
        var second = Did(Book.End(first.After, Entry("wyrm_5"), Won(), NoDice));
        Assert.Equal((3L, 6L, "wyrm_frame"), (Of(second)["crystals"], second.After.Crystals, second.Frame));
        Assert.Equal(["wyrm_frame"], second.After.Frames);
        Assert.Empty(first.After.Frames); // nothing that was passed in is changed
        var third = Did(Book.End(second.After, Entry("wyrm_5"), Won(), NoDice));
        Assert.Equal((1L, 7L, null), (Of(third)["crystals"], third.After.Crystals, third.Frame));
        Assert.True(third.IsFull);

        // The seven are there at every level, for whoever has only the first one open too.
        foreach (var level in Enumerable.Range(1, 5))
            Assert.Equal(7, Enumerable.Range(0, 3).Aggregate(New, (state, _) => Did(Book.End(state, Entry($"wyrm_{level}"), Won(), NoDice)).After).Crystals);

        // All seven given, by whatever config: no line with zero.
        var none = Did(Book.End(New with { Crystals = 7 }, Entry("wyrm_5"), Won(), NoDice));
        Assert.True(none.IsFull);
        Assert.DoesNotContain("crystals", Of(none).Keys);
        Assert.Equal(7, none.After.Crystals);
        // A later config with fewer of them takes nothing back.
        Assert.Equal(9, Did(Book.End(New with { Crystals = 9 }, Entry("wyrm_5"), Won(), NoDice)).After.Crystals);

        // Once for ever: not in a later week, but the other boss has another one.
        var later = RaidState.New(Ann, Monday.AddDays(14)) with { Frames = third.After.Frames };
        Assert.Null(Did(Book.End(later, Entry("wyrm_5", week: 2), Won(), NoDice)).Frame);
        var other = Did(Book.End(later with { Week = Monday.AddDays(7) }, Entry("kraken_5", week: 1), Won(), NoDice));
        Assert.Equal("kraken_frame", other.Frame);
        Assert.Equal(2, other.After.Frames.Count);
        // "After that, gold and materials only" (13.3): it waits for the next full win.
        Assert.Null(Did(Book.End(New with { Wins = 3 }, Entry("wyrm_5"), Won(), NoDice)).Frame);
    }

    /// <summary>
    /// The table of 13.4. A lost connection is not among what the rules are told: whoever tapped before or after it is as if there
    /// had been none, and who never did is the row "no input at all".
    /// </summary>
    [Fact]
    public void DisconnectTable()
    {
        var begun = Did(Book.Begin(Guid.NewGuid(), "wyrm_5", [new(Ann, true, Guild), new(Bob, true, Guild)], Start));
        var (host, guest) = (begun.Entries[0], begun.Entries[1]);

        // Left on purpose, whatever was done before: nothing, and no full win is used up. It is over for this player all the same.
        foreach (var acted in new[] { true, false }) Nothing(host, Won(left: true, acted));
        // The host left. For the guest nothing is different.
        var end = Did(Book.End(RaidState.New(Bob, Monday), guest, Won(), NoDice));
        Assert.Equal((true, "wyrm_frame", Guild), (end.IsFull, end.Frame, end.CountsFor));
        // The server restarted, or the fight was lost: nothing is given and nothing is used up.
        foreach (var outcome in new[] { RaidOutcome.Cancelled, RaidOutcome.Lost })
            foreach (var acted in new[] { true, false })
                Nothing(host, new(outcome, Left: false, acted, IdleWinsToday: 5));

        // No input at all: three times a day like everybody, without any dice.
        var full = Did(Book.End(New, host, Won(), NoDice));
        for (var before = 0; before < 3; before++)
            Same(full, Did(Book.End(New, host, Won(acted: false, idle: before), NoDice)));
        // With a tap it is never halved, however often it was before.
        Same(full, Did(Book.End(New, host, Won(acted: true, idle: 9), NoDice)));

        // Then half (R50): gold cut and rounded down, crystals too. The rest by the dice, each thing alone.
        var luck = Did(Book.End(New, host, Won(acted: false, idle: 3), Always(4_999)));
        Assert.Equal(new() { ["gold"] = 2_502, ["dust"] = 50, ["raid_core"] = 5, ["break_stone"] = 1, ["crystals"] = 1 }, Of(luck));
        Assert.Equal((true, true, "wyrm_frame"), (luck.IsHalved, luck.IsFull, luck.Frame));
        var bad = Did(Book.End(New, host, Won(acted: false, idle: 3), Always(5_000)));
        Assert.Equal(new() { ["gold"] = 2_502, ["crystals"] = 1 }, Of(bad));
        Assert.Null(bad.Frame);
        Assert.Empty(bad.After.Frames); // still to win
        var turns = new Queue<int>([9_999, 0, 9_999, 0]);
        var mixed = Did(Book.End(New, host, Won(acted: false, idle: 3), _ => turns.Dequeue()));
        Assert.Equal(["crystals", "gold", "raid_core"], Of(mixed).Keys.Order());
        Assert.Equal("wyrm_frame", mixed.Frame);
        Assert.Empty(turns);
        // It is one of the three all the same, and only the crystals that were given count.
        Assert.Equal((1, 1L), (bad.After.Wins, bad.After.Crystals));
        // Halved after the three: gold and dust.
        var after = Did(Book.End(New with { Wins = 3 }, host, Won(acted: false, idle: 3), Always(0)));
        Assert.Equal(new() { ["gold"] = 2_502, ["dust"] = 50 }, Of(after));
        Assert.Equal((false, true), (after.IsFull, after.IsHalved));

        // Other numbers in the config: a quarter from the second time on.
        var odd = RaidSamples.Book(Odd);
        var entry = Entry("wyrm_1", odd, new(2027, 3, 5, 0, 0, 0, TimeSpan.Zero));
        var week = RaidState.New(Ann, entry.Week);
        Assert.False(Did(odd.End(week, entry, Won(acted: false, idle: 0), NoDice)).IsHalved);
        Assert.Equal(new() { ["gold"] = 2, ["raid_core"] = 5, ["crystals"] = 1 }, Of(Did(odd.End(week, entry, Won(acted: false, idle: 1), Always(8_999)))));

        static void Nothing(RaidEntry entry, RaidReport report)
        {
            var end = Did(Book.End(New, entry, report, NoDice));
            Assert.Same(New, end.After);
            Assert.Equal((false, false, null, null), (end.IsFull, end.IsHalved, end.Frame, end.CountsFor));
            Assert.Empty(end.Gives);
            Assert.True(end.Entry.IsSettled);
        }

        static void Same(RaidEnd one, RaidEnd two)
        {
            Assert.Equal(Of(one), Of(two));
            Assert.Equal((one.IsFull, one.IsHalved, one.Frame, one.CountsFor, one.After.Wins, one.After.Crystals), (two.IsFull, two.IsHalved, two.Frame, two.CountsFor, two.After.Wins, two.After.Crystals));
        }
    }

    [Fact]
    public void GuildCount()
    {
        // One player in a guild, one in another, one in none. What happens to them until the end is not asked.
        Guid other = Guid.NewGuid(), third = Guid.NewGuid();
        var begun = Did(Book.Begin(Guid.NewGuid(), "wyrm_1", [new(Ann, true, Guild), new(Bob, true, other), new(third, true, null)], Start));
        Assert.Equal([Guild, other, null], begun.Entries.Select(entry => entry.Guild));
        Assert.Equal([Guild, other, null], begun.Entries.Select(entry => Did(Book.End(RaidState.New(entry.Player, Monday), entry, Won(), NoDice)).CountsFor));

        // After the three full ones too: it is a goal for all wins (13.6). Not a halved one, not without a win.
        var entry = begun.Entries[0];
        Assert.Equal(Guild, Did(Book.End(New with { Wins = 40 }, entry, Won(), NoDice)).CountsFor);
        Assert.Equal(Guild, Did(Book.End(New, entry, Won(acted: false, idle: 2), NoDice)).CountsFor);
        Assert.Null(Did(Book.End(New, entry, Won(acted: false, idle: 3), Always(0))).CountsFor);
        Assert.Null(Did(Book.End(New, entry, Won(left: true), NoDice)).CountsFor);
        Assert.Null(Did(Book.End(New, entry, new(RaidOutcome.Lost, false, true, 0), NoDice)).CountsFor);

        // Once: a fight that was settled gives nothing again, also when it was settled without a reward.
        foreach (var report in new[] { Won(), Won(left: true) })
        {
            var end = Did(Book.End(New, entry, report, NoDice));
            Refused(RaidRefusal.AlreadySettled, Book.End(end.After, end.Entry, Won(), NoDice));
            // Also while the raid is closed: a repeat is a repeat whatever the config says.
            Refused(RaidRefusal.AlreadySettled, new RaidBook(new(null, ["all"])).End(end.After, end.Entry, Won(), NoDice));
        }
    }

    [Fact]
    public void BrokenCallers()
    {
        var entry = Entry("wyrm_1");
        Assert.Throws<ArgumentException>(() => Book.End(RaidState.New(Bob, Monday), entry, Won(), NoDice));
        Assert.Throws<ArgumentException>(() => Book.End(New with { Wins = -1 }, entry, Won(), NoDice));
        Assert.Throws<ArgumentException>(() => Book.End(New with { Crystals = -1 }, entry, Won(), NoDice));
        Assert.Throws<ArgumentException>(() => Book.End(New, entry, Won(idle: -1), NoDice));
        Assert.Throws<ArgumentException>(() => Book.End(New, entry, new((RaidOutcome)9, false, true, 0), NoDice));
        // A raid that this config has no longer: the caller took the live one, not that of the fight.
        Assert.Throws<ArgumentException>(() => Book.End(New, entry with { Raid = "gone" }, Won(), NoDice));
    }

    /// <summary>200 players, a few weeks each, everything by chance: the limits of a week hold, whatever comes in whatever order.</summary>
    [Fact]
    public void TheLimitsHoldInAnyOrder()
    {
        for (var seed = 0; seed < 200; seed++)
        {
            var dice = new Random(seed);
            Dictionary<DateOnly, RaidState> weeks = [];
            Dictionary<DateOnly, (int Full, long Crystals, int Wins)> given = [];
            IReadOnlySet<string> frames = new HashSet<string>();
            var framesGiven = new List<string>();
            var open = new List<RaidEntry>();
            for (var step = 0; step < 60; step++)
            {
                var week = dice.Next(4);
                open.Add(Entry($"{(week % 2 == 0 ? "wyrm" : "kraken")}_{dice.Next(1, 6)}", week: week));
                if (dice.Next(2) == 0) continue; // several are open at once
                var entry = open[dice.Next(open.Count)];
                open.Remove(entry);
                var state = weeks.GetValueOrDefault(entry.Week, RaidState.New(Ann, entry.Week)) with { Frames = frames };
                RaidReport report = new((RaidOutcome)dice.Next(3), dice.Next(5) == 0, dice.Next(2) == 0, dice.Next(6));
                var end = Did(Book.End(state, entry, report, dice.Next));
                (weeks[entry.Week], frames) = (end.After, end.After.Frames);
                if (end.Frame is { } frame) framesGiven.Add(frame);
                var (full, crystals, wins) = given.GetValueOrDefault(entry.Week);
                var gives = Of(end);
                given[entry.Week] = (full + (end.IsFull ? 1 : 0), crystals + gives.GetValueOrDefault("crystals"), wins + (gives.Count > 0 ? 1 : 0));
                Assert.All(end.Gives, line => Assert.True(line.Count > 0));
                if (!end.IsFull) Assert.Empty(gives.Keys.Except(["gold", "dust"]));
            }
            foreach (var (week, (full, crystals, wins)) in given)
            {
                Assert.Equal(Math.Min(3, wins), full);
                Assert.InRange(crystals, 0, 7);
                Assert.Equal((wins, crystals), (weeks[week].Wins, weeks[week].Crystals));
            }
            Assert.Equal(framesGiven.Distinct(), framesGiven);
            Assert.Equal(framesGiven.Order(), frames.Order());
        }
    }

    private static RaidEntry Entry(string raid, int week = 0) => Entry(raid, Book, Start.AddDays(7 * week));

    private static RaidEntry Entry(string raid, RaidBook book, DateTimeOffset now) => Did(book.Begin(Guid.NewGuid(), raid, [new(Ann, true, Guild)], now)).Entries.Single();
}
