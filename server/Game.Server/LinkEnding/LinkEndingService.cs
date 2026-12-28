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
public sealed class LinkEndingService(NpgsqlDataSource database, ChangeHandler changes, LinkPartners partners, LinkTries tries, PlayersWho players)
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

        // Three steps, so that nobody holds a lock or a connection while Apple thinks. The first gives its connection back.
        IReadOnlyList<ProvenLogin> live;
        await using (var connection = await database.OpenConnectionAsync(Cancel))
        await using (var view = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, Cancel))
        {
            NpgsqlCommand Command(string sql) => new(sql, connection, view) { Parameters = { new("me", PlayerId) } };
            await LinkDesk.ThisPhoneAsync(Command, session, Cancel);
            var now = await DeletionAsync(Command, Cancel);
            live = await LinkDesk.LiveOfAsync(Command, maker.Name, Cancel);
            if (live.Count == 0) return now; // a repeat after a lost answer, or there is nothing to end from here
        }
        var ended = await partners.EndAsync(request.Provider, code, live);
        return await ChangeAsync("Privacy.EndLogin", request, async change =>
        {
            await LinkDesk.ThisPhoneAsync(change.Command, session, change.Cancel);
            await LinkDesk.EndedThereAsync(change, ended);
            return await partners.AddLinksAsync(PrivacyReplies.Deletion((await players.ReadAsync(change.Command, change.PlayerId, change.Cancel)).Deletion), change.Command, change.Cancel);
        });
    }

    /// <summary>Only for an account that is about to go. Else a thief could cut the owner's link at Apple with nobody told.</summary>
    private async Task<DeletionInfo> DeletionAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        var state = (await players.ReadAsync(command, PlayerId, cancel)).Deletion;
        if (!state.IsRunning) throw LinkDesk.Refused(PrivacyErrorCodes.NoDeletion);
        return await partners.AddLinksAsync(PrivacyReplies.Deletion(state), command, cancel);
    }
}
