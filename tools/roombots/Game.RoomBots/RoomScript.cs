using System.Diagnostics;
using Game.Contracts;
using Grpc.Core;

namespace Game.RoomBots;

/// <summary>Where the bots play.</summary>
public sealed record World(string Address, Rulebook Rules);

/// <summary>One room from "create" to the last goodbye, as its plan says.</summary>
public sealed class RoomScript(RoomPlan plan, BotRaid raid, Account[] people, World world)
{
    /// <summary>How long a player waits in the lobby and for an answer, before giving up. README.md.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    /// <summary>The time limit of a battle in combat.json, and one minute more.</summary>
    private static readonly TimeSpan LongestFight = TimeSpan.FromMinutes(11);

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
        try
        {
            var phone = await ConnectAsync(bot);
            if (bot.Number == 0) _code.SetResult(await OpenAsync(phone));
            else
            {
                var code = await _code.Task.WaitAsync(_broken.Token);
                Must("join", await phone.AskAsync(hub => hub.Join(Join(code))));
            }
            var units = people[bot.Number].Units;
            Must("choose units", await phone.AskAsync(hub => hub.ChooseUnits(new() { RequestId = Guid.NewGuid(), Units = [.. units[bot.FirstUnit..], .. units[..bot.FirstUnit]] })));
            _seated[bot.Number].SetResult();
            await Task.WhenAll(_seated.Select(one => one.Task)).WaitAsync(_broken.Token);
            if (bot.LeavesLobby)
            {
                Must("leave the lobby", await phone.AskAsync(hub => hub.Leave(Plain)));
                _quit.SetResult();
                return;
            }
            await _quit.Task.WaitAsync(_broken.Token);
            if (await StartAsync(phone, bot) is { } inIt) await FightAsync(inIt, bot);
        }
        catch (OperationCanceledException) when (_broken.IsCancellationRequested)
        {
            // Somebody else has said why.
        }
        catch (Exception e) when (e is GaveUpException or RpcException or IOException or TimeoutException or OperationCanceledException or ObjectDisposedException or HttpRequestException)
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

    private async Task<string> OpenAsync(Phone phone)
    {
        for (var began = Stopwatch.GetTimestamp(); ;)
        {
            var no = await phone.AskAsync(hub => hub.Create(new() { RequestId = Guid.NewGuid(), Version = RoomsVersion.Current, ConfigHash = world.Rules.Hash, Raid = raid.Id, Kind = RoomKind.Code }));
            if (no is null) break;
            if (no != RoomsErrorCodes.ServerFull || Stopwatch.GetElapsedTime(began) > FullPatience) throw new GaveUpException($"create: {no}");
            _facts.Full++;
            await Task.Delay(FullPause);
        }
        if (!await phone.UntilAsync(() => phone.Room is not null, Patience)) throw new GaveUpException("the new room was never shown");
        return phone.Room!.Code;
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
                var no = await phone.AskAsync(hub => hub.SetReady(new() { RequestId = Guid.NewGuid(), Ready = true, Seen = seen }));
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
                if (await AgainAsync(phone, bot, 500) is not { } retry) return;
                phone = retry;
                continue;
            }
            (_facts.Fight, facts.State) = (phone.Fight.Fight, PhoneEnd.There);
            phone.Play(bot.Taps());
            var at = next < bot.Troubles.Length ? bot.Troubles[next].At : bot.LeavesAt ?? int.MaxValue;
            if (!await phone.UntilAsync(() => phone.Result is not null || phone.Dropped is not null || phone.Closed is not null || phone.Tick >= at, LongestFight)) throw new GaveUpException($"no end, the last tick was {phone.Tick}");

            if (phone.Result is { } result)
            {
                facts.Heard = result.Outcome;
                Must("leave the results", await phone.AskAsync(hub => hub.Leave(Plain)));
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
                await LeaveForGoodAsync(phone, facts);
                return;
            }
            if (back is null) return;
            phone = back;
        }
    }

    /// <summary>13.4: no reward, and no way back while the fight goes on.</summary>
    private async Task LeaveForGoodAsync(Phone phone, PhoneFacts facts)
    {
        Must("leave the fight", await phone.AskAsync(hub => hub.Leave(Plain)));
        facts.State = PhoneEnd.Left;
        await Task.Delay(1_000);
        var no = await phone.AskAsync(hub => hub.Join(Join("")));
        if (no is not (RoomsErrorCodes.Left or RoomsErrorCodes.NoRoom)) throw new GaveUpException($"back after leaving on purpose: {no ?? "let in"}");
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
        var phone = await ConnectAsync(bot);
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

    private JoinRoomRequest Join(string code) => new() { RequestId = Guid.NewGuid(), Version = RoomsVersion.Current, ConfigHash = world.Rules.Hash, Code = code };

    private static RoomRequest Plain => new() { RequestId = Guid.NewGuid() };

    private static void Must(string what, string? refused)
    {
        if (refused is not null) throw new GaveUpException($"{what}: {refused}");
    }

    private sealed class GaveUpException(string why) : Exception(why);
}
