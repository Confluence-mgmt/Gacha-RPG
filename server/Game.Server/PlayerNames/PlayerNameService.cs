using System.Data;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Social;
using Game.Server.Switches;
using MagicOnion;
using Npgsql;

namespace Game.Server.PlayerNames;

[AsksNobody("everybody may see the own name, and why there is none", nameof(GetMyName))]
public sealed class PlayerNameService(NpgsqlDataSource database, ChangeHandler changes, NameTermsNow terms, NameBook names, PlayerAccess access, AccessTable table, PlayersWho players, TimeProvider clock)
    : PlayerServiceBase<IPlayerNameService>(changes), IPlayerNameService
{
    private const string Call = "PlayerNames.Choose";

    public async UnaryResult<MyNameReply> GetMyName() => await NowAsync();

    [Asks(Feature.NameChoice)]
    [Switch]
    public async UnaryResult<MyNameReply> ChooseName(ChooseNameRequest request)
    {
        // Only that it was done is stored. A repeat of days later must not say the name that support took away meanwhile, or that of somebody
        // who counts as a child by now.
        await ChangeAsync(Call, request, async change =>
        {
            await access.NeedAsync(change, Feature.NameChoice);
            if (terms.Now is not { } rules) throw NameTerms.Refused(PrivacyErrorCodes.Closed);
            var (name, key) = rules.Check(request.Name);
            var (row, now) = (await NameStore.FindAsync(change.Command, change.PlayerId, change.Cancel), clock.GetUtcNow());
            // The one that is there costs nothing: whoever taps twice, on two phones, loses no change.
            if (row?.Name == name) return true;
            if (row?.TakenKeys.Contains(key) == true) throw NameTerms.Refused(PlayerNamesErrorCodes.NotPossible);
            if (TooSoonUntil(rules, row, now) != null) throw NameTerms.Refused(PlayerNamesErrorCodes.TooSoon);
            // Only one name in the place of another is a change. The first one is none, and neither is the one after support took one away.
            await NameStore.SaveAsync(change, name, key, row?.Name == null ? row?.ChangedAt : now, now);
            return true;
        });
        return await NowAsync();
    }

    private async Task<MyNameReply> NowAsync()
    {
        await using var connection = await database.OpenConnectionAsync(Cancel);
        await using var view = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, Cancel);
        NpgsqlCommand Command(string sql) => new(sql, connection, view);
        var (me, now) = (PlayerId, clock.GetUtcNow());
        var row = await NameStore.FindAsync(Command, me, Cancel);
        var off = await SwitchStore.FirstAsync(Command, [SwitchKey.All, new(SwitchKinds.Feature, SwitchGate.FeatureOf(Call))], Cancel);
        var asked = table.Ask(Feature.NameChoice, await players.ReadAsync(Command, me, Cancel), now);
        var until = terms.Now is { } rules ? TooSoonUntil(rules, row, now) : null;
        return new()
        {
            Name = await names.OwnAsync(Command, me, Cancel),
            Tag = FriendReplies.Tag(me),
            // The account first, although ChooseName asks for the switches before: a switch opens again, and a child may not choose then either.
            Refused = asked.Refused is { } reason ? PlayerAccess.Refusal(reason).Message
                : off != null ? off.Key.Kind == SwitchKinds.All ? SwitchesErrorCodes.Maintenance : SwitchesErrorCodes.Off
                : terms.Now == null ? PrivacyErrorCodes.Closed
                : until != null ? PlayerNamesErrorCodes.TooSoon : null,
            NextChangeAtMs = until?.ToUnixTimeMilliseconds() ?? 0,
            NowMs = now.ToUnixTimeMilliseconds(),
        };
    }

    /// <summary>Null: another name can be chosen now.</summary>
    private static DateTimeOffset? TooSoonUntil(NameTerms rules, NameRow? row, DateTimeOffset now) =>
        row is { Name: not null, ChangedAt: { } changed } && changed + rules.ChangeEvery is var until && until > now ? until : null;
}
