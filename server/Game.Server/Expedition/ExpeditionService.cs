using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Equipment;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Grpc.Core;
using MagicOnion;
using Npgsql;

namespace Game.Server.Expedition;

[AsksNobody("a player alone with their own units, and nothing here costs money", nameof(GetExpedition), nameof(SendHeroes), nameof(OpenChest))]
public sealed class ExpeditionService(NpgsqlDataSource database, ChangeHandler changes, ExpeditionStore store, PlayerBox box, TimeProvider clock)
    : PlayerServiceBase<IExpeditionService>(changes), IExpeditionService
{
    /// <summary>Also the reason in the ledger. Stored: never rename it.</summary>
    private const string Opened = "Expedition.OpenChest";

    public async UnaryResult<ExpeditionInfo> GetExpedition()
    {
        var me = PlayerId;
        return Page(await store.ReadAsync(new(sql =>
        {
            var command = database.CreateCommand(sql);
            command.Parameters.AddWithValue("me", me);
            return command;
        }, Cancel)), clock.GetUtcNow());
    }

    [Switch]
    public async UnaryResult<ExpeditionInfo> SendHeroes(SendHeroesRequest request) => await ChangeAsync("Expedition.SendHeroes", request, async change =>
    {
        var place = store.Places.FirstOrDefault(one => one.Id == request.Place) ?? throw RefusedException.NotFound();
        if (request.UnitIds is not { } ids || ids.Length != place.Heroes || ids.Distinct().Count() != ids.Length) throw RefusedException.BadRequest();
        // Under the lock of the player, and the time is taken now and not when the request came: it may have waited.
        var (there, now) = (await store.ReadAsync(new(change.Command, change.Cancel)), clock.GetUtcNow());
        if (!there.Won.Contains(place.After)) throw Refused(ExpeditionErrorCodes.Locked);
        if (there.At(place.Id) is not null) throw Refused(ExpeditionErrorCodes.Taken);
        var units = await box.UnitsAsync(change, ids); // refuses those of somebody else
        if (there.All.Any(journey => now < journey.BackAt && journey.UnitIds.Intersect(ids).Any())) throw Refused(ExpeditionErrorCodes.HeroAway);
        var left = new Journey(place.Id, now, now.AddMilliseconds(place.AwayMs), ids, [.. units.Select(unit => unit.Unit)], ChestOf(place));
        await ExpeditionStore.SaveAsync(change, left);
        return Page(there with { All = [.. there.All, left] }, now);
    });

    [Switch]
    public async UnaryResult<OpenChestReply> OpenChest(OpenChestRequest request) => await ChangeAsync(Opened, request, async change =>
    {
        var (there, now) = (await store.ReadAsync(new(change.Command, change.Cancel)), clock.GetUtcNow());
        var journey = there.At(request.Place) ?? throw Refused(ExpeditionErrorCodes.NoChest);
        if (now < journey.BackAt) throw Refused(ExpeditionErrorCodes.NotBack);
        await ExpeditionStore.EndAsync(change, journey.Place);
        return new OpenChestReply
        {
            Received = await box.GiveAsync(change, request, Opened, journey.Chest),
            Expedition = Page(there with { All = [.. there.All.Where(one => one != journey)] }, now),
        };
    });

    /// <summary>The places of the config, and behind them those that it no longer has but where somebody still is.</summary>
    private ExpeditionInfo Page(Journeys there, DateTimeOffset now) => new()
    {
        NowMs = now.ToUnixTimeMilliseconds(),
        Places =
        [
            .. store.Places.Select(place => Show(place.Id, there.At(place.Id), place, there.Won.Contains(place.After))),
            .. there.All.Where(journey => store.Places.All(place => place.Id != journey.Place)).Select(journey => Show(journey.Place, journey, null, false)),
        ],
    };

    private static ExpeditionPlaceInfo Show(string id, Journey? journey, ExpeditionPlace? place, bool open) => new()
    {
        Id = id,
        After = place?.After ?? "",
        Open = open,
        Heroes = place?.Heroes ?? 0,
        AwayMs = place?.AwayMs ?? 0,
        Chest = [.. (journey?.Chest ?? ChestOf(place!)).Select(gift => new ItemCount { Item = gift.Id, Count = gift.Count })],
        Journey = journey is null ? null : new()
        {
            LeftAtMs = journey.LeftAt.ToUnixTimeMilliseconds(),
            // Up, so that a phone never counts to zero before the chest can be opened.
            BackAtMs = (journey.BackAt.ToUnixTimeMilliseconds() is var ms && DateTimeOffset.FromUnixTimeMilliseconds(ms) < journey.BackAt) ? ms + 1 : ms,
            UnitIds = journey.UnitIds,
            Units = journey.Units,
        },
    };

    private static IReadOnlyList<Gift> ChestOf(ExpeditionPlace place) => Gift.Of(place.Rewards, () => throw new InvalidOperationException("no chest holds a unit"));

    private static RefusedException Refused(string code) => new(StatusCode.FailedPrecondition, code);
}
