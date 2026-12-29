using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Game.Contracts;
using Game.Playtest.Robot;
using Grpc.Core;

namespace Game.Playtest.Tests;

/// <summary>What somebody does who tries the game: Start, play, Gifts, Stop, the next day, Start over. The real programs on a real Postgres 16.</summary>
public sealed class PlaytestTests : IDisposable
{
    private static readonly string Usual = $"http://127.0.0.1:{House.Port}";
    private readonly Computer _computer = new();

    public void Dispose() => _computer.Dispose();

    /// <summary>One long day, because each start costs seconds. The next day everything is still there, and only "Start over" begins anew.</summary>
    [Fact]
    public async Task ADayOfPlaying()
    {
        var start = await _computer.StartAsync();
        string secret;
        Note evening;
        using (var older = new Player(Usual, Computer.Config)) await older.LookAsync(); // somebody was there before: the gifts are for whoever came last
        using (var phone = new Player(Usual, Computer.Config))
        {
            await phone.PlayAsync();
            var played = await phone.LookAsync();
            Assert.Equal("s1_1", played.Won);

            var gifts = _computer.Do("gifts");
            await gifts.EndsWithAsync(0);
            var heroes = Computer.Config.Tables.UnitTable.All.Count;
            Assert.Contains($"all {heroes} heroes", gifts.Text, StringComparison.Ordinal);
            Assert.Equal(1L, await _computer.ScalarAsync($"SELECT count(*) FROM admin_gifts WHERE player_id = '{phone.Id}'"));
            Assert.Equal(1L, await _computer.ScalarAsync("SELECT count(*) FROM admin_gifts"));
            // A new rank fills the energy to what this rank can have, and the gift comes on top.
            var most = (await (await phone.ServiceAsync<IDailyService>()).GetDaily()).Energy.Cap;
            Assert.True(most > played.Energy);
            Assert.Equal(most + 500, (await phone.LookAsync()).Energy);
            Assert.Equal(played.Units, (await phone.LookAsync()).Units); // it lies in the mail until somebody takes it
            Assert.InRange(await phone.TakeGiftsAsync(), 1, 50);
            var rich = await phone.LookAsync();
            Assert.Equal((played.Units + heroes, played.Crystals + 5_000), (rich.Units, rich.Crystals));
            var wallet = await (await phone.ServiceAsync<IWalletService>()).GetWallet();
            Assert.All(Computer.Config.Tables.MaterialTable.All, material => Assert.True(wallet.Items.Single(line => line.Item == material.Id).Count >= 500, material.Id));

            await phone.PullAsync();
            evening = await phone.LookAsync();
            Assert.Equal((1, rich.Items + 1), (evening.Pulls, evening.Items));
            secret = evening.Secret;
            await BuyingIsClosedAsync(phone);
            await SaysItsCommitAsync();
        }

        var stop = _computer.Do("stop");
        await stop.EndsWithAsync(0);
        Assert.Contains("Everything is saved", stop.Text, StringComparison.Ordinal);
        await start.EndsWithAsync(0);
        Assert.False(File.Exists(Path.Combine(_computer.Home.World, "postmaster.pid")), "the database ended cleanly");
        NoKeyIsSaid(start);

        // The next day the computer is switched off in the middle of it, and only the database lives on.
        start = await _computer.StartAsync();
        Assert.Equal(evening, await LookAsync(secret) with { Energy = evening.Energy });
        start.Kill();
        await start.EndsWithAsync(137);
        Assert.True(File.Exists(Path.Combine(_computer.Home.World, "postmaster.pid")));
        start = await _computer.StartAsync();
        Assert.Equal(evening, await LookAsync(secret) with { Energy = evening.Energy });

        // It asks first, and only a whole yes counts.
        foreach (var typed in new[] { "", "y", "no" })
        {
            var over = _computer.Do("start-over", typed);
            await over.EndsWithAsync(0);
            Assert.Contains("Nothing was changed", over.Text, StringComparison.Ordinal);
        }
        Assert.Equal(evening.Player, (await LookAsync(secret)).Player);
        var yes = _computer.Do("start-over", "yes");
        await yes.EndsWithAsync(0);
        await start.EndsWithAsync(0);
        Assert.Single(Directory.GetDirectories(_computer.Home.Folder, "world-until-*")); // nothing is deleted

        // Closing the window ends it as cleanly as Stop.
        start = await _computer.StartAsync();
        var fresh = await LookAsync(secret);
        Assert.NotEqual(evening.Player, fresh.Player);
        Assert.Equal(("", 0, 0L), (fresh.Won, fresh.Units, fresh.Crystals));
        start.CloseWindow();
        await start.EndsWithAsync(0);
        Assert.False(File.Exists(Path.Combine(_computer.Home.World, "postmaster.pid")));
        NoKeyIsSaid(start);
    }

    /// <summary>After one click nothing that is in this version is closed any more, and the server itself says yes to it. Only for whoever came last.</summary>
    [Fact]
    public async Task GiftsOpenEverything()
    {
        const string Embers = "soul";
        var start = await _computer.StartAsync();
        using var older = new Player(Usual, Computer.Config);
        await older.LookAsync();
        using var phone = new Player(Usual, Computer.Config);
        await (await phone.ServiceAsync<IPrivacyService>()).AnswerAge(new() { RequestId = Guid.NewGuid(), Year = 1990, Month = 6, Salt = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32) }); // a guild asks for it
        await phone.LookAsync(); // the very first minute, before any fight: later is no harder, and ADayOfPlaying has it
        Assert.Contains(await ClosedAsync(phone), one => one.What == Unlock.Arena);

        await GiveAsync();
        var info = await (await phone.ServiceAsync<IProgressService>()).GetProgress();
        Assert.NotEmpty(info.Unlocks);
        Assert.All(info.Unlocks, one => Assert.True(one.Open, one.What.ToString())); // what no player of this version can have (R79) is not among them
        var rank = (await (await phone.ServiceAsync<IRanksService>()).GetRank()).Now.Rank;
        Assert.Equal(info.Unlocks.Max(one => one.Rank), rank);
        await phone.TakeGiftsAsync();
        var wallet = await (await phone.ServiceAsync<IWalletService>()).GetWallet();
        Assert.True(wallet.Items.Single(line => line.Item == Embers).Count >= 180, "to wake a hero, and to make one of four stars one of five and wake it");
        // Each of them asks the server's own lock once more.
        await (await phone.ServiceAsync<IArenaService>()).OpenArena(new() { RequestId = Guid.NewGuid() });
        await (await phone.ServiceAsync<IGuildService>()).FoundGuild(new() { RequestId = Guid.NewGuid(), Name = "Lantern House", About = "", Open = true });
        Assert.Null((await (await phone.ServiceAsync<IWeeklyRaidService>()).GetWeeklyRaid()).Refused);

        // Once more brings more to spend and no higher rank. The story is still to be played.
        await GiveAsync();
        Assert.Equal(rank, (await (await phone.ServiceAsync<IRanksService>()).GetRank()).Now.Rank);
        Assert.Equal("", (await phone.LookAsync()).Won);

        // The other one has nothing of it.
        Assert.Equal(1, (await (await older.ServiceAsync<IRanksService>()).GetRank()).Now.Rank);
        Assert.Contains(await ClosedAsync(older), one => one.What == Unlock.Arena);
        await _computer.Do("stop").EndsWithAsync(0);
        await start.EndsWithAsync(0);

        async Task GiveAsync()
        {
            var gifts = _computer.Do("gifts");
            await gifts.EndsWithAsync(0);
            Assert.Contains("Arena, guild and raids are open", gifts.Text, StringComparison.Ordinal);
        }
        static async Task<UnlockInfo[]> ClosedAsync(Player player) => [.. (await (await player.ServiceAsync<IProgressService>()).GetProgress()).Unlocks.Where(one => !one.Open)];
    }

    /// <summary>Whoever has played before the click loses nothing by it, and gets no more than what is missing. Each of them is the newest player at the time of their click.</summary>
    [Fact]
    public async Task GiftsAfterSomePlay()
    {
        var start = await _computer.StartAsync();
        (int Rank, long Xp, int RankAfter, long XpAfter)[] players =
        [
            (1, 157, 20, 7), // 43 are missing for the next rank, and XP comes in tens
            (19, 6_150, 20, 0), // the last 50
            (20, 1_234, 20, 1_234),
            (27, 55, 27, 55),
        ];
        foreach (var (rank, xp, rankAfter, xpAfter) in players)
        {
            using var phone = new Player(Usual, Computer.Config);
            await phone.LookAsync();
            await _computer.ScalarAsync($"INSERT INTO rank_xp (player_id, xp) SELECT id, {xp} FROM players WHERE id = '{phone.Id}' RETURNING 1");
            await _computer.ScalarAsync($"UPDATE players SET rank = {rank} WHERE id = '{phone.Id}' RETURNING 1");
            var before = (await phone.LookAsync()).Energy;

            await _computer.Do("gifts").EndsWithAsync(0);
            var now = (await (await phone.ServiceAsync<IRanksService>()).GetRank()).Now;
            Assert.Equal((rankAfter, xpAfter), (now.Rank, now.Xp));
            var energy = (await (await phone.ServiceAsync<IDailyService>()).GetDaily()).Energy;
            Assert.Equal((rankAfter > rank ? energy.Cap : before) + 500, energy.Points); // only a new rank fills it
            // What nobody of this version can have is not written down either: it would be open on the day it comes.
            Assert.Equal("Arena Awakening Coop DailyMissions EquipmentUpgrade Friends GiantBosses Guilds Shop WeeklyRaid",
                await _computer.ScalarAsync($"SELECT string_agg(feature, ' ' ORDER BY feature COLLATE \"C\") FROM progress_features WHERE player_id = '{phone.Id}'"));
        }
        await _computer.Do("stop").EndsWithAsync(0);
        await start.EndsWithAsync(0);
    }

    [Fact]
    public async Task WhatCanGoWrong()
    {
        // Nothing runs yet, and each of them says what to do.
        var gifts = _computer.Do("gifts");
        await gifts.EndsWithAsync(1);
        Assert.Contains("Double click Start", gifts.Text, StringComparison.Ordinal);
        await _computer.Do("stop").EndsWithAsync(0);
        await _computer.Do("what").EndsWithAsync(1);

        // Half a world, from a computer that was switched off in the very first minute. And another program has the usual port.
        Directory.CreateDirectory(_computer.Home.World + ".half/base");
        using var other = new TcpListener(IPAddress.Loopback, House.Port);
        other.Start();
        // Settings that somebody has for the real server or for another Postgres count nothing here.
        var start = await _computer.StartAsync(("GAME_DB", "Host=nowhere"), ("ASPNETCORE_URLS", "http://0.0.0.0:80"), ("PGPORT", "1"), ("Admin__Secret", "weak"));
        Assert.Contains($"10.0.2.2:{House.Port + 1}", start.Text, StringComparison.Ordinal);

        gifts = _computer.Do("gifts");
        await gifts.EndsWithAsync(1);
        Assert.Contains("There is no player yet", gifts.Text, StringComparison.Ordinal);

        var second = _computer.Do("start");
        await second.EndsWithAsync(0);
        Assert.Contains("running already", second.Text, StringComparison.Ordinal);
        using (var phone = new Player($"http://127.0.0.1:{House.Port + 1}", Computer.Config)) Assert.Equal(60, (await phone.LookAsync()).Energy);

        await _computer.Do("stop").EndsWithAsync(0);
        await start.EndsWithAsync(0);
        File.Delete(_computer.Home.KeyFile);
        var lost = _computer.Do("start");
        await lost.EndsWithAsync(1);
        Assert.Contains("Start over", lost.Text, StringComparison.Ordinal);
    }

    /// <summary>Everything that ends the game says why, and never READY over a server that is gone. Nothing of it changes the saved game.</summary>
    [Fact]
    public async Task ItSaysWhyItEnds()
    {
        var start = await _computer.StartAsync();
        _computer.KillDatabase();
        await start.EndsWithAsync(1);
        Assert.Contains("The database has ended by itself", start.Text, StringComparison.Ordinal);

        // A newer zip was here, and somebody starts the old one again.
        start = await _computer.StartAsync();
        await _computer.ScalarAsync("INSERT INTO schemaversions (scriptname, applied) VALUES ('Game.Server.Migrations.9999_later.sql', now()) RETURNING 1");
        const string Sum = "SELECT (SELECT count(*) FROM schemaversions) * 1000 + (SELECT count(*) FROM config_versions)";
        var before = await _computer.ScalarAsync(Sum);
        await _computer.Do("stop").EndsWithAsync(0);
        await start.EndsWithAsync(0);
        var older = _computer.Do("start");
        await older.EndsWithAsync(1);
        Assert.Contains("from a newer version", older.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("   at ", older.Text, StringComparison.Ordinal);
        Assert.Equal(before, await _computer.WithDatabaseAsync(() => _computer.ScalarAsync(Sum)));

        var key = File.ReadAllText(_computer.Home.KeyFile);
        File.WriteAllText(_computer.Home.KeyFile, new string('A', 64));
        var wrong = _computer.Do("start");
        await wrong.EndsWithAsync(1);
        Assert.Contains("was changed", wrong.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("   at ", wrong.Text, StringComparison.Ordinal);
        File.WriteAllText(_computer.Home.KeyFile, key);
        Assert.False(File.Exists(Path.Combine(_computer.Home.World, "postmaster.pid")));
        await _computer.WithDatabaseAsync(async () =>
        {
            Assert.Equal(before, await _computer.ScalarAsync(Sum));
            // It was left over, as after a hard end. "Start over" ends it before it touches its files.
            var over = _computer.Do("start-over", "yes");
            await over.EndsWithAsync(0);
            var old = Assert.Single(Directory.GetDirectories(_computer.Home.Folder, "world-until-*"));
            Assert.False(File.Exists(Path.Combine(old, "postmaster.pid")), "the database of the old game still runs");
            return 0;
        });
    }

    /// <summary>Another user of the same computer, and a program without the word for it, get nothing out of the door.</summary>
    [Fact]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public async Task TheDoorIsForTheSameUserOnly()
    {
        var asked = new System.Collections.Concurrent.ConcurrentQueue<string>();
        using var stop = new CancellationTokenSource();
        var name = "game-playtest-test-" + Guid.NewGuid().ToString("N");
        var open = Door.ServeAsync(name, word =>
        {
            asked.Enqueue(word);
            return Task.FromResult((true, "yes"));
        }, stop.Token);
        Assert.Equal((true, "yes"), await Door.AskAsync(name, "me"));
        // On Linux the rights of its file would keep others out by themselves. Windows has none, so they go: now the door itself has to look who comes.
        File.SetUnixFileMode(Path.Combine(Path.GetTempPath(), "CoreFxPipe_" + name), (UnixFileMode)0b111_111_111);
        Computer.AsAnotherUser("python3", "-I", "-c", "import socket,sys\ns=socket.socket(socket.AF_UNIX)\ns.connect(sys.argv[1])\ns.sendall(b'other\\n')\ns.settimeout(5)\nprint(s.recv(99))",
            Path.Combine(Path.GetTempPath(), "CoreFxPipe_" + name));
        Assert.Equal((true, "yes"), await Door.AskAsync(name, "me again"));
        await stop.CancelAsync();
        await open;
        Assert.Equal(["me", "me again"], asked);
    }

    private static async Task<Note> LookAsync(string secret)
    {
        using var phone = new Player(Usual, Computer.Config, secret);
        await phone.ServiceAsync<IPlayerService>();
        return await phone.LookAsync();
    }

    /// <summary>In every answer, also one that refuses: an app that is too old may get no other.</summary>
    private static async Task SaysItsCommitAsync()
    {
        using var http = new HttpClient(new SocketsHttpHandler { UseProxy = false }) { DefaultRequestVersion = HttpVersion.Version20, DefaultVersionPolicy = HttpVersionPolicy.RequestVersionExact };
        using var answer = await http.PostAsync($"{Usual}/IGoneService/Gone", null);
        Assert.Equal(PlaytestServer.Commit, Assert.Single(answer.Headers.GetValues(PlaytestServer.CommitHeader)));
    }

    private static async Task BuyingIsClosedAsync(Player phone)
    {
        var purchases = await phone.ServiceAsync<IPurchasesService>();
        foreach (var store in Enum.GetValues<PurchaseStore>().Where(store => store != PurchaseStore.None))
        {
            var offers = (await purchases.GetPurchases(new() { Store = store })).Offers;
            Assert.NotEmpty(offers);
            Assert.All(offers, offer => Assert.NotNull(offer.Refused));
            var no = await Assert.ThrowsAsync<RpcException>(async () => await purchases.StartPurchase(new() { RequestId = Guid.NewGuid(), Store = store, Offer = offers[0].Id }));
            Assert.Contains(no.Status.Detail, Words());
        }
        // Whatever it is refused with, the app has words for it.
        static string[] Words() => [.. JsonDocument.Parse(File.ReadAllText(Path.Combine(Repo(), "strings/text/purchases.en.json"))).RootElement.EnumerateObject().Select(one => one.Name.Replace("refused.", "", StringComparison.Ordinal))];
    }

    private void NoKeyIsSaid(Click start)
    {
        var key = File.ReadAllText(_computer.Home.KeyFile);
        Assert.Equal(64, key.Length);
        foreach (var text in new[] { start.Text, File.ReadAllText(_computer.Home.Log), File.ReadAllText(_computer.Home.DatabaseLog) })
        {
            Assert.DoesNotContain(key, text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Password", text, StringComparison.OrdinalIgnoreCase);
        }
        Assert.Equal(["database-key.txt"], Directory.GetFiles(_computer.Home.Folder).Select(Path.GetFileName).Where(name => name!.Contains("key", StringComparison.Ordinal)));
        if (!OperatingSystem.IsWindows()) Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(_computer.Home.KeyFile));
    }

    internal static string Repo()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "AGENTS.md"))) folder = Path.GetDirectoryName(folder)!;
        return folder;
    }
}
