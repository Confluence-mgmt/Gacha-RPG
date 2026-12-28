using System.Text;
using Game.Contracts;
using Game.Server.Linking;
using Game.Server.Tests.AccountChoice;
using Game.Server.Tests.Linking;
using Game.Server.Tests.Privacy;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.LinkEnding;

/// <summary>Deleting an account that a login at Apple or Google opens: the wait, the way back, and the end of the link on both sides.</summary>
[Collection(ServerTests.Name)]
public sealed partial class LinkEndingTests(LinkServer world) : IClassFixture<LinkServer>
{
    private const LoginProvider Apple = LoginProvider.Apple, Google = LoginProvider.Google;

    private TestServer Server => world.Server;

    private string Database => Server.Database;

    /// <summary>
    /// Ruling R94. Whoever holds the open phone, and may even open the window of Apple there, cannot delete the account at once. Whatever
    /// opened it when they asked opens it to the end, also when the days of a login that was taken off were over long before.
    /// </summary>
    [Theory]
    [InlineData(true, false, false)] // it is just linked
    [InlineData(true, true, false)] // the thief takes it off first
    [InlineData(true, false, true)] // links a login of their own beside it
    [InlineData(true, true, true)] // and takes off both, so that nothing is linked
    [InlineData(false, false, true)] // the account never had one, and the thief links theirs
    [InlineData(false, true, true)]
    public async Task NeverAtOnceWithALogin(bool owned, bool takenOff, bool thiefsOwn)
    {
        var (own, theirs) = (LinkServer.NewSubject(), LinkServer.NewSubject());
        using var phone = await world.PlayerAsync();
        if (owned) await phone.LinkAsync(Apple, own);
        if (thiefsOwn) await phone.LinkAsync(Google, theirs, owned ? await phone.ProveAsync(Apple, own) : null);
        if (takenOff && owned) await phone.UnlinkAsync(Apple, await phone.ProveAsync(Apple, own));
        if (takenOff && thiefsOwn) await phone.UnlinkAsync(Google, await phone.ProveAsync(Google, theirs));

        // Before the tap, at the tap, and with a warning that somebody made up.
        await NotAtOnceAsync();
        Assert.False((await LookAsync(phone)).IsRunning);

        var planned = await DeleteAsync(phone, DeletionChoice.AfterWait);
        Assert.True(planned is { IsRunning: true, CanTakeBack: true, IsDone: false });
        Assert.InRange((DateTimeOffset.FromUnixTimeMilliseconds(planned.EndsAtMs) - DateTimeOffset.UtcNow).TotalDays, 13.9, 14.1);
        await NotAtOnceAsync();
        // Taking off what is still linked is no way to it either.
        if (!takenOff)
            foreach (var (provider, subject) in Logins()) await phone.UnlinkAsync(provider, await phone.ProveAsync(provider, subject));
        await NotAtOnceAsync();

        // The thirteenth day. By their own days the logins would have run out yesterday.
        await ThirteenDaysAsync();
        await NotAtOnceAsync();
        Assert.All((await phone.LookAsync()).Logins, login => Assert.True(login.KeptUntilMs >= planned.EndsAtMs - TimeSpan.FromDays(13).TotalMilliseconds - 5000));
        using (var other = await world.PlayerAsync())
            foreach (var (provider, subject) in Logins()) await LinkRefusal.IsAsync(LinkingErrorCodes.LoginTaken, () => other.LinkAsync(provider, subject));

        // Each of them gets in on a new phone and takes it back there.
        foreach (var (provider, subject) in Logins())
        {
            using var back = await world.SignInAsync(provider, subject);
            Assert.Equal(phone.Id, back.Id);
            var now = await LookAsync(back);
            Assert.True(now is { IsRunning: true, CanTakeBack: true });
            // The others are over with that, as their own days say. For the next round they are not.
            await ExecuteAsync(Database, "UPDATE account_links SET kept_until = now() + interval '1 hour' WHERE player_id = @me AND kept_until IS NOT NULL", ("me", phone.Id));
            Assert.False((await Privacy(back).KeepAccount(new() { RequestId = Guid.NewGuid() })).IsRunning);
            await NotAtOnceAsync();
            await DeleteAsync(phone, DeletionChoice.AfterWait);
            await phone.UnlinkAsync(provider, await phone.ProveAsync(provider, subject));
            await ThirteenDaysAsync();
        }

        async Task ThirteenDaysAsync()
        {
            await PassAsync(phone, days: 13);
            await ExecuteAsync(Database, "UPDATE account_links SET kept_until = now() - interval '1 day' WHERE player_id = @me AND kept_until IS NOT NULL", ("me", phone.Id));
            await Server.Services.GetRequiredService<LinkNumbersJob>().RunOnceAsync(default);
        }

        (LoginProvider, string)[] Logins() => [.. owned ? new[] { (Apple, own) } : [], .. thiefsOwn ? new[] { (Google, theirs) } : []];
        async Task NotAtOnceAsync()
        {
            var warning = await WarningAsync(phone, DeletionChoice.Now);
            Assert.Equal(PrivacyErrorCodes.HasLogin, warning.Refused);
            foreach (var seen in new[] { warning, new() { Choice = DeletionChoice.Now }, null })
            {
                var refusal = await Assert.ThrowsAsync<RpcException>(async () => await Privacy(phone).DeleteAccount(new() { RequestId = Guid.NewGuid(), Choice = DeletionChoice.Now, Seen = seen }));
                Assert.Equal(PrivacyErrorCodes.HasLogin, refusal.Status.Detail);
                Assert.Equal(PrivacyErrorCodes.HasLogin, PrivacyRefused.Of(refusal)!.Warning!.Refused);
            }
            await phone.IsInAsync();
        }
    }

    /// <summary>All of a login that was taken off is over as the days say, once no deletion holds it any more.</summary>
    [Fact]
    public async Task TakenBackTheDaysCountAsBefore()
    {
        var (first, subject) = await world.LinkedAsync();
        using var phone = first;
        await phone.UnlinkAsync(Apple, await phone.ProveAsync(Apple, subject));
        await DeleteAsync(phone, DeletionChoice.AfterWait);
        await PassAsync(phone, days: 13);
        await ExecuteAsync(Database, "UPDATE account_links SET kept_until = now() - interval '1 day' WHERE player_id = @me", ("me", phone.Id));
        Assert.Single((await phone.LookAsync()).Logins);
        await Privacy(phone).KeepAccount(new() { RequestId = Guid.NewGuid() });
        Assert.Empty((await phone.LookAsync()).Logins);
        Assert.False((await world.SignInAsync(await world.SignInRequestAsync(Apple, subject))).Found);
    }

    /// <summary>"At once" stays for whom the phone is the only proof there is. What had run out before they asked does not come back.</summary>
    [Fact]
    public async Task AtOnceWhereNoLoginIsLeft()
    {
        using var guest = await world.PlayerAsync();
        Assert.Null((await WarningAsync(guest, DeletionChoice.Now)).Refused);
        var gone = await DeleteAsync(guest, DeletionChoice.Now);
        Assert.True(gone.IsDone);
        Assert.Empty(gone.LiveLinks);

        // Both before and after somebody has tidied up. Nobody knows whether the link lives on at Apple, so the last answer says it.
        foreach (var tidied in new[] { false, true })
        {
            var (first, subject) = await world.LinkedAsync();
            using var phone = first;
            await phone.UnlinkAsync(Apple, await phone.ProveAsync(Apple, subject));
            await ExecuteAsync(Database, "UPDATE account_links SET kept_until = now() WHERE player_id = @me", ("me", phone.Id));
            if (tidied) await Server.Services.GetRequiredService<LinkNumbersJob>().RunOnceAsync(default);
            Assert.Null((await WarningAsync(phone, DeletionChoice.Now)).Refused);
            await DeleteAsync(phone, DeletionChoice.AfterWait);
            Assert.False((await world.SignInAsync(await world.SignInRequestAsync(Apple, subject))).Found);
            var warning = await WarningAsync(phone, DeletionChoice.Now);
            Assert.Equal((null, Apple), (warning.Refused, Assert.Single(warning.Running.LiveLinks)));
            Assert.Empty(warning.Running.EndsWithCode); // there is no login any more that a code could be for
            var done = await DeleteAsync(phone, DeletionChoice.Now);
            Assert.Equal((true, Apple), (done.IsDone, Assert.Single(done.LiveLinks)));
            await NothingLeftAsync(phone.Id, subject);
        }
    }

    private static IPrivacyService Privacy(LinkPhone phone) => phone.Client.Service<IPrivacyService>();

    private static async Task<DeletionInfo> LookAsync(LinkPhone phone) => (await Privacy(phone).GetPrivacy()).Deletion;

    private static async Task<DeletionWarningInfo> WarningAsync(LinkPhone phone, DeletionChoice choice) => await Privacy(phone).GetDeletionWarning(new() { Choice = choice });

    private static async Task<DeletionInfo> DeleteAsync(LinkPhone phone, DeletionChoice choice = DeletionChoice.AfterWait) =>
        await Privacy(phone).DeleteAccount(new() { RequestId = Guid.NewGuid(), Choice = choice, Seen = await WarningAsync(phone, choice) });

    /// <summary>So many days of the wait go by.</summary>
    private static Task PassAsync(LinkPhone phone, int days) => ExecuteAsync(phone.Server.Database,
        "UPDATE privacy_deletions SET asked_at = asked_at - @days, ends_at = ends_at - @days, latest_at = latest_at - @days WHERE player_id = @me",
        ("days", TimeSpan.FromDays(days)), ("me", phone.Id));

    /// <summary>The wait is over, and the job of the server does it.</summary>
    private static async Task GoesAsync(LinkPhone phone)
    {
        await PassAsync(phone, days: 15);
        Assert.Equal(1, await PrivacyServer.JobOf(phone.Server).RunOnceAsync(default));
        await phone.IsOutAsync();
    }

    /// <summary>Only the rows that may stay name the account, and none names the login.</summary>
    private async Task NothingLeftAsync(Guid player, params string[] secrets)
    {
        var left = new List<string>();
        foreach (var table in await AgeServiceTests.TablesAsync(Database))
        {
            if (await ScalarAsync<bool>(Database, $"SELECT EXISTS (SELECT FROM {table} t WHERE t::text LIKE '%' || @me || '%')", ("me", player.ToString()))) left.Add(table);
            foreach (var secret in secrets) Assert.False(await HoldsAsync(Database, table, secret), $"{table} still knows the login");
        }
        Assert.Subset(new HashSet<string> { "players", "privacy_deletions", "wallet", "wallet_ledger" }, left.ToHashSet());
    }

    /// <summary>As text, or as bytes the way the database shows them.</summary>
    private static async Task<bool> HoldsAsync(string database, string table, string secret) => await ScalarAsync<bool>(database,
        $"SELECT EXISTS (SELECT FROM {table} t WHERE t::text LIKE '%' || @text || '%' OR t::text LIKE '%' || @hex || '%')",
        ("text", secret), ("hex", Convert.ToHexStringLower(Encoding.UTF8.GetBytes(secret))));
}
