using System.Data;
using Game.Contracts;
using Game.Server.Accounts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Grpc.Core;
using MagicOnion;
using Npgsql;

namespace Game.Server.Linking;

[AsksNobody("whoever has a link or another phone may see it, take it away and lock it out, at any age and while the account leaves. A number alone does nothing",
    nameof(GetLinks), nameof(BeginProof), nameof(Unlink), nameof(SignOutOthers), nameof(SeeNews))]
public sealed class LinkingService(
    NpgsqlDataSource database, ChangeHandler changes, LoginProofs proofs, LinkTries tries, LinkDesk desk, PlayerAccess access, LivePhones live)
    : PlayerServiceBase<ILinkingService>(changes), ILinkingService
{
    private byte[]? Session => SessionAuthentication.SessionHashOf(Context.CallContext.GetHttpContext());

    public async UnaryResult<LinksInfo> GetLinks()
    {
        var session = Session;
        await using var connection = await database.OpenConnectionAsync(Cancel);
        await using var view = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, Cancel);
        NpgsqlCommand Command(string sql) => new(sql, connection, view) { Parameters = { new("me", PlayerId) } };
        return await desk.InfoAsync(Command, PlayerId, await LinkDesk.ThisPhoneAsync(Command, session, Cancel), Cancel);
    }

    // Not through ChangeAsync: that keeps the answer, and the number is a secret.
    [Switch(StaysOpen = "it only makes a number that runs out. The calls that take one ask by themselves")]
    public async UnaryResult<SignInNumber> BeginProof(BeginProofRequest request)
    {
        tries.Take(PlayerId);
        return await proofs.BeginAsync(request.Provider, NumberFor.ThisPlayer(PlayerId), Cancel);
    }

    [Asks(Feature.Linking)]
    [Switch]
    public async UnaryResult<LinksInfo> Link(LinkRequest request)
    {
        const string Call = "Linking.Link";
        tries.Take(PlayerId);
        var (who, session) = (NumberFor.ThisPlayer(PlayerId), Session);
        var login = await proofs.ProveAsync(request.Login, who, Call, request, Cancel);
        var confirm = request.Confirm == null ? null : await proofs.ProveAsync(request.Confirm, who, Call, request, Cancel);
        return await ChangeAsync(Call, request, async change =>
        {
            var phone = await LinkDesk.ThisPhoneAsync(change.Command, session, change.Cancel);
            await desk.JoinAgeAsync(change, request.PhoneSays);
            await access.NeedAsync(change, Feature.Linking);
            if (await LinkDesk.LinkAsync(change, login, confirm)) await LinkDesk.TellOthersAsync(change, phone, LinkNewsKind.Linked, login.Provider);
            return await desk.InfoAsync(change.Command, change.PlayerId, phone, change.Cancel);
        });
    }

    [Switch]
    public async UnaryResult<LinksInfo> Unlink(UnlinkRequest request)
    {
        const string Call = "Linking.Unlink";
        tries.Take(PlayerId);
        var session = Session;
        var goes = LoginMaker.Of(request.Provider) ?? throw RefusedException.BadRequest();
        var confirm = await proofs.ProveAsync(request.Confirm, NumberFor.ThisPlayer(PlayerId), Call, request, Cancel);
        return await ChangeAsync(Call, request, async change =>
        {
            var phone = await LinkDesk.ThisPhoneAsync(change.Command, session, change.Cancel);
            await LinkDesk.UnlinkAsync(change, goes.Name, confirm);
            await LinkDesk.TellOthersAsync(change, phone, LinkNewsKind.Unlinked, goes.Name);
            return await desk.InfoAsync(change.Command, change.PlayerId, phone, change.Cancel);
        });
    }

    [Switch(StaysOpen = "a lost phone is locked out also during maintenance")]
    public async UnaryResult<LinksInfo> SignOutOthers(SignOutOthersRequest request)
    {
        var session = Session;
        IReadOnlyList<byte[]> ended = [];
        var info = await ChangeAsync("Linking.SignOutOthers", request, async change =>
        {
            var phone = await LinkDesk.ThisPhoneAsync(change.Command, session, change.Cancel);
            ended = await LinkDesk.SignOutAsync(change, phone, keep: 0);
            return await desk.InfoAsync(change.Command, change.PlayerId, phone, change.Cancel);
        });
        live.End(PlayerId, ended);
        return info;
    }

    [Switch]
    public async UnaryResult<LinksInfo> SeeNews(SeeNewsRequest request)
    {
        var session = Session;
        return await ChangeAsync("Linking.SeeNews", request, async change =>
        {
            var phone = await LinkDesk.ThisPhoneAsync(change.Command, session, change.Cancel);
            await LinkDesk.SeeAsync(change, phone, request.UpTo);
            return await desk.InfoAsync(change.Command, change.PlayerId, phone, change.Cancel);
        });
    }
}
