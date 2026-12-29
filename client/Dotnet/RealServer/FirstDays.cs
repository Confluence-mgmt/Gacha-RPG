using System.Text.RegularExpressions;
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
    /// So many new players, one after the other in one world, each on a phone of his own and with heroes of his own. All that <see cref="NewAsync"/> gives are copies of one player:
    /// what he drew they all have.
    /// </summary>
    public static async Task ManyAsync(PostgresFixture postgres, int many, Action<int, Phone> play)
    {
        await using var world = await World.StartAsync(postgres);
        await OneThread.RunAsync(() =>
        {
            for (var number = 1; number <= many; number++)
            {
                using var box = new PhoneCase();
                using var phone = new Phone(world, box) { IsQuick = true };
                phone.Start();
                phone.FirstSession();
                play(number, phone);
                Assert.Empty(phone.Faults);
            }
        });
    }

    /// <summary>
    /// The same after two double clicks on "Gifts" and an evening: a team of four at level 70 with items, the story won, one hero awake. Only
    /// the story is written into the database, all else is played.
    /// </summary>
    public static Task GrownAsync(PostgresFixture postgres, ITestOutputHelper output, Action<World, Phone, PhoneCase> play) => PlayAsync(postgres, output, play, async () =>
    {
        if (_grown != null) return _grown.Value;
        await NewAsync(postgres, output, (_, _, _) => { });
        return (_grown = await MakeAsync(postgres, phone => phone.Awaken(phone.Desk.Player.Team[0].Id), await MakeAsync(postgres, Grow, _new))).Value;

        static void Grow(World world, Phone phone)
        {
            for (var i = 0; i < 2; i++) phone.Wait(world.GiveGiftsAsync());
            phone.TakeGifts();
            phone.Pull("ba_equipment_01", 6);
            phone.FromHome("Tabs/Units");
            phone.Tap("Auto");
            while (phone.Desk.PopUp != null && phone.Has("Yes")) phone.Tap("Yes");
            phone.Grow();
            phone.WearTheBest();
            phone.Wait(world.WinTheStoryAsync(phone.Net.Player));
        }
    });

    /// <summary>The evening of 4 January 2027: the first event is on, and the reward of the day waits.</summary>
    public static Phone ADayWithAnEvent(World world, Phone phone, PhoneCase box)
    {
        phone.Dispose();
        phone.Wait(world.PassAsync(new DateTimeOffset(2027, 1, 4, 18, 0, 0, TimeSpan.Zero) - world.Now));
        var then = new Phone(world, box);
        then.Start();
        return then;
    }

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
public sealed partial class EveryButtonOnce(PostgresFixture postgres, ITestOutputHelper output)
{
    [Fact]
    public Task OfANewPlayerOnTheDayOfTheFirstEvent() => RobotDays.NewAsync(postgres, output, (world, phone, box) =>
    {
        using var then = RobotDays.ADayWithAnEvent(world, phone, box);
        Check(Walk(then), 60);
    });

    [Fact]
    public async Task WithEverythingOpen()
    {
        Check(await EverythingAsync(), 90);
        var never = AllTypes.Except(Phone.Opened).Order().ToArray();
        Assert.True(never.All(NotHere.ContainsKey), "never opened: " + string.Join(" ", never.Where(type => !NotHere.ContainsKey(type))));
        Assert.Empty(NotHere.Keys.Except(AllTypes)); // a page that is gone, or has another name
    }

    /// <summary>One that one can see: the back gesture is there on Android, but no page says so.</summary>
    [Fact]
    public async Task EveryPageHasAWayOut()
    {
        var locked = (await EverythingAsync()).Locked.ToArray();
        Assert.True(locked.Length == 0, "no way out that one can see:\n" + string.Join("\n", locked));
    }

    /// <summary>On each page that opens: the app comes back to the front without a line, says so, and Retry brings the same page. PromiseTests loses it while something is paid.</summary>
    [Fact]
    public async Task EachPageComesBackAfterALostLine()
    {
        var walker = await EverythingAsync();
        output.WriteLine($"{walker.Lines} pages lost their line and came back");
        var cut = walker.Cut.Where(find => !PowerIsGone().IsMatch(find)).ToArray();
        Assert.True(cut.Length == 0, string.Join("\n", cut));
        Assert.True(walker.Lines >= 90, $"only {walker.Lines} pages");
    }

    /// <summary>Point 15 of docs/playtest/first-week.md: Retry does not ask for the power of the team again. Only this one number, and only on these two pages.</summary>
    [GeneratedRegex(@"^(UnitsPage@Units|EquipPage@Equip): after Retry it is another one: Power was '[0-9,]+[|]*Normal[|]' and is ''$")]
    private static partial Regex PowerIsGone();

    private static Walker? _everything;

    /// <summary>One walk for all three questions.</summary>
    private async Task<Walker> EverythingAsync()
    {
        if (_everything != null) return _everything;
        await RobotDays.GrownAsync(postgres, output, (world, phone, box) =>
        {
            using var then = RobotDays.ADayWithAnEvent(world, phone, box);
            _everything = Walk(then, careful: true);
        });
        return _everything!;
    }

    /// <summary>
    /// The walker itself: on a slow line the first button of each page that it presses loses its tap, and it has to notice every one of them. What the page
    /// asked for when it opened comes late, and counted once as what the button did.
    /// </summary>
    [Fact]
    public Task ADeadButtonIsFound() => RobotDays.NewAsync(postgres, output, (_, phone, _) =>
    {
        phone.Wire.Late = 20;
        var walker = new Walker(phone, _ => { });
        var (met, dead) = (new HashSet<string>(), new List<string>());
        phone.Deaf = id =>
        {
            var button = phone.Shown.First(e => e.Id == id);
            var find = $"{walker.Page()}: nothing happens on [{id} '{button.Text}']";
            if (dead.Contains(find)) return true; // also when it is tried once more
            if (button.State == UiKit.State.Selected || button.Tint == "off" || Walker.IsOnPurpose(find) || !met.Add(walker.Page())) return false;
            dead.Add(find);
            return true;
        };
        walker.Walk(110, TimeSpan.FromSeconds(40));
        output.WriteLine($"{dead.Count} dead buttons");
        Assert.Empty(dead.Except(walker.Finds));
        Assert.True(dead.Count >= 20, $"only {dead.Count} pages");
    });

    private Walker Walk(Phone phone, bool careful = false)
    {
        using var file = Environment.GetEnvironmentVariable("ROBOT_LOG") is { } path ? new StreamWriter(path) { AutoFlush = true } : null; // for a person who wants to read all of it
        var walker = new Walker(phone, line => file?.WriteLine(line)) { Careful = careful };
        walker.Walk(3000, TimeSpan.FromSeconds(180)); // 30 seconds here. The slowest of GitHub's machines need more than twice as long, and one that goes round in circles stops at the presses
        output.WriteLine($"{walker.Presses} presses, {walker.Pages.Count} pages. Not pressed: {string.Join("; ", walker.Left)}");
        return walker;
    }

    private static void Check(Walker walker, int leastPages)
    {
        Assert.True(walker.Finds.Count == 0, string.Join("\n", walker.Finds));
        Assert.True(walker.Pages.Count >= leastPages, $"only {walker.Pages.Count} pages");
    }

    /// <summary>
    /// Pages that neither this walk nor the days before it open, and why. A page that is new in the app and that nobody can come to makes the walk fail,
    /// until there is a way to it or a line here.
    /// </summary>
    private static readonly Dictionary<string, string> NotHere = new()
    {
        ["Game.Quests.EnergyPopUp"] = "there is energy enough: StretchTests.WithoutEnergy opens it",
        ["Game.Quests.OpenBattlePopUp"] = "after a fight that was cut off: StretchTests.ARestartInAFight opens it",
        ["Game.RoomScreens.ResultPopUp"] = "after a fight of a room: StretchTests.AFightForTwo opens it",
        ["Game.RoomScreens.LoadingPopUp"] = "the same, for the moment in which that fight loads",
        ["Game.ArenaScreens.OpenFightPopUp"] = "after a fight of the Arena that was cut off: StretchTests.ARestartInTheArena opens it",
        ["Game.ArenaScreens.ArenaNearPopUp"] = "needs a ranking with others in it",
        ["Game.MenuPages.ChoicesPopUp"] = "what one can do about another player: friends, guests and members of a guild",
        ["Game.MenuPages.AgePopUp"] = "only when the server took no answer at the start",
        ["Game.MoneyPages.LimitPopUp"] = Closed,
        ["Game.MoneyPages.OnePurchasePage"] = Closed,
        ["Game.MoneyShop.DirectPopUp"] = Closed,
        ["Game.MoneyShop.MoneyShopPage"] = Closed,
        ["Game.MoneyShop.NewsPopUp"] = Closed,
        ["Game.MoneyShop.PackPopUp"] = Closed,
        ["Game.MoneyShop.TicketPopUp"] = Closed,
        ["Game.MoveAccount.EndLinksPage"] = NoLinks,
        ["Game.MoveAccount.MoveAccountPage"] = NoLinks,
        ["Game.MoveAccount.TwoAccountsPage"] = NoLinks,
    };

    private const string Closed = "buying with money is closed", NoLinks = "the server has no store accounts to link with, so nothing leads there";

    private static IEnumerable<string> AllTypes => typeof(Game.Menu.MenuPage).Assembly.GetTypes().Where(t => !t.IsAbstract && t.IsAssignableTo(typeof(Game.Menu.MenuPage))).Select(t => t.FullName!);
}
