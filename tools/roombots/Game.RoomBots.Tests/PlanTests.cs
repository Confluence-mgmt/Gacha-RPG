using Game.Sim;

namespace Game.RoomBots.Tests;

public sealed class PlanTests
{
    /// <summary>With these the check always has something to judge, however the dice of a new seed or mix fall.</summary>
    [Fact]
    public void TheCheckHasReturnersAndLeaversWhoPlayByHand()
    {
        foreach (var seed in new ulong[] { 1, 51, 777 })
        {
            var hosts = Enumerable.Range(0, 20).Select(number => Plan.ForCheck(seed, number, 180).Bots[0]).ToArray();
            foreach (var number in new[] { 0, 2, 4 }) Assert.True(hosts[number] is { IsByHand: true, LeavesAt: null, Troubles: [{ At: 20, BackAfterMs: 3_500 }] });
            foreach (var number in new[] { 6, 8, 10 }) Assert.True(hosts[number] is { IsByHand: true, LeavesAt: 40, Troubles: [] });
            Assert.Equal(Plan.Of(seed, 7, 180).ToString(), Plan.ForCheck(seed, 7, 180).ToString());
        }
    }

    [Fact]
    public void TheSameSeedIsTheSamePlan()
    {
        for (var room = 0; room < 200; room++) Assert.Equal(Text(Plan.Of(51, room, 900)), Text(Plan.Of(51, room, 900)));
        Assert.NotEqual(Text(Plan.Of(51, 3, 900)), Text(Plan.Of(51, 4, 900)));
        Assert.NotEqual(Text(Plan.Of(51, 3, 900)), Text(Plan.Of(52, 3, 900)));
    }

    /// <summary>README.md names these shares, and the report stands on them.</summary>
    [Fact]
    public void TheMixIsTheOneThatIsWrittenDown()
    {
        var rooms = Enumerable.Range(0, 10_000).Select(room => Plan.Of(1, room, 900)).ToArray();
        Near(0.55, rooms.Count(room => room.Bots.Length == 4), rooms.Length);
        Near(0.05, rooms.Count(room => room.Bots.Length == 1), rooms.Length);
        var bots = rooms.SelectMany(room => room.Bots).ToArray();
        Near(0.10, bots.Count(bot => bot.IsIdle), bots.Length);
        Near(0.10, bots.Count(bot => bot.LeavesAt is not null), bots.Length);
        Near(0.30, bots.Count(bot => bot.Troubles.Length > 0), bots.Length);
        var troubles = bots.SelectMany(bot => bot.Troubles).ToArray();
        Near(0.50, troubles.Count(one => one.How == Gone.FallsSilent), troubles.Length);
        Near(0.05, bots.Count(bot => bot.FallsOutInCountdown), bots.Length);
        Assert.All(bots, bot => Assert.InRange(bot.Line.LossBp, 0, 500));
        Assert.All(bots, bot => Assert.InRange(bot.Line.DelayMs, 10, 150));
        Assert.Contains(rooms, room => room.Bots[0].LeavesAt is not null); // the host too
        Assert.All(rooms, room => Assert.True(room.Bots.Count(bot => bot.LeavesLobby) < room.Bots.Length));
        Assert.InRange(rooms.Count(room => room.IsLeftOut), 1, rooms.Length * 3 / 100);
    }

    [Fact]
    public void OnlyARoomThatEverybodyLeavesIsLeftOut()
    {
        foreach (var room in Enumerable.Range(0, 5_000).Select(room => Plan.Of(9, room, 900)))
            Assert.Equal(room.Bots.Where(bot => !bot.LeavesLobby).All(bot => bot.LeavesAt is not null), room.IsLeftOut);
    }

    [Fact]
    public void NobodyFallsOutAfterLeaving()
    {
        foreach (var bot in Enumerable.Range(0, 5_000).SelectMany(room => Plan.Of(3, room, 900).Bots))
        {
            Assert.All(bot.Troubles, trouble => Assert.True(trouble.At < (bot.LeavesAt ?? int.MaxValue)));
            Assert.True(bot.Troubles.Zip(bot.Troubles.Skip(1)).All(two => two.First.At < two.Second.At));
            Assert.All(bot.Troubles.SkipLast(1), trouble => Assert.NotNull(trouble.BackAfterMs));
        }
    }

    [Fact]
    public void TapsComeAtTheirTicksAndAreAllowed()
    {
        var bot = Enumerable.Range(0, 50).SelectMany(room => Plan.Of(3, room, 900).Bots).First(bot => !bot.IsIdle);
        var taps = bot.Taps().Take(2_000).ToArray();
        Assert.Equal(taps, bot.Taps().Take(2_000));
        Assert.True(taps.Zip(taps.Skip(1)).All(two => two.First.Tick < two.Second.Tick));
        Assert.InRange(taps[^1].Tick / 2_000.0 / SimInfo.TicksPerSecond, 0.5, 2); // seconds from one to the next
        Assert.DoesNotContain(taps, tap => tap.Action == InputAction.Continue);
        Assert.True(taps.Select(tap => tap.Action).Distinct().Count() >= 8);
        Assert.Empty(Enumerable.Range(0, 100).SelectMany(room => Plan.Of(3, room, 900).Bots).First(one => one.IsIdle).Taps());
    }

    private static string Text(RoomPlan plan) => plan.ToString();

    private static void Near(double share, int count, int of) => Assert.InRange((double)count / of, share - 0.02, share + 0.02);
}
