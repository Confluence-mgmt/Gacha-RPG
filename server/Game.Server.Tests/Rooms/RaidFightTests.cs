using Game.Contracts;
using Game.Server.Rooms;
using Game.Sim;

namespace Game.Server.Tests.Rooms;

/// <summary>The fight of a room with the real sim. Time is ticks, and the test plays them.</summary>
public sealed class RaidFightTests
{
    private const ulong Seed = 0x9E37_79B9_7F4A_7C15;
    private static readonly RoomRules Rules = RoomSamples.Odd; // auto after 120 ticks, taps up to 21 ticks old

    [Fact]
    public void EveryPhoneHasTheSameFight()
    {
        var order = RoomSamples.Order(3);
        var fight = Fight(order);
        // The phones build their battle from the config themselves. One gets each tick live, one gets the whole log at the end.
        var live = Battle.Create(RoomSamples.Rules, RoomSamples.Setup(order), fight.Seed);
        var silent = Battle.Create(RoomSamples.Rules, RoomSamples.Setup(order), fight.Seed);
        Assert.Equal(fight.Hash, live.StateHash());
        var rejected = 0;
        for (var i = 0; !fight.IsOver; i++)
        {
            if (i % 40 == 7) fight.Offer(i / 40 % 3, Tap(fight, i / 40 % 3 + (i / 40 % 3 == 0 ? 0 : 1), i % 80 == 7 ? InputAction.Arts : InputAction.Skill));
            if (i == 100) fight.Lost(2);
            if (i == 400) fight.Back(2);
            if (i == 500) fight.Leave(1);
            live.Step(fight.Step());
            silent.Step();
            for (var e = 0; e < live.Events.Count; e++) rejected += live.Events[e].Type == BattleEventType.InputRejected ? 1 : 0;
            Assert.Equal(fight.Hash, live.StateHash());
        }
        Assert.True(fight.IsWon);
        Assert.Equal(fight.Hash, Replay(fight, order).StateHash());

        // The taps really did something, else equal hashes would say nothing about them.
        Assert.NotEqual(fight.Hash, silent.StateHash());
        Assert.InRange(rejected, 0, fight.Log.Count / 2);
        Assert.NotEqual(fight.Hash, Replay(fight, order, fight.Seed + 1).StateHash());
    }

    [Fact]
    public void ATapCountsInTheNextTick()
    {
        var fight = Fight(RoomSamples.Order(4));
        Play(fight, 10);
        Assert.Null(fight.Offer(2, Tap(fight, 2, InputAction.Skill) with { SeenTick = 4 }));
        var played = Assert.Single(fight.Step().ToArray());
        Assert.Equal((11, 2, 0, InputAction.Skill), (played.Tick, played.PlayerSlot, played.UnitSlot, played.Action));
        Assert.Equal(ActionSlot.Skill, fight.State.Units[2].Action.Slot);
        Assert.Empty(fight.Step().ToArray());
        Assert.Equal([false, false, true, false], Enumerable.Range(0, 4).Select(fight.Acted));
    }

    [Fact]
    public void OnlyOnesOwnUnits()
    {
        var fight = Fight(RoomSamples.Order(3)); // places 0 and 1 are the host's
        Assert.Null(fight.Offer(0, Tap(fight, 1)));
        Assert.Null(fight.Offer(1, Tap(fight, 2)));
        foreach (var (seat, unit) in new[] { (0, 2), (1, 0), (1, 1), (1, 3), (2, 2), (0, 4), (0, -1), (0, int.MaxValue), (0, int.MinValue) })
            Refused(RoomsErrorCodes.NotYourUnit, fight, seat, Tap(fight, unit));
    }

    [Fact]
    public void NeitherThePastNorTheFuture()
    {
        var fight = Fight(RoomSamples.Order(4));
        Play(fight, 50);
        foreach (var tick in new[] { 51, 5_000, int.MaxValue }) Refused(RoomsErrorCodes.InputAhead, fight, 0, Tap(fight, 0) with { SeenTick = tick });
        foreach (var tick in new[] { 28, 0, -1, int.MinValue }) Refused(RoomsErrorCodes.InputLate, fight, 0, Tap(fight, 0) with { SeenTick = tick });
        Assert.Null(fight.Offer(0, Tap(fight, 0) with { SeenTick = 29 }));
        Assert.Null(fight.Offer(0, Tap(fight, 0) with { SeenTick = 50 }));
    }

    [Theory]
    [InlineData(InputAction.Continue, -1)] // costs crystals in the story, and nobody paid
    [InlineData((InputAction)99, -1)]
    [InlineData((InputAction)(-1), -1)]
    [InlineData((InputAction)int.MinValue, -1)]
    [InlineData(InputAction.Skill, -2)]
    [InlineData(InputAction.SetAuto, -1)]
    [InlineData(InputAction.SetAuto, 15)]
    [InlineData(InputAction.SetAutoArts, 3)]
    [InlineData(InputAction.SetAutoArts, -1)]
    public void InventedInputsAreRefused(InputAction action, int target)
    {
        var fight = Fight(RoomSamples.Order(4));
        Refused(ErrorCodes.BadRequest, fight, 0, Tap(fight, 0, action) with { Target = target });
        Refused(ErrorCodes.BadRequest, fight, 0, Tap(fight, 0) with { Id = Guid.Empty });
    }

    [Fact]
    public void NoContinueAfterADefeat()
    {
        var fight = new RaidFight(Rules, RoomSamples.Rules, RoomSamples.Setup(RoomSamples.Order(2), health: 1), Seed);
        while (!fight.IsOver) fight.Step();
        Assert.False(fight.IsWon);
        var (tick, hash) = (fight.Tick, fight.Hash);
        Refused(RoomsErrorCodes.NoFight, fight, 0, Tap(fight, 0, InputAction.Continue));
        Refused(RoomsErrorCodes.NoFight, fight, 0, Tap(fight, 0));
        Assert.True(fight.Step().IsEmpty);
        Assert.Equal((tick, hash), (fight.Tick, fight.Hash));
    }

    /// <summary>
    /// Each second the boss is healed and then burns, at the same moment. So the last flame can take more than there was before the tick.
    /// Of every fight the seats together have its health and all that was healed: blows, flames, and no more than was there.
    /// </summary>
    [Fact]
    public void TheSeatsTogetherHaveAllThatTheBossLost()
    {
        var (order, flames, lastFlame) = (RoomSamples.Order(2), 0L, 0);
        var plain = RoomSamples.Setup(order, health: 900_000);
        var heal = new EffectConfig { Id = 9_001, Kind = EffectKind.Heal, Target = EffectTarget.AllEnemies, Amount = 200, DurationTicks = SimInfo.Forever };
        var burn = new EffectConfig { Id = 9_002, Kind = EffectKind.Ailment, StatusKind = StatusKind.Burn, Target = EffectTarget.AllEnemies, ChanceBp = 1_000_000, DurationTicks = 600 * SimInfo.TicksPerSecond };
        for (var health = 20_000; health < 24_000; health += 10)
        {
            var setup = plain with
            {
                Players = [.. plain.Players.Select((unit, i) => i > 0 ? unit : unit with { Unit = unit.Unit with { Passives = [heal, burn] } })],
                Waves = [.. plain.Waves.Select(wave => wave with { Enemies = [.. wave.Enemies.Select(enemy => enemy with { Unit = enemy.Unit with { MaxHealth = health } })] })],
            };
            var fight = new RaidFight(Rules, RoomSamples.Rules, setup, Seed);
            var phone = Battle.Create(RoomSamples.Rules, setup, Seed);
            var (healed, before) = (0L, 0L);
            while (!fight.IsOver)
            {
                before = phone.State.Units[phone.State.PlayerCount].Health;
                phone.Step(fight.Step());
                for (var i = 0; i < phone.Events.Count; i++)
                {
                    var one = phone.Events[i];
                    if (one.Target != phone.State.PlayerCount) continue;
                    if (one.Type == BattleEventType.Healed) healed += one.Amount;
                    if (one.Type != BattleEventType.DamageOverTime) continue;
                    flames += one.Amount;
                    if (one.Amount > before) lastFlame++;
                }
            }
            Assert.True(fight.IsWon);
            Assert.True(healed > 0);
            Assert.Equal(health + healed, fight.DamageOf(0) + fight.DamageOf(1));
        }
        Assert.True(flames > 0);
        Assert.True(lastFlame > 0); // else the order of heal and flame would not matter in any of them
    }

    [Fact]
    public void AFloodOfTapsIsCutOff()
    {
        var fight = Fight(RoomSamples.Order(4));
        var let = Enumerable.Range(0, 1_000).Count(_ => fight.Offer(0, Tap(fight, 0)) is null);
        Assert.Equal(7, let);
        Refused(ErrorCodes.TooManyRequests, fight, 0, Tap(fight, 0));
        Assert.Null(fight.Offer(1, Tap(fight, 1))); // the others notice nothing
        Play(fight, 9); // 3 a second: one more after 10 ticks
        Refused(ErrorCodes.TooManyRequests, fight, 0, Tap(fight, 0));
        Play(fight, 1);
        Assert.Null(fight.Offer(0, Tap(fight, 0)));
        Refused(ErrorCodes.TooManyRequests, fight, 0, Tap(fight, 0));
        Play(fight, 600);
        Assert.Equal(7, Enumerable.Range(0, 100).Count(_ => fight.Offer(0, Tap(fight, 0)) is null));
    }

    [Fact]
    public void TheSameTapTwiceCountsOnce()
    {
        var fight = Fight(RoomSamples.Order(4));
        var tap = Tap(fight, 0);
        Assert.Null(fight.Offer(0, tap));
        Assert.Null(fight.Offer(0, tap));
        Play(fight, 21);
        Assert.Null(fight.Offer(0, tap)); // sent again after a short hole
        Play(fight, 1);
        Assert.Equal(RoomsErrorCodes.InputLate, fight.Offer(0, tap)); // and too late for a third time
        Assert.Single(fight.Log);
        // Somebody else's id is no hindrance.
        Assert.Null(fight.Offer(1, Tap(fight, 1) with { Id = tap.Id }));
        Assert.Equal(2, fight.Log.Count + 1);
    }

    [Fact]
    public void AutoAfterAWhileAndBackAsItWas()
    {
        var order = RoomSamples.Order(2); // places 0 and 1, 2 and 3
        var fight = Fight(order);
        Play(fight, 5);
        Assert.Null(fight.Offer(1, Tap(fight, 3) with { Action = InputAction.SetAuto, Target = SetAuto(AutoSlot.Skill, AutoMode.BossOnly) }));
        Assert.Null(fight.Offer(1, Tap(fight, 3) with { Action = InputAction.SetAutoArts, Target = (int)AutoArts.SuperArts }));
        Play(fight, 1);
        var before = Modes(fight, 3);
        Assert.Equal("BossOnly Off Off Off Off", before);

        fight.Lost(1);
        Assert.Equal(RoomsErrorCodes.NotInRoom, fight.Offer(1, Tap(fight, 3)));
        Play(fight, 120);
        Assert.Equal(before, Modes(fight, 3));
        Play(fight, 1);
        Assert.Equal("On On On On On", Modes(fight, 2));
        Assert.Equal("On On On On On", Modes(fight, 3));
        Assert.Equal("Off Off Off Off Off", Modes(fight, 0));
        Assert.Equal(AutoArts.SuperArts, fight.State.Units[3].Auto.Arts);
        var log = fight.Log.Count;
        Play(fight, 200);
        Assert.Equal(log, fight.Log.Count); // once is enough
        Assert.False(fight.Acted(0) || fight.HasLeft(1));

        // The phone comes back, plays the log and is where the fight is.
        fight.Back(1);
        Assert.Equal(fight.Hash, Replay(fight, order).StateHash());
        Assert.Null(fight.Offer(1, Tap(fight, 2) with { Action = InputAction.SetAuto, Target = SetAuto(AutoSlot.Equip1, AutoMode.BossOnly) }));
        Play(fight, 1);
        Assert.Equal(before, Modes(fight, 3));
        Assert.Equal("Off Off BossOnly Off Off", Modes(fight, 2)); // what is newer stays
        Assert.Equal(fight.Hash, Replay(fight, order).StateHash());

        // A second time works like the first, and brings back what holds by now, not what held then.
        Assert.Null(fight.Offer(1, Tap(fight, 3) with { Action = InputAction.SetAuto, Target = SetAuto(AutoSlot.Skill, AutoMode.On) }));
        Play(fight, 1);
        fight.Lost(1);
        Play(fight, 121);
        Assert.Equal("On On On On On", Modes(fight, 3));
        fight.Back(1);
        Play(fight, 1);
        Assert.Equal("On Off Off Off Off", Modes(fight, 3));
    }

    [Fact]
    public void BackInTimeNoticesNothing()
    {
        var fight = Fight(RoomSamples.Order(4));
        fight.Lost(1);
        Play(fight, 120);
        fight.Back(1);
        Play(fight, 200);
        Assert.Empty(fight.Log);
        Assert.Null(fight.Offer(1, Tap(fight, 1)));
    }

    [Fact]
    public void LostTwiceCountsFromTheFirst()
    {
        var fight = Fight(RoomSamples.Order(4));
        fight.Lost(1);
        Play(fight, 90);
        fight.Lost(1);
        Play(fight, 31);
        Assert.Equal("On On On On On", Modes(fight, 1));
    }

    [Fact]
    public void LeavingIsForGoodAndAutoTakesOverAtOnce()
    {
        var fight = Fight(RoomSamples.Order(4));
        fight.Offer(3, Tap(fight, 3) with { Action = InputAction.SetAuto, Target = SetAuto(AutoSlot.Skill, AutoMode.BossOnly) });
        fight.Leave(3);
        Play(fight, 1);
        Assert.Equal("On On On On On", Modes(fight, 3));
        Refused(RoomsErrorCodes.Left, fight, 3, Tap(fight, 3));
        var log = fight.Log.Count;
        fight.Back(3);
        Play(fight, 1);
        Assert.Equal("On On On On On", Modes(fight, 3));
        Assert.Equal(log, fight.Log.Count);
        Assert.True(fight.HasLeft(3));
        Assert.False(fight.IsOver);
    }

    [Fact]
    public void LeavingRightAfterComingBack()
    {
        var fight = Fight(RoomSamples.Order(4));
        fight.Lost(2);
        Play(fight, 125);
        fight.Back(2);
        fight.Leave(2); // the old settings are on their way at this moment
        fight.Leave(3); // nobody has to wait for the settings of somebody else
        Play(fight, 1);
        Assert.Equal("On On On On On", Modes(fight, 3));
        Play(fight, 1);
        Assert.Equal("On On On On On", Modes(fight, 2));
    }

    [Fact]
    public void WhoeverHasWonCannotLoseItByLeaving()
    {
        var fight = new RaidFight(Rules, RoomSamples.Rules, RoomSamples.Setup(RoomSamples.Order(2), AutoMode.On), Seed);
        fight.Leave(1);
        while (!fight.IsOver) fight.Step();
        Assert.True(fight.IsWon);
        fight.Leave(0);
        Assert.Equal((false, true), (fight.HasLeft(0), fight.HasLeft(1)));
    }

    [Fact]
    public void NobodyLeftToFightFor()
    {
        var fight = Fight(RoomSamples.Order(2));
        Play(fight, 5);
        fight.Leave(0);
        Assert.False(fight.IsOver);
        fight.Leave(1);
        Assert.True(fight.IsOver);
        Assert.False(fight.IsWon);
    }

    [Fact]
    public void AllLostFightOn()
    {
        var fight = Fight(RoomSamples.Order(2));
        fight.Lost(0);
        fight.Lost(1);
        while (!fight.IsOver) fight.Step();
        Assert.True(fight.IsWon);
        Assert.False(fight.HasLeft(0) || fight.Acted(0) || fight.Acted(1));
    }

    [Fact]
    public void UnitsStandInTheOrderOfTheSeats()
    {
        var setup = RoomSamples.Setup(RoomSamples.Order(3));
        Assert.Equal([(0, 0), (0, 1), (1, 0), (2, 0)], setup.Players.Select(unit => (unit.PlayerSlot, unit.UnitSlot)));
        Assert.Equal([9_100, 9_101, 9_200, 9_300], setup.Players.Select(unit => unit.Unit.MaxHealth));
    }

    private static RaidFight Fight(FightOrder order) => new(Rules, RoomSamples.Rules, RoomSamples.Setup(order), Seed);

    private static void Play(RaidFight fight, int ticks)
    {
        for (var i = 0; i < ticks; i++) fight.Step();
        Assert.False(fight.IsOver);
    }

    private static Tap Tap(RaidFight fight, int unit, InputAction action = InputAction.Skill) => new(Guid.NewGuid(), fight.Tick, unit, action);

    private static int SetAuto(AutoSlot slot, AutoMode mode) => BattleInput.SetAuto(0, 0, 0, slot, mode).TargetSlot;

    private static string Modes(RaidFight fight, int unit) =>
        string.Join(" ", Enum.GetValues<AutoSlot>().Select(slot => fight.State.Units[unit].Auto[slot]));

    /// <summary>What a phone does that comes back.</summary>
    private static Battle Replay(RaidFight fight, FightOrder order, ulong? seed = null)
    {
        var battle = Battle.Create(RoomSamples.Rules, RoomSamples.Setup(order), seed ?? fight.Seed);
        var log = fight.Log.ToArray();
        for (var next = 0; battle.State.Tick < fight.Tick;)
        {
            var first = next;
            while (next < log.Length && log[next].Tick == battle.State.Tick + 1) next++;
            battle.Step(log.AsSpan(first..next));
        }
        return battle;
    }

    /// <summary>The code, and no trace: neither in the log nor in the tick that follows.</summary>
    private static void Refused(string code, RaidFight fight, int seat, in Tap tap)
    {
        var (log, acted) = (fight.Log.Count, fight.Acted(seat));
        Assert.Equal(code, fight.Offer(seat, tap));
        Assert.Equal((log, acted), (fight.Log.Count, fight.Acted(seat)));
    }
}
