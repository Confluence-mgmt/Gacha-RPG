using System.Diagnostics;
using Npgsql;

namespace Game.RoomBots;

public sealed record Order
{
    /// <summary>
    /// The 20 rooms of the check, fast instead of thorough: no rooms before the first look, a seat is held for 2 seconds. One loop: each may remember one room (README.md), and with two of them 20 rooms could hide one that
    /// is held for ever.
    /// </summary>
    public static Order Check { get; } = new() { IsCheck = true, HoldMs = 2_000, WarmUp = 0, PaceMs = 25, Settings = [("Rooms__Loops", "1")] };

    public ulong Seed { get; init; } = 51;

    public bool IsCheck { get; init; }

    public int Rooms { get; init; } = 20;

    /// <summary>Rooms that are open at one time. When one is over the next one opens.</summary>
    public int AtOnce { get; init; } = 20;

    /// <summary>Only this one, as it was in the big run.</summary>
    public int? Only { get; init; }

    /// <summary>The rooms play them in turn.</summary>
    public BotRaid[] Raids { get; init; } = [Content.Short, Content.Easy];

    /// <summary>Cores for the server. Null: all.</summary>
    public int? Cores { get; init; }

    /// <summary>From one opening to the next, so that the lobbies do not all come in one second.</summary>
    public int PaceMs { get; init; } = 100;

    /// <summary>In place of the minute of the server. Null: the minute.</summary>
    public int? HoldMs { get; init; }

    /// <summary>Rooms before the first measurement: they fill the pools and compile the code. As many as are open at one time later: the buffers of a connection stay for the next one.</summary>
    public int WarmUp { get; init; } = 4;

    /// <summary>Collects in the middle, when all rooms are open, to see what a room weighs. That stops the server for a moment, so not where lateness counts.</summary>
    public bool Weigh { get; init; }

    /// <summary>Settings of the server, such as Rooms__RoomsPerLoop.</summary>
    public (string Name, string Value)[] Settings { get; init; } = [];

    /// <summary>So long the server stays at the end, so that one can look into its memory.</summary>
    public int HoldS { get; init; }

    public string Folder { get; init; } = "";

    public BotRaid RaidOf(int room) => Raids[room % Raids.Length];

    public RoomPlan PlanOf(int room) => IsCheck ? Plan.ForCheck(Seed, room, RaidOf(room).Ticks) : Plan.Of(Seed, room, RaidOf(room).Ticks);

    /// <summary>The words for Program.cs that bring one room back.</summary>
    public string Again(int room) => $"{(IsCheck ? "--check " : "")}--seed {Seed} --room {room}" + (IsCheck ? "" : string.Concat(Raids.Select(raid => $" --raid {raid.Id}")));

    public Action<string> Say { get; init; } = _ => { };
}

public sealed record Outcome
{
    public required Order Order { get; init; }
    public required IReadOnlyList<RoomFacts> Rooms { get; init; }
    public required Verdict Verdict { get; init; }
    public required HostLook Host { get; init; }
    public double Seconds { get; init; }
    /// <summary>Seconds that all fights lasted, together.</summary>
    public double Fought { get; init; }
    public int MostRooms { get; init; }
    public int MostPhones { get; init; }
    public Usage Server { get; init; }
    public double Database { get; init; }
    public double Bots { get; init; }
    /// <summary>What all else on this machine used.</summary>
    public double Others { get; init; }
    public required Spread Rounds { get; init; }
    public double RoundsOver { get; init; }
    public required Spread Witness { get; init; }
    public required Spread BotsLate { get; init; }
    public long HeapBefore { get; init; }
    public long HeapAfter { get; init; }
    public long FreeBuffers { get; init; }
    public (int Rooms, int Phones, long Heap)? Weighed { get; init; }
    public long MostResident { get; init; }
}

/// <summary>All rooms of one run, with everything that has to be there for it.</summary>
public static class Crowd
{
    /// <summary>For the last seats and what is still being saved, after the time for which a seat is held.</summary>
    private static readonly TimeSpan Tidying = TimeSpan.FromSeconds(40);

    public static async Task<Outcome> RunAsync(Order order)
    {
        Directory.CreateDirectory(order.Folder);
        var config = Path.Combine(order.Folder, "config-" + Guid.NewGuid().ToString("N"));
        Content.Write(config, order.Raids.Contains(Content.Short), order.HoldMs);
        await using var postgres = await Postgres.StartAsync();
        await using var server = new Child<HostLook>([Host.Argument], order.Cores,
        [
            ("GAME_DB", postgres.Database), ("Game__ConfigFolder", config), (Host.LogVariable, Path.Combine(order.Folder, "T-051-server.log")), (Host.HoldVariable, order.HoldMs?.ToString() ?? ""),
            ("DOTNET_gcServer", "1"), // as the web SDK sets it for the real one. With one core .NET takes the other kind by itself
            ("Game__LoginsPerMinutePerAddress", "1000000"), // all bots have one address
            .. order.Settings,
        ]);
        var hello = await server.AskAsync("look");
        order.Say($"server on {hello.Address}, {hello.Cores} cores, {hello.Loops} loops, {(hello.IsServerGc ? "server" : "workstation")} collector");
        await using var people = new People(hello.Address, postgres.Database, order.Raids[0].Level);
        var world = new World(hello.Address, new(config, hello.ConfigHash));

        if (order.WarmUp > 0)
        {
            await PlayAsync(order with { Raids = [Content.Easy], Seed = order.Seed + 1_000_003, Rooms = order.WarmUp, AtOnce = order.WarmUp, Only = null }, people, world, null);
            await EmptyAsync(server, order);
        }
        await people.MakeAsync(Math.Max(0, (Math.Min(order.AtOnce, order.Only is null ? order.Rooms : 1) * 4) + 1 - people.Count));
        var before = await server.AskAsync("collect");

        var me = (await people.TakeAsync(1))[0];
        await using var witness = new Child<Spread>([Witness.Argument, hello.Address], null, [(Witness.TokenVariable, me.Token)]);
        do await Task.Delay(500); // until it asks its ten times a second. The last answer has cleared what it had
        while ((await witness.AskAsync("clear")).Count < 3);
        await server.AskAsync("mark");
        var (from, began) = (Used(), Stopwatch.GetTimestamp());
        using var watching = new CancellationTokenSource();
        var watch = new Peaks();
        var peaks = watch.RunAsync(server, order, watching.Token);

        var rooms = await PlayAsync(order, people, world, order.Weigh ? watch : null);

        var (to, seconds, late) = (Used(), Stopwatch.GetElapsedTime(began).TotalSeconds, await witness.AskAsync("look"));
        await watching.CancelAsync();
        await peaks;
        var then = await server.AskAsync("look");
        await witness.DisposeAsync();
        await EmptyAsync(server, order);
        var after = await CollectAsync(server);
        if (order.HoldS > 0)
        {
            order.Say($"{after.StillInMemory.Length} things are still in memory, and {after.Heap / 1e6:F1} MB. Process {server.Pid} waits {order.HoldS} s for whoever wants to look: dotnet-dump, gcroot");
            await Task.Delay(TimeSpan.FromSeconds(order.HoldS));
        }
        var ledger = await Pay.ReadAsync(postgres.Database);
        var fights = ledger.Fights.ToDictionary(fight => fight.Fight);
        foreach (var room in rooms) room.Saved = room.Fight is { } fight ? fights.GetValueOrDefault(fight) : null;
        var verdict = Judge.Of(rooms, await LeftoverAsync(postgres.Database, after, before) with { IsWarm = order.WarmUp > 0 }, [.. Pay.WhatIsWrong(ledger, world.Rules.Prizes, order.Raids[0].Level)]);
        await Evidence.WriteAsync(order, verdict.Suspects);
        var rounds = Spread.Of(then.Gaps);
        return new()
        {
            Order = order,
            Rooms = rooms,
            Verdict = verdict,
            Host = then,
            Seconds = seconds,
            Fought = rooms.Sum(room => room.Saved?.Ticks ?? 0) / (double)Sim.SimInfo.TicksPerSecond,
            MostRooms = watch.Rooms,
            MostPhones = watch.Phones,
            Server = new(to.Server.Ran - from.Server.Ran, to.Server.Waited - from.Server.Waited, to.Server.Resident),
            Database = to.Database - from.Database,
            Bots = to.Bots - from.Bots,
            Others = to.All - from.All - (to.Server.Ran - from.Server.Ran) - (to.Database - from.Database) - (to.Bots - from.Bots),
            Rounds = rounds,
            RoundsOver = then.Gaps.Skip(67).Sum() / (double)Math.Max(1, rounds.Count),
            Witness = late,
            BotsLate = Spread.Of(watch.Late),
            HeapBefore = before.Heap,
            HeapAfter = after.Heap,
            FreeBuffers = after.FreeBuffers,
            Weighed = watch.Weighed is { } weighed ? (weighed.Rooms, weighed.Phones, weighed.Heap - before.Heap) : null,
            MostResident = watch.Resident,
        };

        (Usage Server, double Database, double Bots, double All) Used() =>
            (Usage.Of(server.Pid), Usage.RanWithChildren(postgres.Pid), Usage.Of(Environment.ProcessId).Ran, Usage.MachineRan());
    }

    private static async Task<IReadOnlyList<RoomFacts>> PlayAsync(Order order, People people, World world, Peaks? weigh)
    {
        using var places = new SemaphoreSlim(order.AtOnce);
        int[] numbers = order.Only is { } only ? [only] : [.. Enumerable.Range(0, order.Rooms)];
        var all = new List<Task<RoomFacts>>();
        foreach (var number in numbers)
        {
            await places.WaitAsync();
            var raid = order.RaidOf(number);
            var plan = order.PlanOf(number);
            all.Add(OneAsync(plan, raid, await people.TakeAsync(plan.Bots.Length)));
            await Task.Delay(order.PaceMs);
            if (all.Count == Math.Min(order.AtOnce, numbers.Length)) weigh?.WeighSoon();
        }
        return await Task.WhenAll(all);

        async Task<RoomFacts> OneAsync(RoomPlan plan, BotRaid raid, Account[] team)
        {
            var facts = await Task.Run(() => new RoomScript(plan, raid, team, world).RunAsync());
            places.Release();
            if (facts.Why is not null || facts.Phones.Any(phone => phone.GaveUp is not null))
            {
                order.Say($"room {plan.Number} is not as it should be: {Judge.WhyNotFinished(facts) ?? "?"}. Again: {order.Again(plan.Number)}");
                return facts; // nobody knows where these players are now
            }
            // Who left keeps a seat until the fight is over, and nobody may have seen its end. The others who are not given back still have theirs too.
            var isOver = facts.Phones.Any(phone => phone.Heard is not null);
            foreach (var (account, phone) in team.Zip(facts.Phones))
                if (!phone.MaySit && (phone.State is PhoneEnd.Nowhere || (isOver && phone.State != PhoneEnd.Away) || phone.Heard is not null)) people.GiveBack(account);
            return facts;
        }
    }

    /// <summary>Until the server has nothing left, or the time for it is over. Then the judge sees what is left.</summary>
    private static async Task EmptyAsync(Child<HostLook> server, Order order)
    {
        var within = Tidying + TimeSpan.FromMilliseconds(order.HoldMs ?? 60_000);
        for (var began = Stopwatch.GetTimestamp(); Stopwatch.GetElapsedTime(began) < within; await Task.Delay(250))
            if (await server.AskAsync("look") is { Rooms: 0, Phones: 0, Fights: 0 }) return;
    }

    /// <summary>The last things of a call are thrown away a moment after it, so a second look is fair. What is really held stays, however often one looks.</summary>
    private static async Task<HostLook> CollectAsync(Child<HostLook> server)
    {
        var look = await server.AskAsync("collect");
        for (var i = 0; i < 10 && look.StillInMemory.Length > 0; i++)
        {
            await Task.Delay(500);
            look = await server.AskAsync("collect");
        }
        return look;
    }

    private static async Task<Leftover> LeftoverAsync(string database, HostLook after, HostLook before)
    {
        await using var source = NpgsqlDataSource.Create(database);
        return new()
        {
            Rooms = after.Rooms,
            Phones = after.Phones,
            Fights = after.Fights,
            OpenInDatabase = await CountAsync("SELECT count(*) FROM room_fights WHERE ended_at IS NULL"),
            FightersInDatabase = await CountAsync("SELECT count(*) FROM room_fighters WHERE state = 'fighting'"),
            StillInMemory = after.StillInMemory,
            Loops = after.Loops,
            Seen = after.Seen - before.Seen,
            Grown = after.Heap - before.Heap,
            Errors = after.Errors - before.Errors,
        };

        async Task<long> CountAsync(string sql)
        {
            await using var command = source.CreateCommand(sql);
            return (long)(await command.ExecuteScalarAsync())!;
        }
    }

    /// <summary>Looks once a second: the most rooms and phones, the most memory, and how late the timers of the bots are.</summary>
    private sealed class Peaks
    {
        private volatile bool _weighs;

        public int Rooms { get; private set; }
        public int Phones { get; private set; }
        public long Resident { get; private set; }
        public List<double> Late { get; } = [];
        public HostLook? Weighed { get; private set; }

        public void WeighSoon() => _weighs = true;

        public async Task RunAsync(Child<HostLook> server, Order order, CancellationToken stop)
        {
            var late = Task.Run(async () =>
            {
                while (!stop.IsCancellationRequested)
                {
                    var began = Stopwatch.GetTimestamp();
                    await Task.Delay(20, CancellationToken.None);
                    lock (Late) Late.Add(Stopwatch.GetElapsedTime(began).TotalMilliseconds - 20);
                }
            }, CancellationToken.None);
            var (began, weighAt) = (Stopwatch.GetTimestamp(), double.MaxValue);
            for (var turn = 0; !stop.IsCancellationRequested; turn++)
            {
                await Task.Delay(1_000, stop).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                Resident = Math.Max(Resident, Usage.Of(server.Pid).Resident);
                if (turn % 5 != 0) continue;
                var now = Stopwatch.GetElapsedTime(began).TotalSeconds;
                if (_weighs && weighAt == double.MaxValue) weighAt = now + 10; // the last lobbies are over by then
                var isWeighing = Weighed is null && now >= weighAt;
                var look = await server.AskAsync(isWeighing ? "collect" : "look");
                if (isWeighing) Weighed = look;
                (Rooms, Phones) = (Math.Max(Rooms, look.Rooms), Math.Max(Phones, look.Phones));
                if (turn % 15 == 0) order.Say($"{now,5:F0} s: {look.Rooms} rooms, {look.Phones} phones, {look.Fights} fights, loops {look.LoopBusy:P0} busy, {look.Errors} errors");
            }
            await late;
        }
    }
}
