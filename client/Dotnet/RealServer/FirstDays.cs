using Game.Server.Tests;
using Xunit.Abstractions;

namespace Game.Client.RealServer;

[CollectionDefinition(Name)]
public sealed class RobotDays : ICollectionFixture<PostgresFixture>
{
    public const string Name = "robot";

    private static (World World, PhoneCase Case)? _new, _grown;

    /// <summary>Somebody who has just come to Home for the first time.</summary>
    public static Task NewAsync(PostgresFixture postgres, ITestOutputHelper output, Action<World, Phone, PhoneCase> play) => PlayAsync(postgres, output, play, async () => _new ??= await MakeAsync(postgres, phone => phone.FirstSession()));

    /// <summary>
    /// The same after two double clicks on "Gifts" and an evening: a team of four at level 70 with items, the story won, rank 20, one hero awake. Only
    /// the story and the rank are written into the database, all else is played.
    /// </summary>
    public static Task GrownAsync(PostgresFixture postgres, ITestOutputHelper output, Action<World, Phone, PhoneCase> play) => PlayAsync(postgres, output, play, async () =>
    {
        if (_grown != null) return _grown.Value;
        await NewAsync(postgres, output, (_, _, _) => { });
        return (_grown = await MakeAsync(postgres, phone =>
        {
            for (var i = 0; i < 60 && phone.Desk.Player.Count("soul") < 30; i++) phone.Giant("fire_giant_first"); // where else a new player has them from
            phone.Awaken(phone.Desk.Player.Team[0].Id);
        }, await MakeAsync(postgres, Grow, _new))).Value;

        static void Grow(World world, Phone phone)
        {
            for (var i = 0; i < 2; i++) phone.Wait(world.GiveGiftsAsync());
            phone.TakeGifts();
            phone.Pull("ba_equipment_01", 6);
            phone.FromHome("Tabs/Units");
            phone.Tap("Auto");
            while (phone.Desk.PopUp != null && phone.Has("Yes")) phone.Tap("Yes");
            phone.Grow();
            phone.FromHome("Tabs/Units");
            phone.Tap("Columns");
            phone.Tap("Auto");
            phone.Tap("Finish");
            phone.Wait(world.WinTheStoryAsync(phone.Net.Player, 20));
        }
    });

    private static async Task PlayAsync(PostgresFixture postgres, ITestOutputHelper output, Action<World, Phone, PhoneCase> play, Func<Task<(World World, PhoneCase Case)>> before)
    {
        var (old, theirs) = await before();
        using var box = theirs.Copy();
        await using var world = await World.StartAsync(postgres, from: old);
        await OneThread.RunAsync(() =>
        {
            using var phone = new Phone(world, box);
            phone.Start();
            play(world, phone, box);
            foreach (var problem in phone.Problems.Concat(world.Wrong.Said)) output.WriteLine("problem " + problem);
            Assert.Empty(phone.Faults);
        });
    }

    private static Task<(World, PhoneCase)> MakeAsync(PostgresFixture postgres, Action<Phone> play, (World World, PhoneCase Case)? from = null) => MakeAsync(postgres, (_, phone) => play(phone), from);

    private static async Task<(World, PhoneCase)> MakeAsync(PostgresFixture postgres, Action<World, Phone> play, (World World, PhoneCase Case)? from)
    {
        var box = from?.Case ?? new PhoneCase();
        await using var world = await World.StartAsync(postgres, from: from?.World);
        await OneThread.RunAsync(() =>
        {
            using var phone = new Phone(world, box);
            phone.Start();
            play(world, phone);
        });
        return (world, box);
    }
}

/// <summary>Each button of each page once, with the answers of the real server: no fault, no empty page, no page without a way out, none that does nothing.</summary>
[Collection(RobotDays.Name)]
public sealed class EveryButtonOnce(PostgresFixture postgres, ITestOutputHelper output)
{
    /// <summary>
    /// Points of docs/playtest/first-week.md that nobody has mended yet. Whoever does takes the line away here.
    /// T-234, point 8: a dull button that does not say what is missing. All of these are of that ticket.
    /// </summary>
    private static readonly string[] Known =
    [
        "WearPage@Columns: nothing happens on [Main 'Choose an item']", "ColumnsPage@Columns: nothing happens on [Auto ", "ColumnsPage@Columns: nothing happens on [Reset ",
        "MaterialPage@Units_break: nothing happens on [Main 'Set']", "MaterialPage@Units_enhance: nothing happens on [Main 'Set']", "BreakPage@Units_break: nothing happens on [Main 'Choose material']",
        "SellPage@Equip_sell: nothing happens on [Main 'Choose an item']",
    ];

    [Fact]
    public Task OfANewPlayerOnTheDayOfTheFirstEvent() => RobotDays.NewAsync(postgres, output, (world, phone, box) =>
    {
        phone.Dispose();
        phone.Wait(world.PassAsync(new DateTimeOffset(2027, 1, 4, 18, 0, 0, TimeSpan.Zero) - world.Now));
        using var then = new Phone(world, box);
        then.Start();
        then.GoHome();
        Walk(then, 60);
    });

    [Fact]
    public Task WithEverythingOpen() => RobotDays.GrownAsync(postgres, output, (_, phone, _) => Walk(phone, 90));

    private void Walk(Phone phone, int leastPages)
    {
        using var file = Environment.GetEnvironmentVariable("ROBOT_LOG") is { } path ? new StreamWriter(path) { AutoFlush = true } : null; // for a person who wants to read all of it
        var walker = new Walker(phone, line => file?.WriteLine(line));
        walker.Walk(3000, TimeSpan.FromSeconds(60));
        output.WriteLine($"{walker.Presses} presses, {walker.Pages.Count} pages. Not pressed: {string.Join("; ", walker.Left)}");
        file?.WriteLine($"WALK {walker.Presses} presses, {walker.Pages.Count} pages. NEVER {string.Join(" ", AllTypes.Except(walker.Types).Order())}");
        var finds = walker.Finds.Where(find => !Known.Any(find.StartsWith)).ToArray();
        Assert.True(finds.Length == 0, string.Join("\n", finds));
        Assert.True(walker.Pages.Count >= leastPages, $"only {walker.Pages.Count} pages");
    }

    private static IEnumerable<string> AllTypes => typeof(Game.Menu.MenuPage).Assembly.GetTypes().Where(t => !t.IsAbstract && t.IsAssignableTo(typeof(Game.Menu.MenuPage))).Select(t => t.FullName!);
}
