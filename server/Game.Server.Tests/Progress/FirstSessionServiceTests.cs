using Game.Contracts;
using Game.Server.Box;
using Game.Server.Tests.Box;
using Game.Server.Tests.Summon;
using Grpc.Core;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Progress;

[Collection(ServerTests.Name)]
public sealed class FirstSessionServiceTests : IClassFixture<ProgressServer>
{
    private readonly ProgressServer world;

    public FirstSessionServiceTests(ProgressServer world)
    {
        this.world = world;
        world.Reset();
    }

    [Fact]
    public async Task EveryStepResumesOnAnotherServer()
    {
        using var walker = await world.PlayerAsync();
        using var other = walker.On(world.Twin);
        var steps = new List<SessionStep>();
        while (true)
        {
            // Nothing but the database: another process that has never heard of this player.
            var (here, there) = (await walker.SessionAsync(), await other.SessionAsync());
            Assert.Equal((here.Step, here.Seen), (there.Step, there.Seen));
            steps.Add(there.Step);
            if (there.Step == SessionStep.Finished) break;
            await (steps.Count % 2 == 0 ? walker : other).DoAsync(there.Step);
        }
        Assert.Equal(Enum.GetValues<SessionStep>(), steps);
        // The starter and the draw once, though every step went over another server.
        Assert.Equal("w_moon w_twig w_twig w_king u_ace u_mate", await walker.UnitsAsync());
        Assert.Equal(0, await BoxSamples.WrongAsync(world.Server));
    }

    [Fact]
    public async Task EachStepComesOnceAndInItsOrder()
    {
        using var walker = await world.PlayerAsync();
        SessionStep[] passed = [SessionStep.AgeQuestion, SessionStep.OpeningFight, SessionStep.StoryScene, SessionStep.Home];
        foreach (var at in Enum.GetValues<SessionStep>())
        {
            await walker.ToAsync(at);
            foreach (var step in Enum.GetValues<SessionStep>().Where(step => step != at || !passed.Contains(step)))
            {
                var code = !passed.Contains(step) ? ProgressErrorCodes.StepNeedsItsDeed : step < at ? ProgressErrorCodes.StepDone : ProgressErrorCodes.StepNotYet;
                await walker.RefusedAsync(code, () => walker.PassAsync(step));
            }
            if (at != SessionStep.Starter)
                await walker.RefusedAsync(at < SessionStep.Starter ? ProgressErrorCodes.StepNotYet : ProgressErrorCodes.StarterChosen, () => walker.ChooseAsync("w_sun"));
            if (at != SessionStep.FreeSummon)
            {
                await walker.RefusedAsync(at < SessionStep.FreeSummon ? ProgressErrorCodes.StepNotYet : ProgressErrorCodes.AlreadyKept, () => walker.DrawAsync());
                await walker.RefusedAsync(at < SessionStep.FreeSummon ? ProgressErrorCodes.StepNotYet : ProgressErrorCodes.AlreadyKept, () => walker.KeepAsync());
            }
        }
    }

    [Fact]
    public async Task OneStarter()
    {
        using var walker = await world.PlayerAsync();
        var start = (await walker.ToAsync(SessionStep.Starter)).Session;
        Assert.Equal(["w_sun", "w_moon"], start.Starters);
        await walker.RefusedAsync(ProgressErrorCodes.UnknownStarter, () => walker.ChooseAsync("w_king"));

        // Two phones on two servers, one unit each.
        using var other = walker.On(world.Twin);
        var (won, refused) = await Walker.TogetherAsync(walker.ChooseAsync("w_sun", start.Seen), other.ChooseAsync("w_moon", start.Seen));
        Assert.Equal([ProgressErrorCodes.Changed], refused);
        var chosen = Assert.Single(won).Progress.Session;
        Assert.Equal((SessionStep.FreeSummon, []), (chosen.Step, chosen.Starters));
        Assert.Equal(chosen.Starter, await walker.UnitsAsync());
        Assert.Equal($"Unit {chosen.Starter} 1", BoxSamples.Show(won[0].Received));
        await walker.RefusedAsync(ProgressErrorCodes.StarterChosen, () => walker.ChooseAsync("w_sun"));
    }

    [Fact]
    public async Task ARepeatedRequestGetsTheFirstAnswer()
    {
        using var walker = await world.PlayerAsync();
        await walker.ToAsync(SessionStep.FreeSummon);
        var draw = new DrawFreeRequest { RequestId = Guid.NewGuid(), Seen = (await walker.SessionAsync()).Seen };
        var first = (await walker.Progress.DrawFree(draw)).Progress.Session;
        world.Server.Knobs().Dice = _ => 0;
        var again = (await walker.Progress.DrawFree(draw)).Progress.Session;
        Assert.Equal((1, first.Seen), (again.Free!.Draws, again.Seen));

        var keep = new KeepFreeRequest { RequestId = Guid.NewGuid(), Seen = first.Seen };
        var (kept, twice) = (await walker.Progress.KeepFree(keep), await walker.Progress.KeepFree(keep));
        Assert.Equal(BoxSamples.Show(kept.Received), BoxSamples.Show(twice.Received));
        Assert.Equal("w_moon w_twig w_twig w_king", await walker.UnitsAsync());
    }

    [Fact]
    public async Task WhatWasNotKeptIsNowhere()
    {
        using var walker = await world.PlayerAsync();
        await walker.ToAsync(SessionStep.FreeSummon);
        await walker.RefusedAsync(ProgressErrorCodes.NothingDrawn, () => walker.KeepAsync());

        world.Server.Knobs().Dice = _ => 0; // the first unit of the best tier, three times
        var first = await walker.DrawAsync();
        var free = first.Progress.Session.Free!;
        Assert.Equal((1, 2, false, "w_king w_king w_king"), (free.Draws, free.RedrawsLeft, free.Lost, Drawn(free)));
        Assert.Empty(first.Received.Lines);
        Assert.Equal("w_moon", await walker.UnitsAsync());

        // The phone dies here. The next one shows the same draw with the same number.
        using var other = walker.On(world.Twin);
        var back = (await other.SessionAsync()).Free!;
        Assert.Equal((1, "w_king w_king w_king"), (back.Draws, Drawn(back)));

        world.Server.Knobs().Dice = ProgressServer.High;
        free = (await walker.DrawAsync()).Progress.Session.Free!;
        Assert.Equal((2, 1, "w_twig w_twig w_king"), (free.Draws, free.RedrawsLeft, Drawn(free)));
        free = (await walker.DrawAsync()).Progress.Session.Free!;
        Assert.Equal((3, 0), (free.Draws, free.RedrawsLeft));
        await walker.RefusedAsync(ProgressErrorCodes.NoRedrawLeft, () => walker.DrawAsync());

        var kept = await walker.KeepAsync();
        Assert.Equal("Unit w_twig 1, Unit w_twig 1, Unit w_king 1", BoxSamples.Show(kept.Received));
        Assert.Equal((SessionStep.FirstStages, null), (kept.Progress.Session.Step, kept.Progress.Session.Free));
        // The two kings that were thrown away: neither in the box, nor in its history, nor in the summon history or its counters.
        Assert.Equal("w_moon w_twig w_twig w_king", await walker.UnitsAsync());
        Assert.Equal((4, 0, 0), (await walker.CountAsync("box_history"), await walker.CountAsync("pulls"), await walker.CountAsync("summon_counters")));
        Assert.Equal(3L, await ScalarAsync<long>(world.Server.Database, "SELECT count(*) FROM box_history WHERE player_id = @me AND reason = 'Progress.KeepFree'", ("me", walker.Id)));
    }

    [Fact]
    public async Task KeepOnceWithTwoPhonesOnTwoServers()
    {
        for (var round = 0; round < 6; round++)
        {
            using var walker = await world.PlayerAsync();
            using var other = walker.On(world.Twin);
            await walker.ToAsync(SessionStep.FreeSummon);
            var seen = (await walker.DrawAsync()).Progress.Session.Seen;
            // One keeps, one throws it away, one keeps as well. Whoever comes first decides, and nobody acts on a draw he has not seen.
            var (won, refused) = await Walker.TogetherAsync(walker.KeepAsync(seen), other.DrawAsync(seen), other.KeepAsync(seen));
            Assert.Single(won);
            Assert.Equal([ProgressErrorCodes.Changed, ProgressErrorCodes.Changed], refused);
            var session = await walker.SessionAsync();
            Assert.Equal(session.Step == SessionStep.FreeSummon ? "w_moon" : "w_moon w_twig w_twig w_king", await walker.UnitsAsync());
            Assert.Equal(session.Step == SessionStep.FreeSummon ? 2 : 0, session.Free?.Draws ?? 0);
        }
    }

    [Fact]
    public async Task OnlyOneRedrawWhenTwoPhonesDraw()
    {
        using var walker = await world.PlayerAsync();
        using var other = walker.On(world.Twin);
        var seen = (await walker.ToAsync(SessionStep.FreeSummon)).Session.Seen;
        var (won, refused) = await Walker.TogetherAsync(walker.DrawAsync(seen), other.DrawAsync(seen));
        Assert.Equal((1, 1), (won.Length, refused.Length));
        Assert.Equal((1, 2), ((await walker.SessionAsync()).Free!.Draws, (await other.SessionAsync()).Free!.RedrawsLeft));
    }

    [Fact]
    public async Task ShownOddsAreTheOnesThatRoll()
    {
        using var walker = await world.PlayerAsync();
        var free = (await walker.ToAsync(SessionStep.FreeSummon)).Session.Free!;
        Assert.Equal((0, 2, 3, false, ""), (free.Draws, free.RedrawsLeft, free.MultiCount, free.Lost, Drawn(free)));
        Assert.Equal(1, free.Odds.FromPull);
        // 25 of 100 for the one king, 75 for two units, and the last of the three is a king for sure.
        Assert.Equal("Star4 75.00: w_twig 37.5000 False, w_leaf 37.5000 False | Ascended 25.00: w_king 25.0000 False", Show(free.Odds.Each));
        Assert.Equal("Star4 0.00: w_twig 0.0000 False, w_leaf 0.0000 False | Ascended 100.00: w_king 100.0000 False", Show(free.Odds.LastOfMulti));

        // 10,000 numbers, one for each basis point: what the page says is what the dice give.
        var kings = 0;
        for (var i = 0; i < 40; i++)
        {
            using var one = await world.PlayerAsync();
            var roll = i * 250;
            world.Server.Knobs().Dice = limit => limit == 10_000 ? roll : 0;
            await one.ToAsync(SessionStep.FreeSummon);
            if ((await one.DrawAsync()).Progress.Session.Free!.Drawn[0] is { Id: "w_king", Tier: SummonTier.Ascended }) kings++;
        }
        Assert.Equal(10, kings);

        static string Show(TierChance[] tiers) => string.Join(" | ", tiers.OrderBy(tier => tier.Tier).Select(tier =>
            $"{tier.Tier} {tier.Percent}: {string.Join(", ", tier.Items.Select(item => $"{item.Id} {item.Percent} {item.Featured}"))}"));
    }

    [Fact]
    public async Task AFullBoxLosesNothing()
    {
        using var walker = await world.PlayerAsync();
        await walker.ToAsync(SessionStep.Starter);
        await BoxSamples.FillAsync(world.Server, walker.Id, 2000);
        var starter = await walker.ChooseAsync("w_sun");
        Assert.Equal(["w_sun"], starter.Received.Lines.Select(line => line.Id));
        await walker.DrawAsync();
        var kept = await walker.KeepAsync();
        Assert.Equal(["w_twig", "w_twig", "w_king"], kept.Received.Lines.Select(line => line.Id));
        Assert.All(starter.Received.Lines.Concat(kept.Received.Lines), line => Assert.NotEqual(0, line.MailId));
        Assert.Equal(2000, await walker.CountAsync("units"));
        Assert.Equal(SessionStep.FirstStages, kept.Progress.Session.Step);
    }

    [Fact]
    public async Task AnotherConfigInTheMiddle()
    {
        await using var server = await ProgressServer.StartAsync(await NewDatabaseAsync());
        server.Knobs().Dice = ProgressServer.High;
        using var walker = await world.PlayerAsync(server);
        var before = (await walker.ToAsync(SessionStep.Starter)).Session;

        // The starters are others now. Nobody chooses one that he was not shown.
        ProgressServer.GoLive(server, ProgressServer.Odd with { Starters = ["w_moon", "w_leaf"] }, energy: 1);
        await walker.RefusedAsync(ProgressErrorCodes.Changed, () => walker.ChooseAsync("w_moon", before.Seen));
        Assert.Equal(["w_moon", "w_leaf"], (await walker.SessionAsync()).Starters);
        await walker.ChooseAsync("w_leaf");

        // The starter is no choice any more, and the player keeps it.
        ProgressServer.GoLive(server, ProgressServer.Odd, energy: 2);
        Assert.Equal((SessionStep.FreeSummon, "w_leaf"), ((await walker.SessionAsync()).Step, (await walker.SessionAsync()).Starter));
        var drawn = (await walker.DrawAsync()).Progress.Session;
        Assert.Equal("w_twig w_twig w_king", Drawn(drawn.Free!));

        // Other chances, and one more redraw: the same draw, but the page is another one.
        ProgressServer.GoLive(server, ProgressServer.Odd with { Redraws = 3, FreeBanner = ProgressServer.Banner with { Tiers = [new(Server.Summon.PullTier.Ascended, 2_600, ["w_king"]), new(Server.Summon.PullTier.Star4, 7_400, ["w_twig", "w_leaf"])] } }, energy: 3);
        await walker.RefusedAsync(ProgressErrorCodes.Changed, () => walker.KeepAsync(drawn.Seen));
        var free = (await walker.SessionAsync()).Free!;
        Assert.Equal((1, 3, "w_twig w_twig w_king"), (free.Draws, free.RedrawsLeft, Drawn(free)));

        // A unit of the draw is gone. It cannot be given, and nobody loses a redraw for it.
        var files = ProgressServer.FilesWithout("w_twig");
        ProgressServer.GoLive(server, ProgressServer.Odd with { FreeBanner = ProgressServer.Banner with { Tiers = [new(Server.Summon.PullTier.Ascended, 2_500, ["w_king"]), new(Server.Summon.PullTier.Star4, 7_500, ["w_leaf"])] } }, files);
        free = (await walker.SessionAsync()).Free!;
        Assert.Equal((1, 2, true), (free.Draws, free.RedrawsLeft, free.Lost));
        await walker.RefusedAsync(ProgressErrorCodes.DrawLost, () => walker.KeepAsync());
        free = (await walker.DrawAsync()).Progress.Session.Free!;
        Assert.Equal((1, 2, false, "w_leaf w_leaf w_king"), (free.Draws, free.RedrawsLeft, free.Lost, Drawn(free)));
        await walker.KeepAsync();
        Assert.Equal("w_leaf w_leaf w_leaf w_king", await walker.UnitsAsync());
    }

    [Fact]
    public async Task ALostDrawAfterTheLastRedraw()
    {
        await using var server = await ProgressServer.StartAsync(await NewDatabaseAsync());
        server.Knobs().Dice = ProgressServer.High;
        using var walker = await world.PlayerAsync(server);
        await walker.ToAsync(SessionStep.FreeSummon);
        for (var i = 0; i < 3; i++) await walker.DrawAsync();
        ProgressServer.GoLive(server, ProgressServer.Odd with { FreeBanner = ProgressServer.Banner with { Tiers = [new(Server.Summon.PullTier.Ascended, 2_500, ["w_king"]), new(Server.Summon.PullTier.Star4, 7_500, ["w_leaf"])] } }, ProgressServer.FilesWithout("w_twig"));
        var free = (await walker.DrawAsync()).Progress.Session.Free!;
        Assert.Equal((3, 0, "w_leaf w_leaf w_king"), (free.Draws, free.RedrawsLeft, Drawn(free)));
        await walker.RefusedAsync(ProgressErrorCodes.NoRedrawLeft, () => walker.DrawAsync());
    }

    [Fact]
    public async Task ABrokenConfigThatGoesLiveClosesTheStoryAndLosesNothing()
    {
        await using var server = await ProgressServer.StartAsync(await NewDatabaseAsync());
        server.Knobs().Dice = ProgressServer.High;
        using var walker = await world.PlayerAsync(server);
        await walker.ToAsync(SessionStep.FreeSummon);
        var seen = (await walker.DrawAsync()).Progress.Session.Seen;
        ProgressServer.GoLive(server, ProgressServer.Odd with { Starters = ["w_ghost", "w_sun"] }, energy: 1);
        await BoxSamples.RefusedAsync(ProgressErrorCodes.Closed, () => walker.LookAsync());
        await BoxSamples.RefusedAsync(ProgressErrorCodes.Closed, () => walker.KeepAsync(seen));
        ProgressServer.GoLive(server, ProgressServer.Odd, energy: 2);
        await walker.KeepAsync(seen);
        Assert.Equal("w_moon w_twig w_twig w_king", await walker.UnitsAsync());
    }

    [Fact]
    public async Task TheAgeQuestionNeedsItsAnswer()
    {
        using var walker = await world.PlayerAsync();
        world.Knobs.AgeIsGiven = false;
        await walker.RefusedAsync(ProgressErrorCodes.AgeNotAnswered, () => walker.PassAsync(SessionStep.AgeQuestion));
        // Who is not there yet or past it hears that first.
        await walker.RefusedAsync(ProgressErrorCodes.StepNotYet, () => walker.PassAsync(SessionStep.OpeningFight));
        world.Knobs.AgeIsGiven = true;
        Assert.Equal(SessionStep.OpeningFight, (await walker.PassAsync(SessionStep.AgeQuestion)).Progress.Session.Step);
        world.Knobs.AgeIsGiven = false;
        await walker.RefusedAsync(ProgressErrorCodes.StepDone, () => walker.PassAsync(SessionStep.AgeQuestion));
        await walker.PassAsync(SessionStep.OpeningFight);
    }

    [Fact]
    public async Task GrowingCountsAlsoBeforeItsStep()
    {
        using var walker = await world.PlayerAsync();
        await walker.ToAsync(SessionStep.FirstStages);
        await walker.LevelUpAsync("Battle.Finish"); // XP of a battle is no deed
        Assert.Equal((false, false), Deeds(await walker.SessionAsync()));
        await walker.WearAsync();
        Assert.Equal((false, true), Deeds(await walker.SessionAsync()));
        await walker.WinAsync("t_a");
        Assert.Equal((SessionStep.Grow, false, true), ((await walker.SessionAsync()).Step, Deeds(await walker.SessionAsync()).Up, Deeds(await walker.SessionAsync()).Worn));
        // Taken off again. It was worn once, and that is written down with the battle.
        await ExecuteAsync(world.Server.Database, "UPDATE equipment SET worn_by = NULL, worn_slot = NULL WHERE player_id = @me", ("me", walker.Id));
        await walker.LevelUpAsync();
        Assert.Equal((SessionStep.LaterStages, true, true), ((await walker.SessionAsync()).Step, Deeds(await walker.SessionAsync()).Up, Deeds(await walker.SessionAsync()).Worn));

        static (bool Up, bool Worn) Deeds(FirstSessionInfo session) => (session.LeveledUp, session.Equipped);
    }

    [Fact]
    public async Task RequestsThatMakeNoSense()
    {
        using var walker = await world.PlayerAsync();
        var seen = (await walker.SessionAsync()).Seen;
        await Bad(async () => await walker.Progress.PassStep(new() { RequestId = Guid.NewGuid(), Seen = null!, Step = SessionStep.AgeQuestion }));
        await Bad(() => walker.PassAsync((SessionStep)99, seen));
        await Bad(() => walker.ChooseAsync(null!, seen));
        await Bad(async () => await walker.Progress.ChooseStarter(new() { RequestId = Guid.NewGuid(), Seen = null!, Unit = "w_sun" }));
        await Bad(async () => await walker.Progress.DrawFree(new() { RequestId = Guid.NewGuid(), Seen = null! }));
        await Bad(async () => await walker.Progress.KeepFree(new() { RequestId = Guid.NewGuid(), Seen = null! }));
        await Bad(async () => await walker.Progress.Open(new()));
        await walker.RefusedAsync(ProgressErrorCodes.Changed, () => walker.PassAsync(SessionStep.AgeQuestion, "made up"));
        Assert.Equal("", await walker.RowsAsync());

        static Task Bad(Func<Task> call) => Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, call);
    }

    [Fact]
    public async Task TheDatabaseHoldsWhatIsForEver()
    {
        using var walker = await world.PlayerAsync();
        await walker.ToAsync(SessionStep.FreeSummon);
        await walker.DrawAsync();
        await Fails("starter = 'w_sun'");
        await Fails("draws = 3");
        await Fails("step = 'FirstStages', kept = true, drawn = '[{\"Id\":\"w_king\",\"Tier\":\"Ascended\"}]'");
        await Fails("kept = true");
        await walker.ToAsync(SessionStep.FirstStages);
        await Fails("step = 'FreeSummon', kept = false");
        await Fails("drawn = '[1]'");
        await walker.WinAsync("t_a");
        await Refuses("UPDATE progress_stages SET won_at = NULL WHERE player_id = @me AND won_at IS NOT NULL");
        await Refuses("UPDATE progress_goals SET goal = 'x' WHERE player_id = @me");
        await Refuses("INSERT INTO progress_goals SELECT * FROM progress_goals WHERE player_id = @me");
        // An account can still be deleted (T-062).
        foreach (var table in new[] { "progress", "progress_stages", "progress_goals", "progress_features" })
            await ExecuteAsync(world.Server.Database, $"DELETE FROM {table} WHERE player_id = @me", ("me", walker.Id));

        Task Fails(string set) => Refuses($"UPDATE progress SET {set} WHERE player_id = @me");
        Task Refuses(string sql) => Assert.ThrowsAsync<Npgsql.PostgresException>(() => ExecuteAsync(world.Server.Database, sql, ("me", walker.Id)));
    }

    private Task<string> NewDatabaseAsync() => world.NewDatabaseAsync();

    private static string Drawn(FreeSummonInfo free) => string.Join(" ", free.Drawn.Select(unit => unit.Id));
}
