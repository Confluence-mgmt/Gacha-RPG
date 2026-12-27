using System.Security.Claims;
using System.Text.Encodings.Web;
using Game.Contracts;
using Game.Server.Hosting;
using Grpc.Core;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace Game.Server.Accounts;

/// <summary>Turns "authorization: Bearer (token)" into a player. This is the only place a player id comes from.</summary>
internal sealed class SessionAuthentication(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder, AccountStore accounts)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public new const string Scheme = "Session";
    private const string Prefix = "Bearer ";

    public static Guid? PlayerIdOrNull(ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    /// <summary>The hash of the token that this call came with, as logins has it. It has let the call in, but may have ended since.</summary>
    internal static byte[]? SessionHashOf(HttpContext http) =>
        http.Request.Headers.Authorization.ToString() is { } header && header.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)
        && Secrets.FromText(header[Prefix.Length..]) is { } token ? Secrets.Hash(token) : null;

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // A login needs no session, so an old token sent along must not cost a look in the database.
        if (Context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null) return AuthenticateResult.NoResult();

        string header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) return AuthenticateResult.NoResult();
        if (Secrets.FromText(header[Prefix.Length..]) is not { } token) return AuthenticateResult.NoResult();
        if (await accounts.FindSessionAsync(token, Context.RequestAborted) is not { } playerId) return AuthenticateResult.NoResult();

        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, playerId.ToString())], Scheme);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Faults.Answer(Context, StatusCode.Unauthenticated, ErrorCodes.NotLoggedIn);
        return Task.CompletedTask;
    }
}
