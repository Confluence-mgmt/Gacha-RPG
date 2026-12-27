using System.Data;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Social;
using MagicOnion;
using Npgsql;

namespace Game.Server.PlayerNames;

[AsksNobody("everybody may see the own name, and why there is none", nameof(GetMyName))]
public sealed class PlayerNameService(NpgsqlDataSource database, ChangeHandler changes, NameTermsNow terms, NameBook names, PlayerAccess access, AccessTable table, PlayersWho players, TimeProvider clock)
    : PlayerServiceBase<IPlayerNameService>(changes), IPlayerNameService
{
    public async UnaryResult<MyNameReply> GetMyName()
    {
        await using var connection = await database.OpenConnectionAsync(Cancel);
        await using var view = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, Cancel);
        var me = PlayerId;
        return await ReplyAsync(sql => new(sql, connection, view), me, Cancel);
    }

    [Asks(Feature.NameChoice)]
    [Switch]
    public async UnaryResult<MyNameReply> ChooseName(ChooseNameRequest request) => await ChangeAsync("PlayerNames.Choose", request, async change =>
    {
        await access.NeedAsync(change, Feature.NameChoice);
        if (terms.Now is not { } rules) throw NameTerms.Refused(PrivacyErrorCodes.Closed);
        var (name, key) = rules.Check(request.Name);
        var (row, now) = (await NameStore.FindAsync(change.Command, change.PlayerId, change.Cancel), clock.GetUtcNow());
        // The one that is there costs nothing: whoever taps twice, on two phones, loses no change.
        if (row?.Name != name)
        {
            if (TooSoonUntil(rules, row, now) != null) throw NameTerms.Refused(PlayerNamesErrorCodes.TooSoon);
            // Only one name in the place of another is a change. The first one is none, and neither is the one after support took one away.
            await NameStore.SaveAsync(change, name, key, row?.Name == null ? row?.ChangedAt : now, now);
        }
        return await ReplyAsync(change.Command, change.PlayerId, change.Cancel);
    });

    private async Task<MyNameReply> ReplyAsync(Func<string, NpgsqlCommand> command, Guid me, CancellationToken cancel)
    {
        var (row, now) = (await NameStore.FindAsync(command, me, cancel), clock.GetUtcNow());
        var asked = table.Ask(Feature.NameChoice, await players.ReadAsync(command, me, cancel), now);
        var until = terms.Now is { } rules ? TooSoonUntil(rules, row, now) : null;
        return new()
        {
            Name = await names.OwnAsync(command, me, cancel),
            Tag = FriendReplies.Tag(me),
            Refused = asked.Refused is { } reason ? PlayerAccess.Refusal(reason).Message : terms.Now == null ? PrivacyErrorCodes.Closed : until == null ? null : PlayerNamesErrorCodes.TooSoon,
            NextChangeAtMs = until?.ToUnixTimeMilliseconds() ?? 0,
            NowMs = now.ToUnixTimeMilliseconds(),
        };
    }

    /// <summary>Null: another name can be chosen now.</summary>
    private static DateTimeOffset? TooSoonUntil(NameTerms rules, NameRow? row, DateTimeOffset now) =>
        row is { Name: not null, ChangedAt: { } changed } && changed + rules.ChangeEvery is var until && until > now ? until : null;
}
