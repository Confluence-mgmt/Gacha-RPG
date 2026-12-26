using Game.Contracts;
using Game.Server.Battles;
using Game.Server.Rooms;
using Game.Server.Tests.Battles;
using Game.Sim;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit.Abstractions;

namespace Game.Server.Tests.Rooms;

/// <summary>How many rooms one core carries. README.md has the numbers of a Release build.</summary>
[Collection(Alone.Name)]
public sealed class RoomCostTests(ITestOutputHelper output)
{
    [Fact]
    public void RoomsOnOneCore()
    {
        var small = Measure("small raid", RoomServer.Content, "st_tough", [.. Enumerable.Range(0, 4).Select(i => new BattleUnit { Unit = i % 2 == 0 ? "u_ace" : "u_mate", Tier = 2, MaxHealth = 9_000_000, Attack = 3_000, Defense = 400, Items = [null, null, null] })], 9_000);
        var worst = Measure("worst fight", WorstFight.Content, WorstFight.Info.Stage, WorstFight.Info.Units, 18_000);
        // A wide limit, for a Debug build on a machine that is shared: it finds a tick that became ten times dearer, no more.
        // The server itself counts while it runs, and opens no room when its loops are busy: RoomSettings.
        Assert.InRange(small, 0, 0.5);
        Assert.InRange(worst, 0, 2);
    }

    /// <returns>Milliseconds of a core for one tick of one room, in the dearest ten seconds of the fight.</returns>
    private double Measure(string name, (string Name, string Value) content, string stage, BattleUnit[] units, int most)
    {
        const int Count = 5, Part = 300;
        var beginning = Replay.Begin(BattleSamples.Load(content), stage, [.. units.Select((unit, i) => Of(unit, i))], 77);
        beginning = beginning with { Rules = RoomTerms.From(BattleSamples.Load(content)).With(beginning.Rules) };
        var rooms = Enumerable.Range(0, Count).Select(_ => Begin(beginning, stage)).ToArray();
        // One tick each before the clock starts, so that everything is compiled.
        var (now, ticks, dearest, all) = (0L, 0, 0.0, 0.0);
        Round();
        while (ticks < most && rooms[0].Fight.Room.Fight is { IsOver: false })
        {
            var before = Environment.CpuUsage.TotalTime;
            for (var i = 0; i < Part; i++) Round();
            var took = (Environment.CpuUsage.TotalTime - before).TotalMilliseconds / Part / Count;
            (dearest, all, ticks) = (Math.Max(dearest, took), all + (took * Part), ticks + Part);
        }
        Assert.True(ticks >= 3_000, $"{name} was over after {ticks} ticks"); // or it would measure something else
        output.WriteLine($"{name}: {all / ticks * 1000:F1} us a tick and room, {dearest * 1000:F1} in the dearest ten seconds; {1000.0 / 30 / 2 / (all / ticks):F0} and {1000.0 / 30 / 2 / dearest:F0} rooms on half of a core");
        return dearest;

        void Round()
        {
            now += 34;
            foreach (var (room, _) in rooms) room.Frame(now);
        }
    }

    /// <summary>Four players with a phone each, as far as there is no network in it.</summary>
    private static (LiveRoom Fight, RoomPhone[] Phones) Begin(Beginning beginning, string stage)
    {
        RoomPhone[] phones = [.. Enumerable.Range(0, 4).Select(_ => new RoomPhone(Guid.NewGuid(), Guid.NewGuid(), new Screen(), () => { }, 20, 0))];
        var room = new RaidRoom(RoomSamples.Spec, "ABCDEF", "raid", phones[0].Player, phones[0].Id, 0);
        var live = new LiveRoom(room, RoomKind.Code, 1_000, System.Diagnostics.Stopwatch.GetTimestamp, NullLogger.Instance);
        live.EnterFirst(phones[0], 0);
        foreach (var phone in phones[1..]) Assert.Null(live.Enter(phone, 0, null, () => true));
        foreach (var phone in phones) Assert.Null(live.ChooseUnits(phone, [1], RoomChoice.None, 0));
        foreach (var phone in phones) Assert.Null(live.Do(phone, 0, rules => rules.SetReady(phone.Player, phone.Id, true, rules.Version, 0)));
        room.Advance(3_000);
        var fight = new RaidFight(RoomSamples.Spec, beginning.Rules, beginning.Setup, beginning.Seed);
        Assert.True(live.Begin(new(room.Order!, stage, "", beginning, [], fight), 0));
        return (live, phones);
    }

    private static BattleUnit Of(BattleUnit unit, int seat) => new()
    {
        Unit = unit.Unit,
        Tier = unit.Tier,
        MaxHealth = unit.MaxHealth,
        Attack = unit.Attack,
        Defense = unit.Defense,
        Items = unit.Items,
        PlayerSlot = seat,
        Auto = new() { Modes = [.. Enumerable.Repeat((int)AutoMode.On, AutoState.Slots)] },
    };

    private sealed class Screen : IRoomHubReceiver
    {
        public void OnRoom(RoomInfo room) { }

        public void OnFight(RoomFightInfo fight) { }

        public void OnSteps(RoomSteps steps) { }

        public void OnResult(RoomResult result) { }

        public void OnReward(RoomReward reward) { }

        public void OnPhrase(RoomPhrase phrase) { }

        public void OnClosed(RoomClosed closed) { }
    }
}
