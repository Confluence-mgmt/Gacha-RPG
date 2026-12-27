using Game.Contracts;
using Game.Server.Accounts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Grpc.Core;
using MagicOnion;
using MagicOnion.Server;
using Microsoft.AspNetCore.Authorization;

namespace Game.Server.Linking;

/// <summary>
/// The way back into an account on a new phone. Open without a session, like Login, and like Login no switch closes it. Until the login
/// is proven, no answer depends on any account.
/// </summary>
[AsksNobody("it only makes a number that runs out, for a phone of which nothing is known", nameof(BeginSignIn))]
public sealed class SignInService(LoginProofs proofs, LinkTries tries, LinkDesk desk, AccountStore accounts, ChangeHandler changes, DatabasePlaces places, LivePhones live)
    : ServiceBase<ISignInService>, ISignInService
{
    private CancellationToken Cancel => Context.CallContext.CancellationToken;

    // The limit for all calls without a session holds here too (Hosting/RateLimits.cs), so nobody can fill the table of numbers.
    [AllowAnonymous]
    public async UnaryResult<SignInNumber> BeginSignIn(BeginSignInRequest request)
    {
        if (!Secrets.IsUsable(request.DeviceSecret)) throw RefusedException.BadRequest();
        return await proofs.BeginAsync(request.Provider, NumberFor.NewPhone(Secrets.Hash(request.DeviceSecret)), Cancel);
    }

    [AllowAnonymous]
    [Asks(Feature.Linking)]
    public async UnaryResult<SignInReply> SignIn(SignInRequest request)
    {
        const string Call = "Linking.SignIn";
        if (!Secrets.IsUsable(request.DeviceSecret)) throw RefusedException.BadRequest();
        tries.Take(Context.CallContext.GetHttpContext().Connection.RemoteIpAddress);
        var secretHash = Secrets.Hash(request.DeviceSecret);
        var token = Secrets.SessionToken(request.DeviceSecret, request.RequestId);
        var login = await proofs.ProveAsync(request.Login, NumberFor.NewPhone(secretHash), Call, request, Cancel);

        IReadOnlyList<byte[]> ended = [];
        LoginReply reply;
        try
        {
            using var place = await places.ForLoginAsync(Cancel);
            reply = await changes.RunForLoginAsync(
                async context =>
                {
                    await AccountStore.TakeTurnAsync(context, secretHash); // a guest could be made with this secret at this moment
                    return await LinkDesk.OwnerAsync(context.Command, login, context.Cancel) ?? throw new NobodyException();
                },
                Call, request.RequestId, Wire.ReceivedHash(request),
                async change =>
                {
                    // Once more, now with the lock: it may have been unlinked since, and linked elsewhere.
                    if (await LinkDesk.OwnerAsync(change.Command, login, change.Cancel) != change.PlayerId) throw new NobodyException();
                    var (phone, isNew) = await LinkDesk.AddPhoneAsync(change, secretHash);
                    await desk.JoinAgeAsync(change, request.PhoneSays);
                    await desk.NeedSignInAsync(change);
                    if (isNew)
                    {
                        ended = await desk.SignOutForgottenAsync(change, phone);
                        await LinkDesk.TellOthersAsync(change, phone, LinkNewsKind.PhoneAdded, login.Provider);
                    }
                    return await accounts.StartSession(change, secretHash, Secrets.Hash(token));
                }, Cancel);
        }
        catch (NobodyException)
        {
            return new() { Found = false };
        }
        live.End(reply.PlayerId, ended);
        reply.SessionToken = Secrets.ToText(token); // after the handler, so the stored answer does not hold it
        return new() { Found = true, Session = reply };
    }

    /// <summary>The login is good and opens no account. It ends the transaction, which has written nothing.</summary>
    private sealed class NobodyException : Exception;
}
