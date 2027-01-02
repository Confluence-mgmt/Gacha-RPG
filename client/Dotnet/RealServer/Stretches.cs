using Game.ArenaScreens;
using Game.Contracts;
using Game.Home;
using Game.Menu;
using Game.Quests;
using Game.RoomScreens;
using Game.Server.Tests;
using Game.Sim;
using Xunit.Abstractions;

namespace Game.Client.RealServer;

/// <summary>One stretch of the first days for each test. Each begins with a phone and a database of its own, as the player before had left them.</summary>
[Collection(RobotDays.Name)]
public sealed class StretchTests(PostgresFixture postgres, ITestOutputHelper output)
{
    [Fact]
    public Task TheArena() => RobotDays.GrownAsync(postgres, output, (world, phone, _) =>
    {
        phone.FromHome("Arena");
        phone.Tap("Find");
        phone.Tap("Defense");
        phone.Tap("Take");
        for (var i = 0; i < 3; i++)
        {
            if (i > 0) phone.Tap("Find");
            var row = phone.Own.First(e => e.Id.StartsWith("Row/") && UiKit.Parts.Answers(e)).Id;
            phone.Tap(row);
            Assert.True(phone.Desk.Page is ArenaTeamPage, phone.Where);
            phone.Tap(MenuFrame.Main);
            phone.Until(() => phone.HasFight, "the fight of the Arena");
            var end = phone.Fight();
            phone.Pass(6);
            output.WriteLine($"{row} {end}: {phone.Where}");
            Assert.True(phone.Desk.Page is ArenaEndPage, phone.Where);
            phone.Tap(MenuFrame.Main);
            Assert.True(phone.Desk.Page is ArenaPage, phone.Where);
        }
        output.WriteLine(phone.Where);
    });

    /// <summary>The app is closed in the middle of a fight of the Arena, and opened again.</summary>
    [Fact]
    public Task ARestartInTheArena() => RobotDays.GrownAsync(postgres, output, (world, phone, box) =>
    {
        phone.FromHome("Arena");
        phone.Tap("Defense");
        phone.Tap("Take");
        phone.Tap("Find");
        phone.Tap(phone.Own.First(e => e.Id.StartsWith("Row/") && UiKit.Parts.Answers(e)).Id);
        phone.Tap(MenuFrame.Main);
        phone.Until(() => phone.HasFight, "the fight of the Arena");
        phone.Fight(until: fight => fight.State.Tick > 60);
        var stood = phone.Last!.State.Tick;
        phone.Dispose();
        phone.Wait(world.PassAsync(TimeSpan.FromMinutes(1)));

        using var next = new Phone(world, box);
        next.Start();
        next.FromHome("Arena");
        output.WriteLine(next.Where);
        next.Tap("GoOn");
        Assert.True(next.Desk.PopUp?.GetType().Name == "OpenFightPopUp", next.Where);
        next.Tap("GoOn");
        next.Until(() => next.HasFight, "the fight goes on");
        var first = 0;
        var end = next.Fight(taps: overlay => first = first == 0 ? overlay.Fight.State.Tick : first);
        output.WriteLine($"it stood at {stood}, went on at {first} and ended with {end}");
        Assert.True(first >= stood && end != BattleOutcome.Running, $"it stood at {stood} and went on at {first}: {end}");
        next.Pass(6);
        Assert.True(next.Desk.Page is ArenaEndPage, next.Where);
        next.Tap(MenuFrame.Main);
        next.GoHome();
    });

    [Fact]
    public Task WithStrangersWhenNobodyIsThere() => RobotDays.GrownAsync(postgres, output, (world, phone, _) =>
    {
        phone.FromHome("Exploring");
        phone.Tap("Pages/giants");
        phone.Tap("Giant/fire_giant_first");
        phone.Tap("Stage/fire_giant_first");
        output.WriteLine(phone.Where);
        phone.Tap("Together");
        phone.Tap("Kind/anyone");
        phone.UntilLive(() => phone.Has(MenuFrame.Main), "the offer to begin with borrowed heroes", 200);
        output.WriteLine(phone.Where);
        phone.Tap(MenuFrame.Main);
        phone.UntilLive(() => phone.HasFight, "the fight", 200);
        phone.Fight();
        var end = EndOf(phone.Last!);
        output.WriteLine($"{end}");
        Assert.True(end.Outcome is BattleOutcome.Victory or BattleOutcome.Defeat && end.Tick > 100, $"the fight stands still: {end}");
        phone.UntilLive(() => phone.Desk.PopUp is ResultPopUp, "the result", 200);
        output.WriteLine(phone.Where);
        phone.Tap("Close");
        phone.GoHome();
    });

    private static (BattleOutcome Outcome, int Tick, ulong Hash) EndOf(BattleView.Fight fight) => (fight.State.Outcome, fight.State.Tick, fight.State.Hash);

    /// <summary>The story is free in the first week, so this is the eighth day.</summary>
    [Fact]
    public Task WithoutEnergy() => RobotDays.NewAsync(postgres, output, (world, phone, box) =>
    {
        phone.Dispose();
        phone.Wait(world.PassAsync(TimeSpan.FromDays(8)));
        var changed = PostgresFixture.ExecuteAsync(world.Database, "UPDATE energy SET points = 0, counted_at = @now", ("now", world.Now.UtcDateTime));
        phone.Wait(changed);
        Assert.Equal(1, changed.Result);
        using var tired = new Phone(world, box);
        tired.Start();
        tired.FromHome("Continue");
        tired.ReadScenes();
        tired.UpToTheFight();
        if (tired.Desk.Page is PreparePage) tired.TapBattle();
        Assert.True(tired.Desk.PopUp is EnergyPopUp, tired.Where);
        output.WriteLine(tired.Where);
        tired.Desk.BackPressed();
        tired.Settle();
        Assert.True(tired.Desk.PopUp == null && !tired.HasFight, tired.Where);
        tired.GoHome();
    });

    [Fact]
    public Task ARestartInAFight() => RobotDays.NewAsync(postgres, output, (world, phone, box) =>
    {
        phone.FromHome("Continue");
        phone.ReadScenes();
        phone.UpToTheFight();
        phone.TapBattle();
        phone.Fight(until: fight => fight.State.Tick > 300);
        phone.Dispose();
        phone.Wait(world.PassAsync(TimeSpan.FromMinutes(3)));

        var next = new Phone(world, box);
        next.Start();
        output.WriteLine(next.Where);
        next.FromHome("Continue");
        next.ReadScenes();
        next.UpToTheFight();
        output.WriteLine(next.Where);
        next.TapBattle();
        Assert.True(next.Desk.PopUp is OpenBattlePopUp, next.Where);
        next.Tap("GoOn");
        next.Until(() => next.HasFight, "the fight goes on");
        Assert.True(next.Fight(until: fight => true) == BattleOutcome.Running); // it stands where it stood
        next.Dispose();

        // Once more, and this time only the day after.
        next.Wait(world.PassAsync(TimeSpan.FromDays(1)));
        using var last = new Phone(world, box);
        last.Start();
        last.FromHome("Continue");
        last.ReadScenes();
        last.UpToTheFight();
        last.TapBattle();
        output.WriteLine(last.Where);
        if (last.Desk.PopUp is OpenBattlePopUp) last.Tap("GiveUp");
        while (last.Desk.PopUp is MessagePopUp) last.Tap(last.Has("Yes") ? "Yes" : "Close");
        if (!last.HasFight) last.TapBattle();
        last.Fight();
        last.ReadResult();
        last.GoHome();
    });

    [Fact]
    public Task AFightForTwo() => RobotDays.GrownAsync(postgres, output, (world, phone, _) =>
    {
        var comes = Friend.ComesAsync(world);
        phone.Wait(comes);
        using var friend = comes.Result;
        phone.Beside = seconds => friend.Tick(seconds, phone.Config);
        phone.FromHome("Exploring");
        phone.Tap("Pages/giants");
        phone.Tap("Giant/fire_giant_first");
        phone.Tap("Stage/fire_giant_first");
        phone.Tap("Together");
        phone.Tap("Kind/code");
        phone.UntilLive(() => phone.Sees("Code"), "the room");
        Assert.Null(Ask(friend.Session.JoinAsync(phone.Own.Single(e => e.Id == "Code").Text!)));
        phone.UntilLive(() => friend.Session.Room?.Seats.Length == 2 && !phone.Sees("Free/1"), "both sit there");
        Assert.Null(Ask(friend.Session.ChooseAsync(friend.Units)));
        Assert.Null(Ask(friend.Session.ReadyAsync(true)));
        output.WriteLine(phone.Where);
        phone.UntilLive(() => phone.Desk.Page!.MainReady && phone.Desk.Page.Main == phone.Words.Text("rooms.start") || phone.HasFight, "Start");
        phone.Tap(MenuFrame.Main);
        phone.UntilLive(() => phone.HasFight, "the fight", 60);
        phone.Fight();
        phone.UntilLive(() => phone.Desk.PopUp is ResultPopUp, "the result", 200);
        output.WriteLine(phone.Where);
        phone.UntilLive(() => friend.Session.Result != null && friend.Fight is { IsOver: true }, "the end on the other phone", 200);
        // On both phones the fight has moved on to its last blow, and it is the one of the server.
        var (mine, his) = (EndOf(phone.Last!), EndOf(friend.Fight!));
        output.WriteLine($"{mine} and {his}, the server: {friend.Session.Result!.Outcome}");
        Assert.Equal(friend.Session.Result.Outcome == RoomOutcome.Won ? BattleOutcome.Victory : BattleOutcome.Defeat, mine.Outcome);
        Assert.Equal(mine, his);
        Assert.True(mine.Tick > 100, $"over after {mine.Tick} ticks");
        Assert.Empty(friend.Faults);
        phone.Tap("Close");
        phone.GoHome();

        string? Ask(Task<RoomAnswer?> asked)
        {
            phone.Wait(asked);
            return asked.Result?.Refused;
        }
    });

    [Fact]
    public Task WhatOneHasIsUsed() => RobotDays.GrownAsync(postgres, output, (world, phone, _) =>
    {
        phone.GoHome();
        phone.Pass(1.5f);
        foreach (var page in new[] { "Starter", "Missions" }.Where(phone.Has).ToArray())
        {
            phone.FromHome(page);
            while (phone.Own.FirstOrDefault(e => e.Id.StartsWith("Claim/")) is { } claim) phone.Tap(claim.Id);
            output.WriteLine(page + ": " + phone.Where);
        }

        foreach (var banner in new[] { "ba_limited_01", "ba_standard_01", "ba_equipment_01" })
        {
            var (crystals, things) = (phone.Desk.Player.Crystals, phone.Desk.Player.Units.Count + phone.Desk.Player.Items.Count);
            phone.Pull(banner, 1, "Single");
            phone.GoHome();
            Assert.Equal((crystals - 5, things + 1), (phone.Desk.Player.Crystals, phone.Desk.Player.Units.Count + phone.Desk.Player.Items.Count));
        }
        var energy = phone.Desk.Player.EnergyAt(phone.Desk.Now).Points;
        phone.FromHome("Items");
        phone.Tap("Use/refill");
        phone.Tap("Yes");
        output.WriteLine($"refill at {energy}: {phone.Where}");
        phone.FromHome("Tabs/Shop");
        phone.Tap("MoreRoom");
        phone.Tap("Room/supplies_unit_places");
        var before = phone.Desk.Player.Crystals;
        phone.Tap("Buy");
        Assert.Equal(before - 3, phone.Desk.Player.Crystals);
        phone.FromHome("Tabs/Shop");
        output.WriteLine(string.Join(" ", phone.Own.Where(e => e.Id.StartsWith("Offer/") && UiKit.Parts.Answers(e)).Select(e => e.Id)));
        phone.FromHome("Tabs/Units");
        phone.Tap("Units_break");
        var twice = phone.Desk.Player.Units.GroupBy(u => u.Unit).First(g => g.Count() > 1).OrderByDescending(u => u.Level).First();
        Assert.True(phone.TapCard(twice));
        phone.Tap("Fill");
        output.WriteLine("break: " + phone.Where);
        phone.Tap(MenuFrame.Main);
        while (phone.Desk.PopUp != null && phone.Has("Yes")) phone.Tap("Yes");
        output.WriteLine("break: " + phone.Where);
        phone.GoHome();
        Assert.True(phone.Desk.Player.Unit(twice.Id)!.Breaks > twice.Breaks);

        phone.FromHome("Tabs/Equip");
        phone.Tap("Equip_sell");
        output.WriteLine("sell: " + phone.Where);
        var items = phone.Desk.Player.Items.Count;
        for (var i = 5; i < 60 && phone.Own.Single(e => e.Id == MenuFrame.Main).Tint == "off"; i++)
        {
            phone.Tap("Card/" + i);
            if (phone.Desk.PopUp != null) phone.Tap("Close"); // somebody wears it
        }
        phone.Tap(MenuFrame.Main);
        output.WriteLine("sell: " + phone.Where);
        phone.Pass(3);
        phone.Tap("Yes");
        Assert.Equal(items - 1, phone.Desk.Player.Items.Count);

        phone.FromHome("Tabs/Equip");
        phone.Tap("Equip_break");
        output.WriteLine("item: " + phone.Where);
        phone.Tap("Card/0");
        phone.Tap(MenuFrame.Main);
        output.WriteLine("item: " + phone.Where);

        phone.FromHome("Town");
        phone.Tap("House/Forge");
        phone.Tap("Recipe/0");
        output.WriteLine("forge: " + phone.Where);
        phone.Tap("Craft");
        output.WriteLine("forge: " + phone.Where);
        phone.GoHome();
    });

    /// <summary>
    /// T-235, point 1 of docs/playtest/first-week.md: whoever only ever taps the glowing button gets past the first boss. Fifty new players, each with heroes of his own, three tries each, and
    /// nine of ten have to win. Measured on 29 December with T-237: 274 of 280. So by chance alone it is red about once in 1,500 runs; ten players were red once in sixty.
    /// When the button led into the same fight again and again it was about two of three, and before that 1 of 24 tries.
    /// </summary>
    [Fact]
    public async Task TheGlowingWayGetsPastTheFirstWall()
    {
        const int many = 50;
        var (won, helped) = (0, 0);
        await RobotDays.ManyAsync(postgres, many, (number, phone) =>
        {
            var ends = phone.FollowTheGlow("s1_10", 3);
            output.WriteLine($"{number}: {string.Join(" ", phone.Desk.Player.Team.Select(u => u.Unit + ":" + u.Level))}, {string.Join(", ", ends.Select(end => end ? "won" : "lost"))}, {phone.Desk.Player.Items.Count(i => i.WornBy != 0)} of {phone.Desk.Player.Items.Count} items worn, after {phone.Seconds / 60:0} minutes");
            // T-218: what this phone thinks of the free items without asking is what the server says.
            phone.FromHome("Tabs/Units");
            phone.Tap(Units.UnitPlaces.Columns);
            var helps = Equip.BetterGear.Newest(phone.Desk, Units.UnitsPage.TeamOf(phone.Desk, 1)) != null;
            Assert.True(helps == (phone.Own.Single(e => e.Id == "Auto").Tint != "off"), $"{number}: this phone says {helps}. {phone.Where}");
            if (helps) helped++;
            if (ends.Contains(true)) won++;
        });
        output.WriteLine($"something better lies there for {helped}");
        Assert.InRange(won, many * 9 / 10, many);
    }
}
