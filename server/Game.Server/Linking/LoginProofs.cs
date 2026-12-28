using System.Security.Cryptography;
using System.Text;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Grpc.Core;
using Microsoft.Extensions.Options;

namespace Game.Server.Linking;

/// <summary>
/// The one way to learn whose login somebody has. For every feature that asks for a sign-in: begin with a number, then prove. Both come
/// BEFORE the change and never inside one, and with no connection in hand: the keys may have to be fetched from Apple or Google, and a
/// number is used up in a transaction of its own. How to use it: README.md.
/// </summary>
public sealed class LoginProofs(TokenCheck tokens, LinkNumbersJob numbers, IOptions<LinkingSettings> settings, DatabasePlaces places)
{
    public bool IsOpen(LoginProvider provider) => LoginMaker.Of(provider) != null && settings.Value.Of(provider).IsOn;

    public async Task<SignInNumber> BeginAsync(LoginProvider provider, NumberFor who, CancellationToken cancel)
    {
        var maker = MakerOf(provider);
        using var place = await PlaceAsync(who, cancel);
        var (number, ends) = await numbers.MakeAsync(maker, who, cancel);
        return new() { Number = number, Nonce = TokenCheck.NonceOf(number), EndsAtMs = ends.ToUnixTimeMilliseconds() };
    }

    /// <param name="who">For whom the number was made.</param>
    /// <param name="call">The fixed name of the call, such as "Linking.Link".</param>
    /// <param name="request">The object that came in, not a copy. The number is good for it and its repeats, and for no other.</param>
    /// <exception cref="RefusedException">With a code of LinkingErrorCodes. None of them says anything about an account.</exception>
    public async Task<ProvenLogin> ProveAsync(LoginProof? proof, NumberFor who, string call, IChangeRequest request, CancellationToken cancel)
    {
        // A nil in the message arrives as null, whatever the class says.
        if (proof is not { Number: { } number, Token: { } token }) throw RefusedException.BadRequest();
        var maker = MakerOf(proof.Provider);
        // First the token: a wrong one uses up no number, and while the provider is away the same request can be repeated.
        var login = await tokens.CheckAsync(maker, token, number, cancel);
        using var place = await PlaceAsync(who, cancel);
        byte[] only = SHA256.HashData([.. Encoding.UTF8.GetBytes(call), 0, .. Wire.ReceivedHash(request)]);
        if (!await numbers.UseAsync(maker, number, who, only, cancel)) throw new RefusedException(StatusCode.FailedPrecondition, LinkingErrorCodes.NumberOver);
        await numbers.LivesThereAsync(login, isNow: false, cancel);
        return login;
    }

    private LoginMaker MakerOf(LoginProvider provider) =>
        IsOpen(provider) ? LoginMaker.Of(provider)! : throw new RefusedException(StatusCode.FailedPrecondition, LinkingErrorCodes.Off);

    private async Task<IDisposable> PlaceAsync(NumberFor who, CancellationToken cancel) =>
        who.Player is { } player ? await places.ForChangeAsync(player, cancel) : await places.ForLoginAsync(cancel);
}
