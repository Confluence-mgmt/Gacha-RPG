using System.Data;
using Game.Config;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Equipment;
using Game.Server.Growth;
using Game.Server.Hosting;
using Game.Server.Wallet;
using Grpc.Core;
using Npgsql;

namespace Game.Server.Box;

/// <summary>
/// The one way to give a player anything, and to use up or change units and equipment, always inside a change. Every coming
/// and going is noted in box_history in the same statement. After any error in here the whole change is undone, also when the
/// caller catches it. How to use it: README.md in this folder.
/// </summary>
public sealed class PlayerBox(GameConfig config, BoxRules rules, PlayerWallet wallet)
{
    /// <summary>Units and pieces of equipment in one call, so that no slip fills the database. A limit of the machine, not of the game.</summary>
    public const int MostThings = 1_000;

    // What is written down of a thing. Not where it is worn, nor its lock: those change all the time and make it no other thing.
    private const string UnitState = "to_jsonb(u) - '{player_id,id,unit,locked}'::text[]";
    private const string ItemState = "to_jsonb(e) - '{player_id,id,item,locked,worn_by,worn_slot}'::text[]";

    private const string Note = "INSERT INTO box_history (player_id, event, thing_id, kind, state, reason, request_id, mail_id)";

    /// <summary>
    /// Gives a list of anything: goods, units and equipment. What does not fit into the box goes to the mail. A duplicate of a
    /// unit that has all its breaks becomes tokens.
    /// </summary>
    /// <param name="request">The one that came in. Its id is noted.</param>
    /// <param name="reason">A fixed name, best the name of the call. The app shows a text for it in the mailbox.</param>
    /// <param name="gifts">May be empty: some fights drop nothing.</param>
    /// <returns>One line for each thing, in the order of the list. Put it into the reply.</returns>
    public Task<Received> GiveAsync(Change change, IChangeRequest request, string reason, IReadOnlyCollection<Gift> gifts) =>
        change.MustSucceedAsync(async () =>
        {
            Check(gifts);
            return await StoreAsync(change, request, reason, null, (await PlacingAsync(change)).Give(gifts));
        });

    /// <summary>Takes the price, or refuses with "wallet_not_enough", then gives. What is given cannot help to pay.</summary>
    /// <param name="costs">An empty list is refused, as in the wallet. Something free costs zero.</param>
    public Task<Received> ExchangeAsync(
        Change change, IChangeRequest request, string reason, IReadOnlyCollection<Amount> costs, IReadOnlyCollection<Gift> gifts) =>
        change.MustSucceedAsync(async () =>
        {
            Check(gifts);
            return await StoreAsync(change, request, reason, costs, (await PlacingAsync(change)).Give(gifts));
        });

    /// <summary>Puts everything into the mailbox, also what would fit into the box, and goods too: a present, or something made good.</summary>
    /// <param name="gifts">At least one that is more than zero.</param>
    /// <param name="facts">Numbers for the text that the app has for this reason. Null: there are none in it.</param>
    public Task<Received> MailAsync(Change change, IChangeRequest request, string reason, IReadOnlyCollection<Gift> gifts, IReadOnlyCollection<MailFact>? facts = null) =>
        change.MustSucceedAsync(async () =>
        {
            Check(gifts);
            if (gifts.All(gift => gift.Count == 0)) throw new ArgumentException("There is nothing in this mail", nameof(gifts));
            var none = new Placing(config, rules, 0, 0, new Dictionary<string, Grown>());
            return await StoreAsync(change, request, reason, null, [.. none.Give(gifts).Select(p => p.As == ReceivedAs.Goods ? p with { As = ReceivedAs.GoodsInMail } : p)], facts);
        });

    /// <summary>
    /// Units and equipment are gone afterwards. All of it, or a refusal that says why: "not_found" for what is not there or not
    /// of this player, or a code of BoxErrorCodes when something is locked, worn, wears something or is in a team.
    /// </summary>
    /// <param name="things">At least one, each once.</param>
    public Task UseUpAsync(Change change, IChangeRequest request, string reason, IReadOnlyCollection<Thing> things) =>
        change.MustSucceedAsync(async () =>
        {
            if (things.Count == 0) throw new ArgumentException("There is nothing to use up", nameof(things));
            // Such a list comes from the phone, and counted twice it would pay for two things.
            if (things.Count > MostThings || things.Distinct().Count() != things.Count) throw RefusedException.BadRequest();
            long[] units = [.. things.Where(t => t.IsUnit).Select(t => t.Id)], items = [.. things.Where(t => !t.IsUnit).Select(t => t.Id)];

            foreach (var unit in await UnitsAsync(change, units))
                if ((unit.Locked ? BoxErrorCodes.UnitLocked : unit.InTeam ? BoxErrorCodes.UnitInTeam : unit.Equipped ? BoxErrorCodes.UnitEquipped : null) is { } why)
                    throw Refused(why);
            foreach (var item in await ItemsAsync(change, items))
                if ((item.Locked ? BoxErrorCodes.ItemLocked : item.Worn is not null ? BoxErrorCodes.ItemWorn : null) is { } why)
                    throw Refused(why);

            // Again in the statements, and by the keys of the tables, for whoever changes the lines above.
            await WriteAsync(change, request, reason, units,
                $"WITH u AS (DELETE FROM units WHERE player_id = @me AND id = ANY(@ids) AND NOT locked RETURNING *) {Note} SELECT @me, 'used', id, unit, {UnitState}, @reason, @request, NULL FROM u");
            await WriteAsync(change, request, reason, items,
                $"WITH e AS (DELETE FROM equipment WHERE player_id = @me AND id = ANY(@ids) AND NOT locked AND worn_by IS NULL RETURNING *) {Note} SELECT @me, 'used', id, item, {ItemState}, @reason, @request, NULL FROM e");
            return true;
        });

    /// <summary>In the order asked for. "not_found" if one is not there or not of this player.</summary>
    public async Task<IReadOnlyList<BoxUnit>> UnitsAsync(Change change, IReadOnlyCollection<long> ids)
    {
        if (ids.Count == 0) return [];
        await using var read = change.Command(Rows.Units + " AND id = ANY(@ids)");
        read.Parameters.AddWithValue("ids", ids.ToArray());
        await using var row = await read.ExecuteReaderAsync(change.Cancel);
        var units = new Dictionary<long, BoxUnit>();
        while (await row.ReadAsync(change.Cancel)) units.Add(row.GetInt64(0), Rows.Unit(row));
        return [.. ids.Select(id => units.GetValueOrDefault(id) ?? throw RefusedException.NotFound())];
    }

    /// <summary>In the order asked for. "not_found" if one is not there or not of this player.</summary>
    public async Task<IReadOnlyList<OwnedItem>> ItemsAsync(Change change, IReadOnlyCollection<long> ids)
    {
        if (ids.Count == 0) return [];
        var items = (await ReadItemsAsync(change, [.. ids])).ToDictionary(item => item.Id);
        return [.. ids.Select(id => items.GetValueOrDefault(id) ?? throw RefusedException.NotFound())];
    }

    /// <summary>All equipment of the player, as ItemWorkshop.Equip wants it.</summary>
    public Task<IReadOnlyList<OwnedItem>> AllItemsAsync(Change change) => ReadItemsAsync(change, null);

    /// <summary>
    /// How much the player has of something counted, as the rules of growth and equipment ask for it: "held". Crystals are paid
    /// and free ones together. It is read once: ask again after anything was paid or given in this change.
    /// </summary>
    public async Task<Func<string, long>> HeldAsync(Change change)
    {
        var held = await ReadHeldAsync(change);
        return item => held.GetValueOrDefault(item);
    }

    /// <summary>What a unit has grown to. Work it out from what UnitsAsync gave in this same change.</summary>
    public Task SaveAsync(Change change, IChangeRequest request, string reason, long unit, GrowthState state) =>
        change.MustSucceedAsync(() => WriteAsync(change, request, reason, [unit],
            $"""
            WITH u AS (UPDATE units SET tier = @tier, level = @level, xp = @xp, breaks = @breaks, luck = @luck, boost_hp = @hp, boost_atk = @atk, boost_def = @def
                WHERE player_id = @me AND id = ANY(@ids) RETURNING *)
            {Note} SELECT @me, 'changed', id, unit, {UnitState}, @reason, @request, NULL FROM u
            """,
            ("tier", (short)state.Tier), ("level", state.Level), ("xp", state.Xp), ("breaks", state.Breaks), ("luck", state.Luck),
            ("hp", state.Boosts.Hp), ("atk", state.Boosts.Atk), ("def", state.Boosts.Def)));

    /// <summary>The same for a piece of equipment.</summary>
    public Task SaveAsync(Change change, IChangeRequest request, string reason, long item, ItemState state) =>
        change.MustSucceedAsync(() => WriteAsync(change, request, reason, [item],
            $"""
            WITH e AS (UPDATE equipment SET level = @level, breaks = @breaks WHERE player_id = @me AND id = ANY(@ids) RETURNING *)
            {Note} SELECT @me, 'changed', id, item, {ItemState}, @reason, @request, NULL FROM e
            """,
            ("level", state.Level), ("breaks", state.Breaks)));

    /// <summary>
    /// What ItemWorkshop.Equip and TakeOff worked out. Refused with "box_slot_taken" when a slot is still taken afterwards by an
    /// item that is not in the list: the player would not learn that it was taken off.
    /// </summary>
    public Task WearAsync(Change change, WearChange moves) => change.MustSucceedAsync(async () =>
    {
        // Everything off first, so that two items can change places.
        await using var off = change.Command("UPDATE equipment SET worn_by = NULL, worn_slot = NULL WHERE player_id = @me AND id = ANY(@ids)");
        off.Parameters.AddWithValue("ids", moves.Moves.Select(m => m.Item).ToArray());
        if (await off.ExecuteNonQueryAsync(change.Cancel) != moves.Moves.Count) throw RefusedException.NotFound();

        var on = moves.Moves.Where(m => m.To is not null).ToArray();
        await UnitsAsync(change, [.. on.Select(m => m.To!.Unit)]);
        if (on.DistinctBy(m => m.To).Count() != on.Length) throw Refused(BoxErrorCodes.SlotTaken);
        await using (var taken = change.Command(
            """
            SELECT count(*) FROM equipment e JOIN unnest(@units, @slots) AS line (unit, slot) ON (e.worn_by, e.worn_slot) = (line.unit, line.slot)
            WHERE e.player_id = @me
            """))
        {
            taken.Parameters.AddWithValue("units", on.Select(m => m.To!.Unit).ToArray());
            taken.Parameters.AddWithValue("slots", on.Select(m => m.To!.Slot).ToArray());
            if ((long)(await taken.ExecuteScalarAsync(change.Cancel))! > 0) throw Refused(BoxErrorCodes.SlotTaken);
        }
        await using var wear = change.Command(
            """
            UPDATE equipment SET worn_by = line.unit, worn_slot = line.slot FROM unnest(@ids, @units, @slots) AS line (id, unit, slot)
            WHERE player_id = @me AND equipment.id = line.id
            """);
        wear.Parameters.AddWithValue("ids", on.Select(m => m.Item).ToArray());
        wear.Parameters.AddWithValue("units", on.Select(m => m.To!.Unit).ToArray());
        wear.Parameters.AddWithValue("slots", on.Select(m => m.To!.Slot).ToArray());
        await wear.ExecuteNonQueryAsync(change.Cancel);
        return true;
    });

    /// <summary>Only for the call ClaimMail.</summary>
    internal Task<ClaimMailReply> ClaimAsync(Change change, IChangeRequest request, IReadOnlyList<long> ids) => change.MustSucceedAsync(async () =>
    {
        var mail = await ReadMailAsync(change, ids);
        var placing = await PlacingAsync(change, await ReadHeldAsync(change));
        var (placed, claimed, left) = (new List<Placed>(), new List<long>(), new List<MailLeft>());
        foreach (var id in ids)
        {
            if (!mail.TryGetValue(id, out var found)) throw RefusedException.NotFound();
            if (found.Claimed) Leave(BoxErrorCodes.MailClaimed);
            else if (MailContents.Read(found.Contents, config) is not { } gifts) Leave(BoxErrorCodes.MailBroken);
            else if (placing.Claim(gifts, id) is not { } fits) Leave(BoxErrorCodes.Full);
            else
            {
                placed.AddRange(fits);
                claimed.Add(id);
            }

            void Leave(string why) => left.Add(new() { MailId = id, Why = why });
        }

        await using var claim = change.Command(
            "UPDATE mail SET claimed_at = now(), claimed_request = @request WHERE player_id = @me AND id = ANY(@ids) AND claimed_at IS NULL");
        claim.Parameters.AddWithValue("request", request.RequestId);
        claim.Parameters.AddWithValue("ids", claimed.ToArray());
        if (await claim.ExecuteNonQueryAsync(change.Cancel) != claimed.Count) throw Vanished();
        return new ClaimMailReply { Received = await StoreAsync(change, request, "Box.ClaimMail", null, placed), Left = [.. left] };
    });

    private static RefusedException Refused(string code) => new(StatusCode.FailedPrecondition, code);

    private static InvalidOperationException Vanished() => new("Something that was just read under the player's lock is gone");

    private void Check(IReadOnlyCollection<Gift> gifts)
    {
        if (gifts.Select(gift => gift.Problem(config)).FirstOrDefault(problem => problem is not null) is { } problem)
            throw new ArgumentException($"Cannot give this: {problem}", nameof(gifts));
        var things = gifts.Sum(gift => gift.Things);
        if (things > MostThings || gifts.Count > MostThings) throw new ArgumentException($"{Math.Max(things, gifts.Count)} things at once", nameof(gifts));
    }

    /// <summary>Which of these units would become tokens if they came now, and how many. It only looks.</summary>
    /// <param name="command">Makes a command for the connection in use. @me is the player.</param>
    public async Task<IReadOnlyList<(string Unit, int Tokens)>> TokensForAsync(Func<string, NpgsqlCommand> command, IReadOnlyCollection<string> units, CancellationToken cancel) =>
        units.Count == 0 ? [] : [.. (await PlacingAsync(command, cancel)).Give(units.Select(unit => Gift.Unit(unit, 1))).Where(one => one.As == ReceivedAs.UnitAsTokens).Select(one => (one.Gift.Id, one.Tokens))];

    /// <summary>The caller holds the player's lock, so nobody else can take the last place meanwhile.</summary>
    private Task<Placing> PlacingAsync(Change change, IReadOnlyDictionary<string, long>? held = null) => PlacingAsync(change.Command, change.Cancel, held);

    private async Task<Placing> PlacingAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel, IReadOnlyDictionary<string, long>? held = null)
    {
        await using var read = command(
            """
            SELECT unit, count(*)::integer, max(breaks), max(tier) FROM units WHERE player_id = @me GROUP BY unit
            UNION ALL SELECT NULL, count(*)::integer, 0, 0 FROM equipment WHERE player_id = @me
            UNION ALL SELECT '', unit_places_bought, item_places_bought, 0 FROM players WHERE id = @me
            """);
        await using var row = await read.ExecuteReaderAsync(cancel);
        var (unitsFree, itemsFree, grown) = (rules.UnitPlaces, rules.ItemPlaces, new Dictionary<string, Grown>(StringComparer.Ordinal));
        while (await row.ReadAsync(cancel))
        {
            if (row.IsDBNull(0)) itemsFree -= row.GetInt32(1);
            else if (row.GetString(0).Length == 0)
            {
                unitsFree += row.GetInt32(1);
                itemsFree += row.GetInt32(2);
            }
            else
            {
                unitsFree -= row.GetInt32(1);
                grown.Add(row.GetString(0), new(row.GetInt32(2), (UnitTier)row.GetInt32(3)));
            }
        }
        return new(config, rules, unitsFree, itemsFree, grown, held);
    }

    /// <summary>How much there is of all goods, by the names that gifts and costs use.</summary>
    private static async Task<Dictionary<string, long>> ReadHeldAsync(Change change)
    {
        await using var read = change.Command("SELECT item, amount FROM wallet WHERE player_id = @me");
        var held = await PlayerWallet.ReadAsync(read, change.Cancel);
        var (paid, free) = (held.GetValueOrDefault(WalletItems.CrystalsPaid), held.GetValueOrDefault(WalletItems.CrystalsFree));
        held[WalletItems.Crystals] = paid > long.MaxValue - free ? long.MaxValue : paid + free;
        return held;
    }

    /// <summary>Writes down everything that was placed, and answers with a line for each.</summary>
    /// <param name="costs">Null: there is no price.</param>
    private async Task<Received> StoreAsync(Change change, IChangeRequest request, string reason, IReadOnlyCollection<Amount>? costs, List<Placed> placed, IReadOnlyCollection<MailFact>? facts = null)
    {
        Amount[] goods = [.. Placing.Amounts(rules, placed)];
        var balances = costs is null
            ? await wallet.GiveAsync(change, request, reason, goods)
            : await wallet.ExchangeAsync(change, request, reason, costs, goods);

        var units = new Queue<long>(await AddUnitsAsync(change, request, reason, placed.FindAll(p => p.As == ReceivedAs.Unit)));
        var items = new Queue<long>(await AddItemsAsync(change, request, reason, placed.FindAll(p => p.As == ReceivedAs.Item)));
        var mail = new Queue<long>(await AddMailAsync(change, request, reason, placed.FindAll(p => InMail(p.As)), facts));
        await NoteTokensAsync(change, request, reason, placed.FindAll(p => p.As == ReceivedAs.UnitAsTokens));
        return new() { Balances = balances, Lines = [.. placed.Select(Line)] };

        ReceivedLine Line(Placed p) => new()
        {
            As = p.As,
            Id = p.Gift.Id,
            Count = p.As == ReceivedAs.UnitAsTokens ? p.Tokens : p.Gift.Count,
            Unit = p.As == ReceivedAs.Unit ? new BoxUnit(units.Dequeue(), p.Gift.Id, new(StartOf(p.Gift), 1, 0, 0, p.Gift.Luck, new(0, 0, 0))).ToInfo() : null,
            Item = p.As == ReceivedAs.Item ? new OwnedItem(items.Dequeue(), p.Gift.Id, new(p.Gift.Level, p.Gift.Breaks)).ToInfo() : null,
            MailId = InMail(p.As) ? mail.Dequeue() : 0,
        };
    }

    private static bool InMail(ReceivedAs way) => way is ReceivedAs.UnitInMail or ReceivedAs.ItemInMail or ReceivedAs.GoodsInMail;

    /// <summary>A new unit is what its stars say. The tier in the config is how far it can go, so an Ascended one also starts with 5 stars.</summary>
    private UnitTier StartOf(Gift unit) => config.Tables.UnitTable.FindById(unit.Id).Stars switch
    {
        3 => UnitTier.Star3,
        4 => UnitTier.Star4,
        5 => UnitTier.Star5,
        var stars => throw new InvalidOperationException($"{unit.Id}: a new unit with {stars} stars"),
    };

    private async Task<List<long>> AddUnitsAsync(Change change, IChangeRequest request, string reason, List<Placed> placed)
    {
        if (placed.Count == 0) return [];
        await using var add = Command(change, request, reason,
            $"""
            WITH line AS MATERIALIZED (SELECT nextval('box_id') AS id, l.* FROM unnest(@kinds, @tiers, @luck, @mail) WITH ORDINALITY AS l (kind, tier, luck, mail, place)),
            u AS (INSERT INTO units (player_id, id, unit, tier, luck) SELECT @me, id, kind, tier, luck FROM line RETURNING *),
            noted AS ({Note} SELECT @me, 'given', u.id, u.unit, {UnitState}, @reason, @request, line.mail FROM u JOIN line ON line.id = u.id)
            SELECT id FROM line ORDER BY place
            """,
            ("kinds", Kinds(placed)), ("tiers", placed.Select(p => (short)StartOf(p.Gift)).ToArray()),
            ("luck", placed.Select(p => p.Gift.Luck).ToArray()), ("mail", placed.Select(p => p.FromMail).ToArray()));
        return await ReadIdsAsync(add, change.Cancel);
    }

    private static async Task<List<long>> AddItemsAsync(Change change, IChangeRequest request, string reason, List<Placed> placed)
    {
        if (placed.Count == 0) return [];
        await using var add = Command(change, request, reason,
            $"""
            WITH line AS MATERIALIZED (SELECT nextval('box_id') AS id, l.* FROM unnest(@kinds, @levels, @breaks, @mail) WITH ORDINALITY AS l (kind, level, breaks, mail, place)),
            e AS (INSERT INTO equipment (player_id, id, item, level, breaks) SELECT @me, id, kind, level, breaks FROM line RETURNING *),
            noted AS ({Note} SELECT @me, 'given', e.id, e.item, {ItemState}, @reason, @request, line.mail FROM e JOIN line ON line.id = e.id)
            SELECT id FROM line ORDER BY place
            """,
            ("kinds", Kinds(placed)), ("levels", placed.Select(p => p.Gift.Level).ToArray()),
            ("breaks", placed.Select(p => p.Gift.Breaks).ToArray()), ("mail", placed.Select(p => p.FromMail).ToArray()));
        return await ReadIdsAsync(add, change.Cancel);
    }

    /// <returns>For each thing the mail that it is in.</returns>
    private async Task<List<long>> AddMailAsync(Change change, IChangeRequest request, string reason, List<Placed> placed, IReadOnlyCollection<MailFact>? facts)
    {
        if (placed.Count == 0) return [];
        var mails = placed.Chunk(rules.ThingsInMail).ToArray();
        await using var send = Command(change, request, reason,
            """
            WITH line AS MATERIALIZED (SELECT nextval('box_id') AS id, l.* FROM unnest(@contents) WITH ORDINALITY AS l (contents, place)),
            sent AS (INSERT INTO mail (player_id, id, contents, facts, reason, request_id) SELECT @me, id, contents::jsonb, nullif(@facts, '')::jsonb, @reason, @request FROM line)
            SELECT id FROM line ORDER BY place
            """,
            ("contents", mails.Select(things => MailContents.Write(things.Select(p => p.Gift))).ToArray()), ("facts", facts == null ? "" : MailContents.WriteFacts(facts)));
        return [.. (await ReadIdsAsync(send, change.Cancel)).Zip(mails).SelectMany(sent => sent.Second.Select(_ => sent.First))];
    }

    /// <summary>The unit itself is never there. Without this line only the tokens would show that it came.</summary>
    private static async Task NoteTokensAsync(Change change, IChangeRequest request, string reason, List<Placed> placed)
    {
        if (placed.Count == 0) return;
        await using var note = Command(change, request, reason,
            $$"""
            {{Note}} SELECT @me, 'tokens', NULL, kind, jsonb_build_object('luck', luck, 'tokens', tokens), @reason, @request, mail
            FROM unnest(@kinds, @luck, @tokens, @mail) AS l (kind, luck, tokens, mail)
            """,
            ("kinds", Kinds(placed)), ("luck", placed.Select(p => p.Gift.Luck).ToArray()),
            ("tokens", placed.Select(p => p.Tokens).ToArray()), ("mail", placed.Select(p => p.FromMail).ToArray()));
        await note.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <summary>For statements that change all of these things and note each.</summary>
    private static async Task<bool> WriteAsync(
        Change change, IChangeRequest request, string reason, long[] ids, string sql, params (string Name, object Value)[] values)
    {
        if (ids.Length == 0) return true;
        await using var write = Command(change, request, reason, sql, [("ids", ids), .. values]);
        if (await write.ExecuteNonQueryAsync(change.Cancel) != ids.Length) throw RefusedException.NotFound();
        return true;
    }

    private static NpgsqlCommand Command(Change change, IChangeRequest request, string reason, string sql, params (string Name, object Value)[] values)
    {
        var command = change.Command(sql);
        command.Parameters.AddWithValue("reason", reason);
        command.Parameters.AddWithValue("request", request.RequestId);
        foreach (var (name, value) in values) command.Parameters.AddWithValue(name, value);
        return command;
    }

    private static string[] Kinds(List<Placed> placed) => [.. placed.Select(p => p.Gift.Id)];

    private static async Task<List<long>> ReadIdsAsync(NpgsqlCommand command, CancellationToken cancel)
    {
        var ids = new List<long>();
        await using var row = await command.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel)) ids.Add(row.GetInt64(0));
        return ids;
    }

    private static async Task<IReadOnlyList<OwnedItem>> ReadItemsAsync(Change change, long[]? ids)
    {
        await using var read = change.Command(Rows.Items + (ids is null ? " ORDER BY id" : " AND id = ANY(@ids)"));
        if (ids is not null) read.Parameters.AddWithValue("ids", ids);
        await using var row = await read.ExecuteReaderAsync(change.Cancel);
        var items = new List<OwnedItem>();
        while (await row.ReadAsync(change.Cancel)) items.Add(Rows.Item(row));
        return items;
    }

    private static async Task<Dictionary<long, (string? Contents, bool Claimed)>> ReadMailAsync(Change change, IReadOnlyList<long> ids)
    {
        await using var read = change.Command($"SELECT id, {MailContents.Column}, claimed_at IS NOT NULL FROM mail WHERE player_id = @me AND id = ANY(@ids)");
        read.Parameters.AddWithValue("ids", ids.ToArray());
        await using var row = await read.ExecuteReaderAsync(change.Cancel);
        var mail = new Dictionary<long, (string?, bool)>();
        while (await row.ReadAsync(change.Cancel)) mail.Add(row.GetInt64(0), (row.IsDBNull(1) ? null : row.GetString(1), row.GetBoolean(2)));
        return mail;
    }
}
