using System.Data;
using Game.Config;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Grpc.Core;
using MagicOnion;
using Npgsql;

namespace Game.Server.Box;

public sealed class BoxService(NpgsqlDataSource database, ChangeHandler changes, GameConfig config, BoxRules rules, PlayerBox box)
    : PlayerServiceBase<IBoxService>(changes), IBoxService
{
    private const int MailOnAPage = 50;

    public async UnaryResult<GetBoxReply> GetBox()
    {
        await using var connection = await database.OpenConnectionAsync(Cancel);
        // One view for all the reads, or a unit could be in a team and not in the box.
        await using var view = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, Cancel);
        await using var read = new NpgsqlBatch(connection, view);
        foreach (var sql in (string[])
            [
                Rows.Units + " ORDER BY id",
                Rows.Items + " ORDER BY id",
                "SELECT team, place, unit_id FROM teams WHERE player_id = @me ORDER BY team, place",
                """
                SELECT unit_places_bought, item_places_bought, (SELECT count(*)::integer FROM mail WHERE player_id = @me AND claimed_at IS NULL)
                FROM players WHERE id = @me
                """,
            ])
            read.BatchCommands.Add(new(sql) { Parameters = { new("me", PlayerId) } });

        await using var row = await read.ExecuteReaderAsync(Cancel);
        var units = await ListAsync(row, r => Rows.Unit(r).ToInfo());
        var items = await ListAsync(row, r => Rows.Item(r).ToInfo());
        var places = await ListAsync(row, r => (Team: r.GetInt16(0), Place: r.GetInt16(1), Unit: r.GetInt64(2)));
        var (moreUnits, moreItems, mail) = (await ListAsync(row, r => (r.GetInt32(0), r.GetInt32(1), r.GetInt32(2)))).Single();
        return new()
        {
            Units = units,
            Items = items,
            Teams = [.. places.GroupBy(p => p.Team).Select(team => new TeamInfo
            {
                Number = team.Key,
                Units = [.. Enumerable.Range(1, rules.TeamPlaces).Select(place => team.FirstOrDefault(p => p.Place == place).Unit)],
            })],
            UnitPlaces = rules.UnitPlaces + moreUnits,
            ItemPlaces = rules.ItemPlaces + moreItems,
            MailWaiting = mail,
        };
    }

    public async UnaryResult<GetMailReply> GetMail(GetMailRequest request)
    {
        if (request is null or { Before: < 0 }) throw RefusedException.BadRequest();
        await using var read = database.CreateCommand(
            $"""
            SELECT id, reason, created_at, {MailContents.Column}, facts::text FROM mail
            WHERE player_id = @me AND claimed_at IS NULL AND (@before = 0 OR id < @before) ORDER BY id DESC LIMIT @most
            """);
        read.Parameters.AddWithValue("me", PlayerId);
        read.Parameters.AddWithValue("before", request.Before);
        read.Parameters.AddWithValue("most", MailOnAPage + 1);
        await using var row = await read.ExecuteReaderAsync(Cancel);
        var mail = await ListAsync(row, r => new MailInfo
        {
            Id = r.GetInt64(0),
            Reason = r.GetString(1),
            SentAtMs = new DateTimeOffset(r.GetDateTime(2)).ToUnixTimeMilliseconds(),
            Things = [.. (MailContents.Read(r.IsDBNull(3) ? null : r.GetString(3), config) ?? []).Select(gift => new MailThing
            {
                Kind = gift.Kind switch { GiftKind.Unit => ReceivedAs.Unit, GiftKind.Item => ReceivedAs.Item, _ => ReceivedAs.Goods },
                Id = gift.Id,
                Count = gift.Count,
            })],
            Facts = MailContents.ReadFacts(r.IsDBNull(4) ? null : r.GetString(4)),
        });
        return new() { Mail = [.. mail.Take(MailOnAPage)], More = mail.Length > MailOnAPage };
    }

    public async UnaryResult<ClaimMailReply> ClaimMail(ClaimMailRequest request) =>
        await ChangeAsync("Box.ClaimMail", request, change =>
            request.MailIds is { Length: > 0 and <= ClaimMailRequest.Most } ids && ids.Distinct().Count() == ids.Length
                ? box.ClaimAsync(change, request, ids)
                : throw RefusedException.BadRequest());

    public async UnaryResult<LockReply> LockUnit(LockUnitRequest request) =>
        await ChangeAsync("Box.LockUnit", request, change => LockAsync(change,
            "UPDATE units SET locked = @locked WHERE player_id = @me AND id = @id", request.UnitId, request.Locked));

    public async UnaryResult<LockReply> LockItem(LockItemRequest request) =>
        await ChangeAsync("Box.LockItem", request, change => LockAsync(change,
            "UPDATE equipment SET locked = @locked WHERE player_id = @me AND id = @id", request.ItemId, request.Locked));

    public async UnaryResult<TeamInfo> SaveTeam(SaveTeamRequest request) =>
        await ChangeAsync("Box.SaveTeam", request, async change =>
        {
            if (request.Number < 1 || request.Number > rules.Teams || request.Units is not { } places || places.Length != rules.TeamPlaces) throw RefusedException.BadRequest();
            var team = places.Select((unit, i) => (Unit: unit, Place: (short)(i + 1))).Where(p => p.Unit != 0).ToArray();
            if (team.DistinctBy(p => p.Unit).Count() != team.Length) throw RefusedException.BadRequest();
            var units = await box.UnitsAsync(change, [.. team.Select(p => p.Unit)]);
            if (units.DistinctBy(unit => unit.Unit).Count() != units.Count) throw new RefusedException(StatusCode.FailedPrecondition, BoxErrorCodes.TeamSameUnit);

            await using var clear = change.Command("DELETE FROM teams WHERE player_id = @me AND team = @team");
            clear.Parameters.AddWithValue("team", (short)request.Number);
            await clear.ExecuteNonQueryAsync(change.Cancel);
            await using var save = change.Command(
                "INSERT INTO teams (player_id, team, place, unit_id) SELECT @me, @team, l.place, l.unit FROM unnest(@places, @units) AS l (place, unit)");
            save.Parameters.AddWithValue("team", (short)request.Number);
            save.Parameters.AddWithValue("places", team.Select(p => p.Place).ToArray());
            save.Parameters.AddWithValue("units", team.Select(p => p.Unit).ToArray());
            await save.ExecuteNonQueryAsync(change.Cancel);
            return new TeamInfo { Number = request.Number, Units = places };
        });

    private static async Task<LockReply> LockAsync(Change change, string sql, long id, bool locked)
    {
        await using var update = change.Command(sql);
        update.Parameters.AddWithValue("id", id);
        update.Parameters.AddWithValue("locked", locked);
        return await update.ExecuteNonQueryAsync(change.Cancel) == 1 ? new() { Id = id, Locked = locked } : throw RefusedException.NotFound();
    }

    /// <summary>All rows of this result, and on to the next.</summary>
    private async Task<T[]> ListAsync<T>(NpgsqlDataReader row, Func<NpgsqlDataReader, T> read)
    {
        var list = new List<T>();
        while (await row.ReadAsync(Cancel)) list.Add(read(row));
        await row.NextResultAsync(Cancel);
        return [.. list];
    }
}
