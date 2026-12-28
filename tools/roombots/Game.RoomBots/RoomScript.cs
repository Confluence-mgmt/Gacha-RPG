using System.Diagnostics;
using Game.Contracts;
using Grpc.Core;

namespace Game.RoomBots;

/// <summary>Where the bots play.</summary>
public sealed record World(string Address, Rulebook Rules);

/// <summary>One room from "create" to the last goodbye, as its plan says.</summary>
public sealed class RoomScript(RoomPlan plan, BotRaid raid, Account[] people, World world)
{
    /// <summary>How long a player waits in the lobby, for an answer and in front of a fight that stands still, before giving up. README.md.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    /// <summary>"rooms_server_full": the player looks at the message and tries again.</summary>
    private static readonly TimeSpan FullPause = TimeSpan.FromSeconds(3), FullPatience = TimeSpan.FromMinutes(2);

    private const int MostStarts = 3;

    private readonly RoomFacts _facts = new(plan);
    private readonly TaskCompletionSource<string> _code = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource[] _seated = [.. plan.Bots.Select(_ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously))];
    private readonly TaskCompletionSource _quit = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly CancellationTokenSource _broken = new();
    private readonly int[] _connections = new int[plan.Bots.Length];
    private readonly Phone?[] _phones = new Phone?[plan.Bots.Length]; // the one in use

    public async Task<RoomFacts> RunAsync()
    {
        var began = Stopwatch.GetTimestamp();
        if (!Array.Exists(plan.Bots, bot => bot.LeavesLobby)) _quit.SetResult();
        await Task.WhenAll(plan.Bots.Select(bot => Task.Run(() => PlayAsync(bot))));
        _facts.Seconds = Stopwatch.GetElapsedTime(began).TotalSeconds;
        _broken.Dispose();
        return _facts;
    }

    private async Task PlayAsync(BotPlan bot)
    {
        var facts = _facts.Phones[bot.Number];
        facts.Player = people[bot.Number].Id;
        try
        {
            if (await SitDownAsync(bot) is not { } phone) return;
            await _quit.Task.WaitAsync(_broken.Token);
            if (await StartAsync(phone, bot) is { } inIt) await FightAsync(inIt, bot);
        }
        catch (OperationCanceledException) when (_broken.IsCancellationRequested)
        {
            // Somebody else has said why.
        }
        catch (Exception e) when (e is GaveUpException || IsNetwork(e))
        {
            facts.GaveUp = e is GaveUpException ? e.Message : $"{e.GetType().Name}: {e.Message}";
            if (_facts.Fight is null)
            {
                _facts.Why ??= $"player {bot.Number}: {facts.GaveUp}";
                await _broken.CancelAsync();
            }
        }
        finally
        {
            if (_phones[bot.Number] is { } last) await last.DisposeAsync();
        }
    }

    /// <summary>From nothing to a seat with units. A line that breaks on the way costs a new connection, and then the player goes on where the server says that they are.</summary>
    /// <returns>Null: out of the room again, as planned.</returns>
    private async Task<Phone?> SitDownAsync(BotPlan bot)
    {
        var units = people[bot.Number].Units;
        for (var (began, isNew, isLeaving) = (Stopwatch.GetTimestamp(), true, false); ; isNew = false)
        {
            var phone = await ConnectAsync(bot);
            try
            {
                var no = isNew ? RoomsErrorCodes.NoRoom : await phone.AskAsync(hub => hub.Join(Join("")));
                if (no == RoomsErrorCodes.NoRoom && isLeaving) return Quit();
                if (no == RoomsErrorCodes.NoRoom && bot.Number > 0) no = await JoinAsync(phone, await _code.Task.WaitAsync(_broken.Token));
                else if (no == RoomsErrorCodes.NoRoom) no = await OpenAsync(phone);
                Must("into the room", no);
                if (!await phone.UntilAsync(() => phone.Room is not null || phone.Dropped is not null, Patience)) throw new GaveUpException("the room was never shown");
                if (bot.Number == 0 && phone.Room is not null) _code.TrySetResult(phone.Room.Code);
                Must("choose units", await phone.AskAsync(hub => hub.ChooseUnits(new() { RequestId = Guid.NewGuid(), Units = [.. units[bot.FirstUnit..], .. units[..bot.FirstUnit]] })));
                _seated[bot.Number].TrySetResult();
                await Task.WhenAll(_seated.Select(one => one.Task)).WaitAsync(_broken.Token);
                if (!bot.LeavesLobby) return phone;
                isLeaving = true;
                Must("leave the lobby", await phone.AskAsync(hub => hub.Leave(Plain)));
                return Quit();
            }
            catch (Exception e) when (IsNetwork(e) && !_broken.IsCancellationRequested)
            {
                await BrokenAsync(phone, bot, e, began);
            }
        }

        Phone? Quit()
        {
            _quit.SetResult();
            return null;
        }
    }

    /// <summary>A request without an answer. When the connection has gone, the app takes a new one. Else it is a fault of the server, and that is no reason to try again.</summary>
    private async Task BrokenAsync(Phone phone, BotPlan bot, Exception e, long began)
    {
        if (!await phone.UntilAsync(() => phone.Dropped is not null || phone.Closed is not null, TimeSpan.FromSeconds(5))) throw new GaveUpException($"no answer, and the connection is there: {e.Message}");
        if (phone.Closed is { } closed) throw new GaveUpException($"closed: {closed.Code}");
        if (Stopwatch.GetElapsedTime(began) > Patience) throw new GaveUpException($"the connection breaks again and again: {e.Message}");
        _facts.Phones[bot.Number].Dropped.Enqueue($"at tick {phone.Tick}: {phone.Dropped}");
        await phone.DisposeAsync();
        await Task.Delay(500);
    }

    private static bool IsNetwork(Exception e) => e is RpcException or IOException or TimeoutException or OperationCanceledException or ObjectDisposedException or HttpRequestException;

    private Task<string?> JoinAsync(Phone phone, string code) => phone.AskAsync(hub => hub.Join(Join(code)));

    /// <returns>Null: there is a room.</returns>
    private async Task<string?> OpenAsync(Phone phone)
    {
        for (var began = Stopwatch.GetTimestamp(); ;)
        {
            var no = await phone.AskAsync(hub => hub.Create(new() { RequestId = Guid.NewGuid(), Version = RoomsVersion.Current, ConfigHash = world.Rules.Hash, SimVersion = Sim.SimInfo.Version, Raid = raid.Id, Kind = RoomKind.Code }));
            if (no != RoomsErrorCodes.ServerFull || Stopwatch.GetElapsedTime(began) > FullPatience) return no;
            _facts.Full++;
            await Task.Delay(FullPause);
        }
    }

    /// <summary>Everybody says yes until the fight is there.</summary>
    /// <returns>Null: the player is away for good.</returns>
    private async Task<Phone?> StartAsync(Phone phone, BotPlan bot)
    {
        var (fell, problems, until) = (false, 0, Stopwatch.GetTimestamp());
        while (phone.Fight is null)
        {
            if (Stopwatch.GetElapsedTime(until) > Patience) throw new GaveUpException($"no fight, the room is in {phone.Room?.Stage}, {phone.Room?.Problem}");
            if (phone.Dropped is not null || phone.Closed is not null)
            {
                _facts.Phones[bot.Number].Dropped.Enqueue($"before the fight: {phone.Closed?.Code ?? phone.Dropped}");
                if (await AgainAsync(phone, bot, 500) is not { } next) return null;
                phone = next;
                continue;
            }
            if (bot.FallsOutInCountdown && !fell && phone.Room!.Stage is RoomStage.Countdown or RoomStage.Starting)
            {
                fell = true;
                phone.Lose(bot.Number % 2 == 0 ? Gone.HangsUp : Gone.FallsSilent);
                if (await AgainAsync(phone, bot, bot.CountdownBackAfterMs) is not { } next) return null;
                phone = next;
                continue;
            }
            var seen = phone.Room!.Version;
            if (phone.Room.Stage == RoomStage.Lobby && phone.Me is { Ready: false })
            {
                if (phone.Room.Problem is { } problem && ++problems >= MostStarts) throw new GaveUpException($"the fight does not begin: {problem}");
                string? no;
                try
                {
                    no = await phone.AskAsync(hub => hub.SetReady(new() { RequestId = Guid.NewGuid(), Ready = true, Seen = seen }));
                }
                catch (Exception e) when (IsNetwork(e))
                {
                    await BrokenAsync(phone, bot, e, until);
                    continue;
                }
                if (no is not (null or RoomsErrorCodes.Changed or RoomsErrorCodes.Started)) throw new GaveUpException($"ready: {no}");
            }
            await phone.UntilAsync(() => phone.Fight is not null || phone.Dropped is not null || phone.Closed is not null || phone.Room!.Version > seen, TimeSpan.FromSeconds(5));
        }
        return phone;
    }

    private async Task FightAsync(Phone phone, BotPlan bot)
    {
        var facts = _facts.Phones[bot.Number];
        var next = 0;
        while (true)
        {
            if (phone.Fight is null) // dropped again on the way in
            {
                facts.Dropped.Enqueue($"on the way back: {phone.Closed?.Code ?? phone.Dropped}");
                if (await AgainAsync(phone, bot, 500) is not { } retry) return;
                phone = retry;
                continue;
            }
            (_facts.Fight, facts.State) = (phone.Fight.Fight, PhoneEnd.There);
            phone.Play(bot.Taps());
            var at = next < bot.Troubles.Length ? bot.Troubles[next].At : bot.LeavesAt ?? int.MaxValue;
            for (var tick = -1; !await phone.UntilAsync(() => phone.Result is not null || phone.Dropped is not null || phone.Closed is not null || phone.Tick >= at, Patience); tick = phone.Tick)
                if (phone.Tick == tick) throw new GaveUpException($"no end, the last tick was {tick}");

            if (phone.Result is { } result)
            {
                facts.Heard = result.Outcome;
                try
                {
                    Must("leave the results", await phone.AskAsync(hub => hub.Leave(Plain)));
                }
                catch (Exception e) when (IsNetwork(e))
                {
                    await BrokenAsync(phone, bot, e, Stopwatch.GetTimestamp());
                    facts.MaySit = true; // the player has seen it all, and does not come back for that. The seat goes by itself
                }
                return;
            }
            Phone? back;
            if (phone.Dropped is not null || phone.Closed is not null)
            {
                facts.Dropped.Enqueue($"at tick {phone.Tick}: {phone.Closed?.Code ?? phone.Dropped}");
                back = await AgainAsync(phone, bot, 500);
            }
            else if (next < bot.Troubles.Length)
            {
                var trouble = bot.Troubles[next++];
                facts.State = PhoneEnd.Away;
                phone.Lose(trouble.How);
                if (trouble.BackAfterMs is not { } ms) return;
                back = await AgainAsync(phone, bot, ms);
            }
            else
            {
                await LeaveForGoodAsync(phone, bot, facts);
                return;
            }
            if (back is null) return;
            phone = back;
        }
    }

    /// <summary>13.4: no reward, and no way back while the fight goes on.</summary>
    private async Task LeaveForGoodAsync(Phone phone, BotPlan bot, PhoneFacts facts)
    {
        for (var (began, isOut) = (Stopwatch.GetTimestamp(), false); ;)
        {
            try
            {
                if (!isOut)
                {
                    var asked = phone.Tick;
                    Must("leave the fight", await phone.AskAsync(hub => hub.Leave(Plain)));
                    if (asked >= 0) facts.Leaves = (asked, phone.Tick);
                }
                (isOut, facts.State) = (true, PhoneEnd.Left);
                await Task.Delay(1_000);
                var no = await phone.AskAsync(hub => hub.Join(Join("")));
                if (no is not (RoomsErrorCodes.Left or RoomsErrorCodes.NoRoom)) throw new GaveUpException($"back after leaving on purpose: {no ?? "let in"}");
                return;
            }
            catch (Exception e) when (IsNetwork(e))
            {
                await BrokenAsync(phone, bot, e, began);
                phone = await ConnectAsync(bot);
                if (isOut) continue;
                // Whether the server heard it is not known. If it did not, the player is in the fight again, and says it again.
                try
                {
                    isOut = await phone.AskAsync(hub => hub.Join(Join(""))) is RoomsErrorCodes.Left or RoomsErrorCodes.NoRoom;
                }
                catch (Exception again) when (IsNetwork(again))
                {
                    // The next Leave says so too.
                }
            }
        }
    }

    /// <summary>
    /// After a while with a new connection back into the room. If the fight is over by then, the player asks how it went.
    /// </summary>
    /// <returns>Null: there is nothing to go back to.</returns>
    private async Task<Phone?> AgainAsync(Phone old, BotPlan bot, int afterMs)
    {
        var facts = _facts.Phones[bot.Number];
        facts.State = PhoneEnd.Away;
        await Task.Delay(afterMs);
        await old.DisposeAsync();
        for (var began = Stopwatch.GetTimestamp(); ;)
        {
            var phone = await ConnectAsync(bot);
            try
            {
                return await ReturnAsync(phone, facts);
            }
            catch (Exception e) when (IsNetwork(e))
            {
                await BrokenAsync(phone, bot, e, began);
            }
        }
    }

    private async Task<Phone?> ReturnAsync(Phone phone, PhoneFacts facts)
    {
        var no = await phone.AskAsync(hub => hub.Join(Join("")));
        if (no is null)
        {
            facts.CameBack++;
            await phone.UntilAsync(() => phone.Dropped is not null || phone.Closed is not null || phone.Room is { Stage: not RoomStage.Fighting } || phone.Fight is not null, Patience);
            if (phone.Fight is not null || phone.Room is { Stage: not (RoomStage.Results or RoomStage.Fighting) } || phone.Dropped is not null) return phone;
        }
        else if (no != RoomsErrorCodes.NoRoom) throw new GaveUpException($"back: {no}");
        for (var began = Stopwatch.GetTimestamp(); ; await Task.Delay(500))
        {
            if (await phone.LastAsync() is not { } last || last.Fight != _facts.Fight) throw new GaveUpException("back, and the server knows nothing of the fight");
            if (last.Outcome != RoomOutcome.Running)
            {
                facts.Heard = last.Outcome;
                break;
            }
            if (Stopwatch.GetElapsedTime(began) > Patience) throw new GaveUpException("back, there is no room, and the fight is still running");
        }
        if (no is null) await phone.AskAsync(hub => hub.Leave(Plain));
        return null;
    }

    /// <summary>An app tries again when the network says no.</summary>
    private async Task<Phone> ConnectAsync(BotPlan bot)
    {
        for (var began = Stopwatch.GetTimestamp(); ; await Task.Delay(1_000))
        {
            // Another part of the same dice for each connection.
            var line = bot.Line with { Seed = bot.Line.Seed + (ulong)_connections[bot.Number]++ };
            try
            {
                return _phones[bot.Number] = await Phone.ConnectAsync(world.Address, people[bot.Number], line, world.Rules, _facts.Phones[bot.Number]);
            }
            catch (Exception e) when (e is RpcException or IOException or TimeoutException or HttpRequestException or OperationCanceledException)
            {
                if (Stopwatch.GetElapsedTime(began) > Patience) throw new GaveUpException($"cannot connect: {e.Message}");
            }
        }
    }

    private JoinRoomRequest Join(string code) => new() { RequestId = Guid.NewGuid(), Version = RoomsVersion.Current, ConfigHash = world.Rules.Hash, SimVersion = Sim.SimInfo.Version, Code = code };

    private static RoomRequest Plain => new() { RequestId = Guid.NewGuid() };

    private static void Must(string what, string? refused)
    {
        if (refused is not null) throw new GaveUpException($"{what}: {refused}");
    }

    private sealed class GaveUpException(string why) : Exception(why);
}
