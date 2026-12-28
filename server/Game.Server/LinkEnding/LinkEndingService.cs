using System.Data;
using Game.Contracts;
using Game.Server.Accounts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Linking;
using Game.Server.Privacy;
using Grpc.Core;
using MagicOnion;
using Npgsql;

namespace Game.Server.LinkEnding;

[AsksNobody("whoever deletes the account may end what is left of it at Apple or Google, at any age", nameof(EndLogin))]
public sealed class LinkEndingService(NpgsqlDataSource database, ChangeHandler changes, LinkPartners partners, LinkTries tries, PlayersWho players, LinkNumbersJob numbers, TimeProvider clock)
    : PlayerServiceBase<ILinkEndingService>(changes), ILinkEndingService
{
    private const int MostLetters = 2048; // those of today have less than 100

    [Switch(StaysOpen = "it belongs to a deletion, which is a right of everybody by law and by the rules of the stores")]
    public async UnaryResult<DeletionInfo> EndLogin(EndLoginRequest request)
    {
        tries.Take(PlayerId);
        // A nil in the message arrives as null, whatever the class says.
        if (LoginMaker.Of(request.Provider) is not { } maker || request.Code is not { Length: > 0 and <= MostLetters } code || code.Any(letter => letter is < '!' or > '~'))
            throw RefusedException.BadRequest();
        var session = SessionAuthentication.SessionHashOf(Context.CallContext.GetHttpContext());

        // No lock and no connection is in hand while Apple thinks. So each step gives back what it had.
        var partner = partners.Need(request.Provider);
        if (await LookAsync(session, maker, request.RequestId) is { } mine)
        {
            // Whoever has a code has just opened the window there, so whatever ended before may live again: until the provider says that it is over.
            TradedCode? traded = null;
            try
            {
                traded = await partners.AskAsync(partner, limit => partner.TradeAsync(code, limit));
            }
            finally
            {
                if (traded == null)
                    foreach (var one in mine) await numbers.LivesThereAsync(one with { SignedInAt = clock.GetUtcNow() }, isNow: true, CancellationToken.None); // nobody knows which one
            }
            if (traded == null) throw TokenCheck.NotProven();
            // Another one is not touched: it may open another account.
            var login = (mine.FirstOrDefault(one => one.Subject == traded.Subject) ?? throw LinkDesk.Refused(LinkingErrorCodes.NotLinked)) with { SignedInAt = traded.SignedInAt };
            var version = await numbers.LivesThereAsync(login, isNow: true, CancellationToken.None);
            await partners.AskAsync(partner, async limit =>
            {
                await partner.RevokeAsync(traded, limit);
                return true;
            });
            return await NoteAsync(change => version == null ? Task.CompletedTask : LinkDesk.EndedThereAsync(change, login, version));
        }
        return await NoteAsync(_ => Task.CompletedTask); // a repeat: it gets the first answer

        Task<DeletionInfo> NoteAsync(Func<Change, Task> note) => ChangeAsync("Privacy.EndLogin", request, async change =>
        {
            await LinkDesk.ThisPhoneAsync(change.Command, session, change.Cancel);
            await note(change);
            return await partners.AddLinksAsync(PrivacyReplies.Deletion((await players.ReadAsync(change.Command, change.PlayerId, change.Cancel)).Deletion), change.Command, change.Cancel);
        });
    }

    /// <returns>The logins of this provider that open the account. Null: this request was answered before, so its code is used up.</returns>
    private async Task<IReadOnlyList<ProvenLogin>?> LookAsync(byte[]? session, LoginMaker maker, Guid request)
    {
        await using var connection = await database.OpenConnectionAsync(Cancel);
        await using var view = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, Cancel);
        await LinkDesk.ThisPhoneAsync(Command, session, Cancel);
        await using (var before = Command("SELECT EXISTS (SELECT FROM requests WHERE player_id = @me AND request_id = @request)"))
        {
            before.Parameters.AddWithValue("request", request);
            if ((bool)(await before.ExecuteScalarAsync(Cancel))!) return null;
        }
        // Only for an account that is about to go. Else a thief could cut the owner's link at Apple with nobody told.
        if (!(await players.ReadAsync(Command, PlayerId, Cancel)).Deletion.IsRunning) throw LinkDesk.Refused(PrivacyErrorCodes.NoDeletion);
        var mine = await LinkDesk.WaysInAtAsync(Command, maker.Name, Cancel);
        return mine.Count > 0 ? mine : throw LinkDesk.Refused(LinkingErrorCodes.NotLinked);

        NpgsqlCommand Command(string sql) => new(sql, connection, view) { Parameters = { new("me", PlayerId) } };
    }
}
