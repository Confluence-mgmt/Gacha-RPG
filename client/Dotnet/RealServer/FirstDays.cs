using System.Reflection;
using Game.Playtest;
using Game.Server.Tests;
using Xunit.Abstractions;

namespace Game.Client.RealServer;

[CollectionDefinition(Name)]
public sealed class RobotDays : ICollectionFixture<PostgresFixture>
{
    public const string Name = "robot";
}

[Collection(RobotDays.Name)]
public sealed class FirstDaysTests(PostgresFixture postgres, ITestOutputHelper output)
{
    private static readonly StreamWriter? File = Environment.GetEnvironmentVariable("ROBOT_LOG") is { } path ? new StreamWriter(path) { AutoFlush = true } : null;

    private void Log(string line)
    {
        output.WriteLine(line);
        File?.WriteLine(line);
    }

    private static IEnumerable<string> AllTypes => typeof(Game.Menu.MenuPage).Assembly.GetTypes().Where(t => !t.IsAbstract && t.IsAssignableTo(typeof(Game.Menu.MenuPage))).Select(t => t.FullName!);

    private async Task PlayAsync(Action<World, Phone, PhoneCase> play)
    {
        await using var world = await World.StartAsync(postgres);
        await OneThread.RunAsync(() =>
        {
            using var box = new PhoneCase();
            using var phone = new Phone(world, box);
            phone.Start();
            try { play(world, phone, box); }
            finally
            {
                foreach (var p in phone.Problems) Log("problem " + p);
                foreach (var p in world.Wrong.Said) Log("server " + p);
            }
        });
    }

    private Walker Walk(Phone phone)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var walker = new Walker(phone, Log);
        walker.Walk(3000, TimeSpan.FromSeconds(60));
        foreach (var l in walker.Left) Log("LEFT " + l);
        foreach (var type in AllTypes.Except(walker.Types).Order()) Log("NEVER " + type);
        Log($"WALK {walker.Presses} presses, {walker.Pages.Count} pages, {watch.Elapsed.TotalSeconds:0.0} s, {phone.Seconds / 60:0.0} min played");
        return walker;
    }

    [Fact]
    public Task EveryButtonOnce() => PlayAsync((world, phone, box) =>
    {
        phone.FirstSession();
        Walk(phone);
    });

    [Fact]
    public Task TheWholeStory() => PlayAsync((world, phone, box) =>
    {
        phone.FirstSession();
        phone.Wait(world.GiveGiftsAsync());
        phone.TakeGifts();
        Log($"grown {phone.Grow()}");
        Log("END " + phone.Story(Log));
    });

    [Fact]
    public Task EveryButtonOnceWithEverythingOpen() => PlayAsync((world, first, box) =>
    {
        first.FirstSession();
        first.Wait(world.GiveGiftsAsync());
        first.TakeGifts();
        first.Pull("ba_equipment_01", 6);
        first.FromHome("Tabs/Units");
        first.Tap("Auto");
        while (first.Desk.PopUp != null && first.Has("Yes")) first.Tap("Yes");
        first.Grow();
        first.FromHome("Tabs/Units");
        first.Tap("Columns");
        first.Tap("Auto");
        first.Tap("Finish");
        first.Wait(world.WinTheStoryAsync(first.Net.Player, 20));
        first.Dispose();
        using var phone = new Phone(world, box);
        phone.Start();
        for (var i = 0; i < 20 && phone.Desk.Player.Count("soul") < 30; i++)
        {
            var before = phone.Seconds;
            Log($"giant {phone.Giant("fire_giant_first")} {phone.Seconds - before:0} s, {phone.Desk.Player.Count("soul")} embers, energy {phone.Desk.Player.EnergyAt(phone.Desk.Now).Points}, rank {phone.Desk.Player.Rank.Rank}");
        }
        phone.Awaken(phone.Desk.Player.Team[0].Id);
        phone.GoHome();
        Walk(phone);
    });

    [Fact]
    public Task GiantTry() => PlayAsync((world, phone, box) =>
    {
        phone.FirstSession();
        phone.Wait(world.GiveGiftsAsync());
        phone.TakeGifts();
        phone.Wait(world.WinTheStoryAsync(phone.Net.Player, 9));
        phone.Pull("ba_equipment_01", 20);
        phone.Pull("ba_limited_01", 10);
        phone.Wait(world.GiveGiftsAsync());
        phone.TakeGifts();
        phone.FromHome("Tabs/Units");
        phone.Tap("Auto");
        while (phone.Desk.PopUp != null && phone.Has("Yes")) phone.Tap("Yes");
        Log("grown " + phone.Grow());
        Try("the auto team");
        foreach (var kind in new[] { "u07", "u04" })
        {
            phone.FromHome("Tabs/Units");
            phone.Tap("Member/1/3");
            phone.TapCard(phone.Desk.Player.Units.Where(u => u.Unit == kind).OrderByDescending(u => u.Level).First());
            phone.Grow();
            Try("with " + kind);
        }

        void Try(string who)
        {
            phone.FromHome("Tabs/Units");
            phone.Tap("Columns");
            phone.Tap("Auto");
            phone.Tap("Finish");
            var ends = Enumerable.Range(0, 12).Select(_ => phone.Giant("fire_giant_first")).ToArray();
            Log($"{who}: {string.Join(" ", phone.Desk.Player.Team.Select(u => $"{u.Unit}:{u.Level}"))} wins {ends.Count(e => e == Sim.BattleOutcome.Victory)} of 12");
        }
    });
}
