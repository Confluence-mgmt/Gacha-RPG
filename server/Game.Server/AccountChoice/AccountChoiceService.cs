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

namespace Game.Server.AccountChoice;

/// <summary>One login, two accounts: shows both and lets the phone go on with the other one. README.md says what can happen in between.</summary>
public sealed class AccountChoiceService(
    NpgsqlDataSource database, ChangeHandler changes, LoginProofs proofs, LinkTries tries, LinkDesk desk, ChoiceStore choices, AccountCards cards, AccountStore accounts, LivePhones live, DatabasePlaces places)
    : PlayerServiceBase<IAccountChoiceService>(changes), IAccountChoiceService
{
    private byte[]? Session => SessionAuthentication.SessionHashOf(Context.CallContext.GetHttpContext());

    [Asks(Feature.Linking)]
    [Switch]
    public async UnaryResult<ChoiceReply> Look(ChoiceLookRequest request)
    {
        const string Call = "AccountChoice.Look";
        tries.Take(PlayerId);
        var session = Session;
        var login = await proofs.ProveAsync(request.Login, NumberFor.ThisPlayer(PlayerId), Call, request, Cancel);
        // Both locks, so that the other account is neither deleted nor unlinked between the look and what is saved about it.
        var reply = await ChangeAsync(Call, request, context => LinkDesk.OwnerAsync(context.Command, login, context.Cancel), async (mine, other) =>
        {
            var phone = await LinkDesk.ThisPhoneAsync(mine.Command, session, mine.Cancel);
            var owner = await LinkDesk.OwnerAsync(mine.Command, login, mine.Cancel); // once more, now with the locks
            if (owner == null || owner == mine.PlayerId)
            {
                await ChoiceStore.ForgetAsync(mine, phone);
                return new ChoiceReply { Opens = owner == null ? LoginOpens.Nothing : LoginOpens.ThisAccount };
            }
            // It came to an account that is not locked. The app repeats the same request.
            if (owner != other?.PlayerId) throw new RefusedException(StatusCode.Unavailable, ErrorCodes.TryAgain);
            var age = await choices.AgeOfPhoneAsync(mine.Command, mine.PlayerId, request.PhoneSays, mine.Cancel);
            var younger = await desk.YoungerByNewPhoneAsync(other.Command, other.PlayerId, age, other.Cancel);
            return new ChoiceReply { Opens = LoginOpens.OtherAccount, ChoiceId = await choices.SaveAsync(mine, phone, other.PlayerId, login, younger) };
        });
        // The cards come after the change: its answer is stored for days under this account, and what the other one has does not belong there.
        return reply.Opens == LoginOpens.OtherAccount ? await ShowAsync(reply.ChoiceId, session, request.PhoneSays) : reply;
    }

    [Asks(Feature.Linking)]
    [Switch]
    public async UnaryResult<LoginReply> GoOn(ChoiceGoOnRequest request)
    {
        if (!Secrets.IsUsable(request.DeviceSecret)) throw RefusedException.BadRequest();
        var session = Session;
        var secretHash = Secrets.Hash(request.DeviceSecret);
        var token = Secrets.SessionToken(request.DeviceSecret, request.RequestId);
        IReadOnlyList<byte[]> ended = [];
        var reply = await ChangeAsync("AccountChoice.GoOn", request, async context =>
        {
            await AccountStore.TakeTurnAsync(context, secretHash); // a guest could be made with this secret at this moment
            return await ChoiceStore.OtherOfAsync(context, request.ChoiceId);
        }, async (mine, other) =>
        {
            var phone = await LinkDesk.ThisPhoneAsync(mine.Command, session, mine.Cancel);
            var choice = await ChoiceStore.NeedAsync(mine.Command, phone, request.ChoiceId, mine.Cancel);
            if (choice.Other != other?.PlayerId) throw new RefusedException(StatusCode.Unavailable, ErrorCodes.TryAgain);
            var login = await ChoiceStore.NeedSameOwnerAsync(other.Command, choice, other.Cancel);
            await ChoiceStore.ForgetAsync(mine, phone); // one choice, one way in

            // From here on it is a sign-in on a new phone, as in SignInService. In the own account nothing changes.
            var age = await choices.AgeOfPhoneAsync(mine.Command, mine.PlayerId, request.PhoneSays, mine.Cancel);
            var (added, isNew) = await LinkDesk.AddPhoneAsync(other, secretHash);
            ChoiceStore.NeedSaid(choice, await desk.YoungerByNewPhoneAsync(other.Command, other.PlayerId, age, other.Cancel));
            await desk.JoinAgeOfNewPhoneAsync(other, age);
            if (isNew)
            {
                ended = await desk.SignOutForgottenAsync(other, added);
                await LinkDesk.TellOthersAsync(other, added, LinkNewsKind.PhoneAdded, login.Provider);
            }
            return await accounts.StartSession(other, secretHash, Secrets.Hash(token));
        });
        live.End(reply.PlayerId, ended);
        reply.SessionToken = Secrets.ToText(token); // after the handler, so the stored answer does not hold it
        return reply;
    }

    /// <summary>Both accounts at one moment. A repeat of the request comes here too, so everything is asked again.</summary>
    private async Task<ChoiceReply> ShowAsync(Guid id, byte[]? session, PlayerAgeBand? says)
    {
        using var place = await places.ForReadAsync(PlayerId, Cancel);
        await using var connection = await database.OpenConnectionAsync(Cancel);
        await using var view = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, Cancel);
        Func<string, NpgsqlCommand> As(Guid player) => sql => new(sql, connection, view) { Parameters = { new("me", player) } };
        var mine = As(PlayerId);
        var choice = await ChoiceStore.NeedAsync(mine, await LinkDesk.ThisPhoneAsync(mine, session, Cancel), id, Cancel);
        var other = As(choice.Other);
        await ChoiceStore.NeedSameOwnerAsync(other, choice, Cancel);
        ChoiceStore.NeedSaid(choice, await desk.YoungerByNewPhoneAsync(other, choice.Other, await choices.AgeOfPhoneAsync(mine, PlayerId, says, Cancel), Cancel));
        return new()
        {
            Opens = LoginOpens.OtherAccount,
            ChoiceId = id,
            EndsAtMs = choice.EndsAt.ToUnixTimeMilliseconds(),
            MakesOtherYounger = choice.YoungerTo != null,
            Mine = await cards.ReadAsync(mine, PlayerId, Cancel),
            Other = await cards.ReadAsync(other, choice.Other, Cancel),
        };
    }
}
