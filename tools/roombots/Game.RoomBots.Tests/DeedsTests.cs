using Game.Sim;

namespace Game.RoomBots.Tests;

/// <summary>Section 13.4 as the judge reads it from the inputs. One player in seat 0 with one unit, in a fight of 600 ticks, and what the server played for them.</summary>
public sealed class DeedsTests
{
    private const int Length = 600;

    private static readonly BattleInput Off = Auto(5, AutoSlot.Skill, AutoMode.Off);

    [Fact]
    public void ATapCountsOnce()
    {
        var good = Play([Skill(11)], phone => Tap(phone, 10, null));
        Assert.Empty(good.Wrong);
        Assert.Equal((1, 0), (good.InTheClear, good.Refused));
        Assert.Contains("never came back", Assert.Single(Play([], phone => Tap(phone, 10, null)).Wrong));
        Assert.Contains("never came back", Play([Skill(10)], phone => Tap(phone, 10, null)).Wrong[0]); // it cannot be from before
        Assert.Contains("never came back", Play([Skill(42)], phone => Tap(phone, 10, null)).Wrong[0]); // nor from so much later
        Assert.Contains("nobody tapped that", Assert.Single(Play([Skill(11), Skill(12)], phone => Tap(phone, 10, null)).Wrong));
        Assert.Contains("nobody tapped that", Assert.Single(Play([Skill(11)], _ => { }).Wrong));
    }

    [Fact]
    public void ATapThatWasSentTwiceCountsOnce()
    {
        Assert.Equal(1, Play([Skill(11)], phone => Tap(phone, 10, null, null)).Repeated);
        Assert.Single(Play([Skill(11), Skill(14)], phone => Tap(phone, 10, null, null)).Wrong);
    }

    [Fact]
    public void ARefusedTapDoesNotCountAndOneWithoutAnswerMay()
    {
        var refused = Play([], phone => Tap(phone, 10, "too_late"));
        Assert.Empty(refused.Wrong);
        Assert.Equal((1, 1), (refused.InTheClear, refused.Refused));
        Assert.Single(Play([Skill(11)], phone => Tap(phone, 10, "too_late")).Wrong);
        Assert.Empty(Play([Skill(11)], phone => Tap(phone, 10, [])).Wrong);
        Assert.Empty(Play([], phone => Tap(phone, 10, [])).Wrong);
        // So short before the end nobody can say.
        Assert.Equal((0, 0), Play([], phone => Tap(phone, Length - 59, "no_fight")) is var late ? (late.InTheClear, late.Refused) : default);
    }

    [Fact]
    public void TheLastTapOfALeaverAndOfABrokenLineMayBeGone()
    {
        Assert.Empty(Play([Auto(204, AutoSlot.Skill)], phone => { Tap(phone, 199, null); phone.Leaves = (200, 202); }, Off).Wrong);
        Assert.Empty(Play([], phone => { Tap(phone, 199, null); phone.Dropped.Enqueue("?"); }).Wrong);
    }

    [Fact]
    public void AutoTakesOverThreeSecondsAfterALoss()
    {
        foreach (var how in Enum.GetValues<Gone>())
        {
            var good = Play([Auto(201, AutoSlot.Skill)], phone => phone.Absences.Add(new(100, how)), Off);
            Assert.Empty(good.Wrong);
            Assert.Equal(1, good.TakenOver);
            Assert.Contains("not on auto", Assert.Single(Play([], phone => phone.Absences.Add(new(100, how)), Off).Wrong));
            Assert.Contains("not on auto", Assert.Single(Play([Auto(281, AutoSlot.Skill)], phone => phone.Absences.Add(new(100, how)), Off).Wrong)); // too late
        }
        Assert.Contains("the player was there", Assert.Single(Play([Auto(190, AutoSlot.Skill)], _ => { }, Off).Wrong));
        Assert.Contains("the player was there", Assert.Single(Play([Auto(99, AutoSlot.Skill)], phone => phone.Absences.Add(new(100, Gone.FallsSilent) { Back = 120 }), Off).Wrong));
    }

    /// <summary>One line can have been silent before the phone hung up. Two of two cannot.</summary>
    [Fact]
    public void AutoThatDoesNotWaitIsRed()
    {
        foreach (var (first, second, isGood) in new[] { (191, 191, true), (190, 191, true), (190, 190, false) })
        {
            RoomFacts[] rooms = [.. new[] { first, second }.Select(tick => Room([Auto(tick, AutoSlot.Skill)], phone => phone.Absences.Add(new(100, Gone.HangsUp)), Off))];
            Assert.Equal(isGood, Judge.Of(rooms, new(), []).Deeds.IsGood);
        }
        Assert.Equal(0, Play([Auto(150, AutoSlot.Skill)], phone => phone.Absences.Add(new(100, Gone.FallsSilent)), Off).Early);
    }

    [Fact]
    public void WhoComesBackFindsAutoAsItWas()
    {
        var good = Play([Auto(201, AutoSlot.Skill), Auto(301, AutoSlot.Skill, AutoMode.Off)], phone => phone.Absences.Add(new(100, Gone.HangsUp) { Back = 300 }), Off);
        Assert.Empty(good.Wrong);
        Assert.Equal((1, 1), (good.TakenOver, good.Restored));
        Assert.Contains("not as it was", Assert.Single(Play([Auto(201, AutoSlot.Skill)], phone => phone.Absences.Add(new(100, Gone.HangsUp) { Back = 300 }), Off).Wrong));
        // Back in time: nothing happens.
        Assert.Empty(Play([], phone => phone.Absences.Add(new(100, Gone.HangsUp) { Back = 150 }), Off).Wrong);
    }

    [Fact]
    public void AnotherLossRightAfterTheWayBack()
    {
        Assert.Empty(Play(
            [Auto(201, AutoSlot.Skill), Auto(301, AutoSlot.Skill, AutoMode.Off), Auto(395, AutoSlot.Skill)], phone => phone.Absences.AddRange([new(100, Gone.HangsUp) { Back = 300 }, new(300, Gone.HangsUp)]), Off).Wrong);
        // Back before auto takes over again: what the server switched in 301 belongs to the first way back.
        var good = Play([Auto(201, AutoSlot.Skill), Auto(301, AutoSlot.Skill, AutoMode.Off)], phone => phone.Absences.AddRange([new(100, Gone.HangsUp) { Back = 300 }, new(300, Gone.HangsUp) { Back = 350 }]), Off);
        Assert.Empty(good.Wrong);
        Assert.Equal((1, 1), (good.TakenOver, good.Restored));
    }

    [Fact]
    public void AutoTakesOverAtOnceFromWhoeverLeaves()
    {
        var good = Play([Auto(204, AutoSlot.Skill)], phone => phone.Leaves = (200, 202), Off);
        Assert.Empty(good.Wrong);
        Assert.Equal(1, good.TakenOverFromLeaver);
        Assert.Contains("it left in tick 202", Assert.Single(Play([], phone => phone.Leaves = (200, 202), Off).Wrong));
        Assert.Contains("it left in tick 202", Assert.Single(Play([Auto(290, AutoSlot.Skill)], phone => phone.Leaves = (200, 202), Off).Wrong));
    }

    /// <summary>
    /// The connection stayed and auto played for 3 seconds of silence: right only when the line itself let nothing through at that moment. On a line without loss there is no hole, whatever the server says.
    /// </summary>
    [Fact]
    public void AutoWhileThePlayerIsThereNeedsAHoleInTheLine()
    {
        BattleInput[] played = [Auto(201, AutoSlot.Skill), Auto(231, AutoSlot.Skill, AutoMode.Off)];
        var good = Play(played, phone => phone.Holes.Enqueue(new(105, 225, 4_000)), Off);
        Assert.Empty(good.Wrong);
        Assert.Equal((1, 0), (good.WhileSilent, good.TakenOver));

        Assert.Equal(2, Play(played, _ => { }, Off).Wrong.Count(why => why.Contains("the player was there", StringComparison.Ordinal)));
        foreach (var from in new[] { 0, 20, 113, 190, 300 }) // another time, or not yet 3 seconds
            Assert.Equal(2, Play(played, phone => phone.Holes.Enqueue(new(from, from + 120, 4_000)), Off).Wrong.Count);
    }

    [Fact]
    public void AfterAHoleAutoIsExactlyAsItWas()
    {
        static void Hole(PhoneFacts phone) => phone.Holes.Enqueue(new(105, 225, 4_000));
        Assert.Contains("not as it was", Assert.Single(Play([Auto(201, AutoSlot.Skill)], Hole, Off).Wrong));
        Assert.Single(Play([Auto(201, AutoSlot.Skill), Auto(330, AutoSlot.Skill, AutoMode.Off)], Hole, Off).Wrong, why => why.Contains("not as it was", StringComparison.Ordinal)); // too late
        Assert.Equal(2, Play([Auto(201, AutoSlot.Skill), Auto(231, AutoSlot.Skill, AutoMode.BossOnly)], Hole, Off).Wrong.Count); // another setting
        Assert.Contains("the server switched auto in tick 231", Assert.Single(Play([Auto(201, AutoSlot.Skill), Auto(231, AutoSlot.Skill, AutoMode.Off), Auto(231, AutoSlot.Arts, AutoMode.Off)], Hole, Off).Wrong)); // one more
        // The player hangs up before the line lets anything through again.
        Assert.Empty(Play([Auto(201, AutoSlot.Skill)], phone =>
        {
            phone.Holes.Enqueue(new(105, null, 4_000));
            phone.Absences.Add(new(220, Gone.HangsUp));
        }, Off).Wrong);
    }

    /// <summary>One phone for a third of a minute: 5, and nothing more for the time.</summary>
    [Fact]
    public void ManyHolesAreRed()
    {
        foreach (var (count, isGood) in new[] { (5, true), (6, false) })
        {
            RoomFacts[] rooms = [.. Enumerable.Range(0, count).Select(_ => Room([Auto(201, AutoSlot.Skill), Auto(231, AutoSlot.Skill, AutoMode.Off)], phone => phone.Holes.Enqueue(new(105, 225, 4_000)), Off))];
            Assert.Equal(isGood, Judge.Of(rooms, new(), []).Deeds.IsGood);
        }
    }

    [Fact]
    public void TooManyRefusedTapsAreRed()
    {
        // 10 for one hole in one line, and one in ten.
        foreach (var (refused, isGood) in new[] { (15, true), (16, false) })
        {
            var room = Room([.. Enumerable.Range(0, 50 - refused).Select(i => Skill((10 * i) + 1))], phone =>
            {
                for (var i = 0; i < 50; i++) Tap(phone, 10 * i, i < 50 - refused ? null : "no");
            });
            Assert.Equal(isGood, Judge.Of([room], new(), []).Deeds.IsGood);
        }
    }

    private static Deeds Play(BattleInput[] played, Action<PhoneFacts> what, params BattleInput[] first) => new(Room(played, what, first));

    private static RoomFacts Room(BattleInput[] played, Action<PhoneFacts> what, params BattleInput[] first)
    {
        var plan = new BotPlan(0, new(0, 0, 0, 0), false, null, [], false, false, 0, 0, 0);
        var room = new RoomFacts(new(1, 0, [plan]));
        var phone = room.Phones[0];
        phone.Seat = 0;
        foreach (var input in first)
        {
            var tap = new TapFact(input.Tick - 1, input.UnitSlot, input.Action, input.TargetSlot);
            tap.Answer(null);
            phone.Taps.Enqueue(tap);
        }
        phone.Played = new(Length, true, [.. first, .. played], [(0, 0, [AutoMode.On, AutoMode.On, AutoMode.On])]);
        what(phone);
        return room;
    }

    private static BattleInput Skill(int tick) => new(tick, 0, 0, InputAction.Skill, BattleInput.AnyTarget);

    private static BattleInput Auto(int tick, AutoSlot slot, AutoMode mode = AutoMode.On) => BattleInput.SetAuto(tick, 0, 0, slot, mode);

    private static void Tap(PhoneFacts phone, int tick, params string?[]? answers)
    {
        var tap = new TapFact(tick, 0, InputAction.Skill, BattleInput.AnyTarget);
        foreach (var answer in answers ?? [null]) tap.Answer(answer);
        phone.Taps.Enqueue(tap);
    }
}
