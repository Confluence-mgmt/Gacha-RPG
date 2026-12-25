using System.Buffers.Text;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Options;

namespace Game.Server.Admin;

/// <summary>
/// The one session there can be, kept here and not in the browser: the cookie holds only an encrypted key to it. So logging
/// out, a pause that is too long and a restart of the server end it for real, also for a copied cookie. A new login ends the
/// one before. ITicketStore is ASP.NET Core's own place for this.
/// </summary>
internal sealed class AdminSessions(IOptions<AdminSettings> settings, TimeProvider clock) : ITicketStore
{
    private readonly Lock gate = new();
    private Session? session;

    public Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var now = clock.GetUtcNow();
        var key = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        lock (gate) session = new(key, ticket, now, now);
        return Task.FromResult(key);
    }

    public Task RenewAsync(string key, AuthenticationTicket ticket)
    {
        lock (gate)
            if (session?.Key == key) session = session with { Ticket = ticket };
        return Task.CompletedTask;
    }

    public Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        lock (gate)
        {
            if (session?.Key != key) return Task.FromResult<AuthenticationTicket?>(null);
            var now = clock.GetUtcNow();
            if (now - session.LastSeen >= TimeSpan.FromMinutes(settings.Value.IdleMinutes) || now - session.Begun >= TimeSpan.FromHours(settings.Value.SessionHours))
                session = null;
            else
                session = session with { LastSeen = now };
            return Task.FromResult(session?.Ticket);
        }
    }

    public Task RemoveAsync(string key)
    {
        lock (gate)
            if (session?.Key == key) session = null;
        return Task.CompletedTask;
    }

    private sealed record Session(string Key, AuthenticationTicket Ticket, DateTimeOffset Begun, DateTimeOffset LastSeen);
}
