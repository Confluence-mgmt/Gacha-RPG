using System.Buffers.Binary;
using System.Security.Cryptography;
using Game.Config;
using Game.Contracts;
using Game.Server.AutoSettings;
using Game.Server.Battles;
using Game.Server.Configs;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.PlayerNames;
using Game.Server.Privacy;
using Game.Server.Progress;
using Grpc.Core;
using MagicOnion;
using MessagePack;

namespace Game.Server.Arena;

/// <summary>Reads, asks the rules, writes what they say, and answers with the next screen. No rule of the Arena is in here.</summary>
[AsksNobody("nobody here can be found or written to, ArenaNames asks for each opponent before it says who that is, and nothing can be paid for",
    nameof(OpenArena), nameof(SetDefense), nameof(FindOpponents), nameof(StartArena), nameof(GetArenaFight), nameof(FinishArena), nameof(GiveUpArena))]
public sealed class ArenaService(
    ChangeHandler changes, GameConfig config, ServerConfig server, ArenaDoor door, ArenaKeeper keeper, ArenaTeams teams, ArenaRivals rivals, ArenaStore store, ArenaJudge judge,
    BattleStore battles, ReplayRoom room, IMissionReports missions, TimeProvider clock, ArenaNames names, IPlayerUnlocks unlocks, IUnitAuto autos)
    : PlayerServiceBase<IArenaService>(changes), IArenaService
{
    [Switch]
    public async UnaryResult<ArenaReply> OpenArena(OpenArenaRequest request) =>
        await names.AddAsync(PlayerId, await ChangeAsync("Arena.Open", request, async change =>
        {
            _ = door.Enter();
            if (await keeper.HoldAsync(change) is { } held)
            {
                (held, var expired) = await keeper.SettleAsync(change, request, held, held.Now);
                var here = held.Mine with { State = keeper.Book.ComeBack(held.State) };
                await keeper.SaveAsync(change, here, held.Now);
                return new ArenaReply { Now = await InfoAsync(change, here, held.Now), Expired = expired };
            }
            var now = clock.GetUtcNow();
            // Its row asks for the rank of the rules. Whoever passes has it, or had it when the rules asked for less.
            await unlocks.NeedAsync(change, Progress.Feature.Arena);
            var opened = keeper.Book.Open(change.PlayerId, door.Enter().Rules.UnlockRank, now);
            if (opened.Refused is { } reason) throw Refused(ArenaReplies.CodeOf(reason));
            await ArenaStore.AddAsync(change, opened.Change!.After, now);
            return new() { Now = await InfoAsync(change, new(opened.Change.After, [], 0), now) };
        }), Cancel);

    [Switch]
    public async UnaryResult<ArenaReply> SetDefense(SetDefenseRequest request) =>
        await names.AddAsync(PlayerId, await InArenaAsync("Arena.SetDefense", request, async (change, held) =>
        {
            var (team, kindOf) = await TeamAsync(change, request.Units, request.Auto);
            var after = Must(keeper.Book.SetDefense(held.State, request.Units, kindOf)).After;
            var copy = new DefenseCopy(door.Enter().Power.Of(team), team);
            await ArenaStore.SaveCopyAsync(change, after.DefenseCopy, copy, held.Now);
            var mine = held.Mine with { State = after, Power = copy.Power };
            await keeper.SaveAsync(change, mine, held.Now);
            return new ArenaReply { Now = await InfoAsync(change, mine, held.Now) };
        }), Cancel);

    [Switch]
    public async UnaryResult<ArenaReply> FindOpponents(FindOpponentsRequest request) =>
        await names.AddAsync(PlayerId, await InArenaAsync("Arena.FindOpponents", request, async (change, held) =>
        {
            var terms = door.Enter();
            // Asked first with nobody to draw from: the search costs more than all the rest.
            Must(keeper.Book.MakeList(held.State, 1, [], [], held.Now, _ => 0));
            var power = await teams.BestPowerAsync(change, terms);
            var drawn = await rivals.DrawAsync(change, terms.Rules, held.State, power, held.Now);
            var after = Must(keeper.Book.MakeList(
                held.State, power, drawn, terms.House.Select(team => new HouseTeam(team.Id, terms.Power.Of(team.Units))), held.Now, RandomNumberGenerator.GetInt32)).After;
            var offers = await ArenaStore.SaveOffersAsync(change, after.Offers, id => [.. terms.House.First(team => team.Id == id).Units.Select(unit => unit.Unit)]);
            var mine = held.Mine with { State = after, Offers = offers };
            await keeper.SaveAsync(change, mine, held.Now);
            return new ArenaReply { Now = await InfoAsync(change, mine, held.Now) };
        }), Cancel);

    [Switch]
    public async UnaryResult<ArenaFightInfo> StartArena(StartArenaRequest request) =>
        await names.AddAsync(PlayerId, await InArenaAsync("Arena.Start", request, async (change, held) =>
        {
            var terms = door.Enter();
            SimDoor.Check(request.SimVersion);
            if (request.ConfigHash != server.LiveHash.ToString()) throw Refused(BattleErrorCodes.OtherConfig);
            // What the screen said comes before what is wrong with the line: the start before took the whole list away.
            if (keeper.Book.WhyNoStart(held.State, held.Now) is { } always) throw Refused(ArenaReplies.CodeOf(always));
            if (held.Mine.Offers.FirstOrDefault(row => row.Id == request.OpponentId) is not { } chosen) throw Refused(ArenaErrorCodes.NotOffered);
            var against = chosen.Offer.Against;
            var (mine, kindOf) = await TeamAsync(change, request.Units, request.Auto);
            // Only looked at, so without a lock: what is fixed here are the ratings of this moment.
            var rival = against.Player is { } player ? await ArenaStore.LoadRivalAsync(change, player) : null;
            var token = Guid.NewGuid();
            var after = Must(keeper.Book.Start(held.State, token, against, rival, request.Units, kindOf, held.Now)).After;
            if (against.Player is { } other && !await rivals.MayMeetAsync(change, other)) throw Refused(ArenaErrorCodes.OpponentGone);
            var theirs = against.Player is { } owner
                ? (await ArenaStore.CopyAsync(change, owner, chosen.Offer.Copy!.Value))?.Team
                : terms.House.FirstOrDefault(team => team.Id == against.House)?.Units;
            // The account can have been deleted a moment ago, and a newer config can have lost a house team, or a unit of an old copy, or allow less in its auto rules.
            if (theirs is null || !theirs.All(IsKnown)) throw Refused(ArenaErrorCodes.OpponentGone);
            var shown = ArenaFight.Shown(config, theirs);

            var seed = BinaryPrimitives.ReadUInt64LittleEndian(RandomNumberGenerator.GetBytes(sizeof(ulong)));
            var beginning = ArenaFight.Begin(config, mine, shown, terms.DamageBp, terms.HealingBp, seed);
            _ = beginning.Create(); // what the sim cannot play fails here, and the change with it
            var line = ArenaReplies.Line(chosen);
            var saved = new SavedFight(
                change.PlayerId, token, server.LiveHash, terms.DamageBp, terms.HealingBp, seed, beginning.Fingerprint, mine, shown,
                new() { House = line.House, Power = line.Power, Rating = after.Fight!.AgainstRating, TooWeak = line.TooWeak, Units = line.Units }, after.Fight.Deadline, Ended: false);
            await ArenaStore.SaveOffersAsync(change, [], _ => []);
            await ArenaStore.BeginFightAsync(change, after.Fight, saved, held.Now);
            var row = held.Mine with { State = after, Offers = [] };
            await keeper.SaveAsync(change, row, held.Now);
            var info = ArenaReplies.Fight(saved, held.Now);
            info.Now = await InfoAsync(change, row, held.Now);
            return info;
        }), Cancel);

    public async UnaryResult<GetArenaFightReply> GetArenaFight()
    {
        _ = door.Enter();
        return new() { Fight = await store.FindFightAsync(PlayerId, null, Cancel) is { } open ? await names.AddAsync(PlayerId, ArenaReplies.Fight(open, clock.GetUtcNow()), Cancel) : null };
    }

    [Switch(StaysOpen = "a fight that has begun counts, with its rating and its reward")]
    public async UnaryResult<ArenaFightReply> FinishArena(FinishArenaRequest request)
    {
        judge.CheckShape(request);
        _ = door.Enter();
        // The replay comes before the change: it would keep the locks of two players and a connection of the database.
        using var place = await room.ForPlayerAsync(PlayerId, Cancel);
        var fight = await store.FindFightAsync(PlayerId, request.Token, Cancel) ?? throw RefusedException.NotFound();
        string? verdict = null;
        // An id that is known gets its first answer or a refusal from the handler below, and costs no replay. Nor does a fight whose time is over.
        if (!fight.Ended && clock.GetUtcNow() < fight.Deadline && !await battles.IsKnownAsync(PlayerId, request.RequestId, Cancel))
            verdict = await judge.JudgeAsync(fight, request, Cancel);
        return await names.AddAsync(PlayerId, await InArenaAsync("Arena.Finish", request, async (change, held) => await EndAsync(change, request, held, request.Token, verdict)), Cancel);
    }

    [Switch(StaysOpen = "whoever has begun a fight can always end it")]
    public async UnaryResult<ArenaFightReply> GiveUpArena(GiveUpArenaRequest request) =>
        await names.AddAsync(PlayerId, await InArenaAsync("Arena.GiveUp", request, async (change, held) => await EndAsync(change, request, held, request.Token, FightEnds.GivenUp)), Cancel);

    /// <param name="verdict">One of <see cref="FightEnds"/>. Null: nobody looked, because the fight had ended or its time was over.</param>
    private async Task<ArenaFightReply> EndAsync(Change change, IChangeRequest request, Held held, Guid token, string? verdict)
    {
        // The server was updated in the middle: no way to end it but a win is the player's doing.
        if (held.State.Fight is { IsOfAnotherSim: true } cut && cut.Id == token && (verdict != FightEnds.Won || held.Now >= cut.Deadline)) verdict = FightEnds.NotCounted;
        if (verdict == FightEnds.NotCounted)
        {
            var back = await keeper.TakeBackAsync(change, request, held, Must(keeper.Book.TakeBack(held.State, token, held.Now)), held.Now);
            return new() { Result = ArenaResult.NotCounted, Now = await InfoAsync(change, back.Mine, held.Now) };
        }
        var end = Must(keeper.Book.Finish(held.State, token, verdict == FightEnds.Won, held.Rival, held.Now));
        if (end.Outcome == FightOutcome.TooLate) verdict = FightEnds.TooLate;
        var (now, received) = await keeper.EndAsync(change, request, held, end, verdict ?? throw new InvalidOperationException($"Nobody looked at the fight {token}"), held.Now);
        if (verdict is FightEnds.Won or FightEnds.Lost) await missions.ReportAsync(change, MissionKinds.ArenaPlayed);
        return new()
        {
            Result = verdict switch
            {
                FightEnds.Won => ArenaResult.Won,
                FightEnds.TooLate => ArenaResult.TooLate,
                FightEnds.Differs or FightEnds.TooManyReplays => ArenaResult.Differs,
                _ => ArenaResult.Lost,
            },
            RatingMoved = end.RatingMoved,
            Received = received,
            Now = await InfoAsync(change, now.Mine, held.Now),
        };
    }

    /// <summary>A change of somebody who has opened the Arena. Every refusal in it brings the screen as it is.</summary>
    private Task<TAnswer> InArenaAsync<TRequest, TAnswer>(string call, TRequest request, Func<Change, Held, Task<TAnswer>> step) where TRequest : IChangeRequest =>
        ChangeAsync(call, request, async change =>
        {
            _ = door.Enter();
            var held = await keeper.HoldAsync(change) ?? throw Refused(ArenaErrorCodes.NotOpened);
            try
            {
                return await step(change, held);
            }
            catch (RefusedException)
            {
                // Nothing was written before a refusal, so this is still true.
                var more = new ArenaRefused { Now = await InfoAsync(change, held.Mine, held.Now) };
                await names.AddAsync(change.Command, change.PlayerId, more.Now, null, change.Cancel); // a refusal is not stored
                Context.CallContext.ResponseTrailers.Add(ArenaRefused.Trailer, MessagePackSerializer.Serialize(more, Wire.Options));
                throw;
            }
        });

    /// <summary>First what costs nothing, then the units.</summary>
    private async Task<(BattleUnit[] Team, Func<long, string?> KindOf)> TeamAsync(Change change, long[]? units, BattleAuto?[]? auto)
    {
        if (units is not { Length: > 0 } || units.Length > door.Enter().Rules.TeamSize) throw Refused(ArenaErrorCodes.BadTeam);
        var each = auto is { Length: > 0 } ? auto : await autos.OfAsync(change, units);
        if (each.Length != units.Length || !Array.TrueForAll(each, one => Fighters.Allows(config, one))) throw Refused(BattleErrorCodes.BadAuto);
        return await teams.MakeAsync(change, units, each);
    }

    private bool IsKnown(BattleUnit unit) =>
        Fighters.Allows(config, unit.Auto) && config.Tables.UnitTable.TryFindById(unit.Unit, out var known) && known.Slots.Count == unit.Items.Length
        && unit.Items.All(item => item is null || config.Tables.EquipmentTable.TryFindById(item, out _));

    private async Task<ArenaInfo> InfoAsync(Change change, ArenaRow row, DateTimeOffset now) =>
        ArenaReplies.Info(door.Enter(), keeper.Book, row, await ArenaStore.LastPaidAsync(change), now);

    private static T Must<T>(ArenaAnswer<T> answer) where T : class => answer.Change ?? throw Refused(ArenaReplies.CodeOf(answer.Refused!.Value));

    private static RefusedException Refused(string code) => code == ErrorCodes.NotFound ? RefusedException.NotFound() : new(StatusCode.FailedPrecondition, code);
}
