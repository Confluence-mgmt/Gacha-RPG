using System.Text;
using Game.Contracts;
using Game.Server.Linking;
using Game.Server.Privacy;
using Game.Server.Tests.AccountChoice;
using Game.Server.Tests.Privacy;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Linking;

/// <summary>A login that was taken off still opens its account for 14 days (ruling R81).</summary>
[Collection(ServerTests.Name)]
public sealed class WayBackTests(LinkServer world) : IClassFixture<LinkServer>
{
    private const LoginProvider Apple = LoginProvider.Apple, Google = LoginProvider.Google;

    private string Database => world.Server.Database;

    [Fact]
    public async Task OpensTheAccountAgain()
    {
        var (first, subject) = await world.LinkedAsync();
        using var one = first;
        using var two = await world.SignInAsync(Apple, subject);
        var off = await two.UnlinkAsync(Apple, await two.ProveAsync(Apple, subject));
        var apple = Of(off, Apple);
        Assert.False(apple.IsLinked);
        // The player sees that there is a way back, and until when.
        var days = DateTimeOffset.FromUnixTimeMilliseconds(Assert.NotNull(apple.WayBackEndsAtMs)) - DateTimeOffset.UtcNow;
        Assert.InRange(days.TotalDays, 13.9, 14.1);
        Assert.Null(Of(off, Google).WayBackEndsAtMs);
        await SeenAsync(one, two);

        // Up to the last hour.
        await EndsInAsync(subject, "1 hour");
        using var back = await world.SignInAsync(Apple, subject);
        Assert.Equal(one.Id, back.Id);
        foreach (var phone in new[] { one, two })
        {
            var info = await phone.LookAsync();
            Assert.Equal([(LinkNewsKind.Linked, Apple), (LinkNewsKind.PhoneAdded, Apple)], NewsOf(info));
            Assert.Equal((true, null), (Of(info, Apple).IsLinked, Of(info, Apple).WayBackEndsAtMs));
        }
        Assert.Empty((await back.LookAsync()).News);

        // It is a link as before: it stays, and opens the account without any more news about itself.
        await ExecuteAsync(Database, "UPDATE account_links SET kept_until = now() - interval '1 day' WHERE subject = @subject AND kept_until IS NOT NULL", ("subject", subject));
        await SeenAsync(one, two);
        using var third = await world.SignInAsync(Apple, subject);
        Assert.Equal([(LinkNewsKind.PhoneAdded, Apple)], NewsOf(await one.LookAsync()));

        // From inside too, and a secret that is in the account already works as well.
        await one.UnlinkAsync(Apple, await one.ProveAsync(Apple, subject));
        await SeenAsync(one, two);
        Assert.True(Of(await one.LinkAsync(Apple, subject), Apple).IsLinked);
        Assert.Equal([(LinkNewsKind.Linked, Apple)], NewsOf(await two.LookAsync()));
        await one.UnlinkAsync(Apple, await one.ProveAsync(Apple, subject));
        Assert.Equal(one.Id, (await world.SignInAsync(await world.SignInRequestAsync(Apple, subject, one.Account.Secret))).Session!.PlayerId);
        Assert.True(Of(await two.LookAsync(), Apple).IsLinked);
    }

    /// <summary>The page with both accounts knows the way back too, and going on from there is the same as signing in.</summary>
    [Fact]
    public async Task TheOtherAccountIsShownAndOpens()
    {
        var (first, subject) = await world.LinkedAsync();
        using var other = first;
        await other.UnlinkAsync(Apple, await other.ProveAsync(Apple, subject));
        using var guest = await world.PlayerAsync();
        var shown = await guest.LookAtBothAsync(subject);
        Assert.Equal(LoginOpens.OtherAccount, shown.Opens);
        using var there = await guest.GoOnAsync(world, shown.ChoiceId);
        Assert.Equal(other.Id, there.Id);
        var info = await other.LookAsync();
        Assert.True(Of(info, Apple).IsLinked);
        Assert.Equal([(LinkNewsKind.Linked, Apple), (LinkNewsKind.PhoneAdded, Apple)], NewsOf(info));
    }

    [Fact]
    public async Task HeldThenFree()
    {
        var (first, subject) = await world.LinkedAsync();
        using var owner = first;
        await owner.UnlinkAsync(Apple, await owner.ProveAsync(Apple, subject));
        using var other = await world.PlayerAsync();
        await EndsInAsync(subject, "1 hour");
        await LinkRefusal.IsAsync(LinkingErrorCodes.LoginTaken, () => other.LinkAsync(Apple, subject));
        // Nothing moves it, whatever a later call does.
        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(Database, "UPDATE account_links SET player_id = @other WHERE subject = @subject", ("other", other.Id), ("subject", subject)));

        // The days are over: it opens nothing, before anybody has tidied up, and whoever wants it has it.
        await EndsInAsync(subject, "0");
        Assert.Null(Of(await owner.LookAsync(), Apple).WayBackEndsAtMs);
        Assert.False((await world.SignInAsync(await world.SignInRequestAsync(Apple, subject))).Found);
        Assert.True(Of(await other.LinkAsync(Apple, subject), Apple).IsLinked);
        using var there = await world.SignInAsync(Apple, subject);
        Assert.Equal(other.Id, there.Id);
        // The first account is free to have another one, without a proof of what is gone.
        var next = LinkServer.NewSubject();
        await owner.LinkAsync(Apple, next);

        // The job clears away what has run out and nothing else.
        var (second, seconds) = await world.LinkedAsync();
        using var kept = second;
        await kept.UnlinkAsync(Apple, await kept.ProveAsync(Apple, seconds));
        await owner.UnlinkAsync(Apple, await owner.ProveAsync(Apple, next));
        await EndsInAsync(next, "0");
        await world.Server.Services.GetRequiredService<LinkNumbersJob>().RunOnceAsync(default);
        Assert.Equal((0L, 1L, 1L), (await RowsAsync(next), await RowsAsync(seconds), await RowsAsync(subject)));
    }

    /// <summary>
    /// Somebody has the open phone and can open the window of Apple there. They take the login off, link their own ones and sign out all others.
    /// </summary>
    [Theory]
    [InlineData(Apple, false)]
    [InlineData(Google, false)]
    [InlineData(Google, true)] // linked their own one first
    public async Task StolenPhone(LoginProvider theirs, bool first)
    {
        var (lost, subject) = await world.LinkedAsync();
        using var owners = lost;
        using var thief = await world.SignInAsync(Apple, subject);
        var own = LinkServer.NewSubject();
        if (first) await LinkOwnAsync();
        await thief.UnlinkAsync(Apple, await thief.ProveAsync(Apple, subject));
        if (!first) await LinkOwnAsync();
        await thief.SignOutOthersAsync();
        await owners.IsOutAsync();

        using var back = await world.SignInAsync(Apple, subject);
        Assert.Equal(owners.Id, back.Id);
        var info = await back.LookAsync();
        Assert.True(Of(info, Apple).IsLinked);
        // What was linked after it was taken off is gone, and the new phone hears of it. What came before that the owner takes off.
        Assert.Equal(first ? [] : [(LinkNewsKind.Unlinked, theirs)], NewsOf(info));
        await back.SignOutOthersAsync();
        await thief.IsOutAsync();
        if (first)
        {
            Assert.True(Of(info, Google).IsLinked);
            info = await back.UnlinkAsync(Google, await back.ProveAsync(Apple, subject));
        }
        Assert.Equal((false, null), (Of(info, Google).IsLinked, Of(info, Google).WayBackEndsAtMs));
        // There is no way back for the thief.
        Assert.False((await world.SignInAsync(await world.SignInRequestAsync(theirs, own))).Found);
        await back.IsInAsync();

        async Task LinkOwnAsync() => await thief.LinkAsync(theirs, own, await thief.ProveAsync(Apple, subject));
    }

    /// <summary>A thief links their own login and takes it off again, so that nobody sees it and it still opens the account.</summary>
    [Fact]
    public async Task AHiddenWayInIsSeenAndEnded()
    {
        var (first, subject) = await world.LinkedAsync();
        using var owner = first;
        using var thief = await world.SignInAsync(Apple, subject);
        var own = LinkServer.NewSubject();
        await thief.LinkAsync(Google, own, await thief.ProveAsync(Apple, subject));
        await thief.UnlinkAsync(Google, await thief.ProveAsync(Google, own));
        Assert.NotNull(Of(await owner.LookAsync(), Google).WayBackEndsAtMs);
        // It is theirs only for as long as the owner likes.
        Assert.Null(Of(await owner.UnlinkAsync(Google, await owner.ProveAsync(Apple, subject)), Google).WayBackEndsAtMs);
        Assert.False((await world.SignInAsync(await world.SignInRequestAsync(Google, own))).Found);
        await LinkRefusal.IsAsync(LinkingErrorCodes.NotLinked, async () => await owner.UnlinkAsync(Google, await owner.ProveAsync(Apple, subject)));
        // So the thief's login is locked nowhere, and the other way round it does not work: the older one stays for its days.
        using var elsewhere = await world.PlayerAsync();
        await elsewhere.LinkAsync(Google, own);
        var later = LinkServer.NewSubject();
        await owner.LinkAsync(Google, later, await owner.ProveAsync(Apple, subject));
        await owner.UnlinkAsync(Apple, await owner.ProveAsync(Google, later));
        await LinkRefusal.IsAsync(LinkingErrorCodes.NotLinked, async () => await owner.UnlinkAsync(Apple, await owner.ProveAsync(Google, later)));
        await LinkRefusal.IsAsync(LinkingErrorCodes.NeedsConfirm, async () => await owner.UnlinkAsync(Google, await owner.ProveAsync(Apple, subject))); // only a link confirms
        using var back = await world.SignInAsync(Apple, subject);
        Assert.Equal((owner.Id, true), (back.Id, Of(await back.LookAsync(), Google).IsLinked)); // linked before the other was taken off, so it stays
    }

    /// <summary>
    /// The same in an account that had no link. The owner would link a login in good faith, and the thief would come back and throw it out.
    /// So nothing can be linked beside a kept login without it, and the owner sees until when.
    /// </summary>
    [Fact]
    public async Task NothingIsLinkedBesideAKeptOneInSilence()
    {
        var (first, theirs) = await world.LinkedAsync();
        using var phone = first;
        await phone.UnlinkAsync(Apple, await phone.ProveAsync(Apple, theirs));
        var mine = LinkServer.NewSubject();
        foreach (var provider in new[] { Apple, Google })
            await LinkRefusal.IsAsync(LinkingErrorCodes.NeedsConfirm, async () => await phone.LinkAsync(provider, mine, await phone.ProveAsync(provider, mine)));
        await EndsInAsync(theirs, "0");
        await phone.LinkAsync(Apple, mine);
        Assert.False((await world.SignInAsync(await world.SignInRequestAsync(Apple, theirs))).Found);
        using var there = await world.SignInAsync(Apple, mine);
        Assert.Equal(phone.Id, there.Id);
    }

    /// <summary>The rule for a new phone (ruling R81) is the same on the way back.</summary>
    [Fact]
    public async Task AgeCountsOnTheWayBack()
    {
        var (first, subject) = await world.LinkedAsync();
        using var one = first;
        await one.UnlinkAsync(Apple, await one.ProveAsync(Apple, subject));
        // A phone that says child, and one for which the server remembers it. Nothing has happened then.
        var said = await world.SignInRequestAsync(Apple, subject);
        said.PhoneSays = PlayerAgeBand.Child;
        using var child = await world.PlayerAsync(DateTime.UtcNow.Year - 8);
        await DeleteAsync(child);
        foreach (var request in new[] { said, await world.SignInRequestAsync(Apple, subject, child.Account.Secret) })
            await Refusal.IsAsync(StatusCode.FailedPrecondition, PrivacyErrorCodes.NotForThisAccount, async () => await world.SignInAsync(request));
        Assert.Equal((false, 0, 0), (Of(await one.LookAsync(), Apple).IsLinked, (await one.LookAsync()).OtherPhones.Length, (await one.LookAsync()).News.Length));

        // A thief who answers as a child locks nobody out: the account opens, with its link.
        await one.AnswerAgeAsync(DateTime.UtcNow.Year - 8);
        using var back = await world.SignInAsync(Apple, subject);
        Assert.Equal((one.Id, true), (back.Id, Of(await back.LookAsync(), Apple).IsLinked));
        Assert.Equal(PrivacyErrorCodes.NotForThisAccount, (await back.LookAsync()).LinkRefused);

        // A teenager's phone makes younger here too.
        var (second, seconds) = await world.LinkedAsync();
        using var adult = second;
        await adult.UnlinkAsync(Apple, await adult.ProveAsync(Apple, seconds));
        said = await world.SignInRequestAsync(Apple, seconds);
        said.PhoneSays = PlayerAgeBand.OldTeen;
        Assert.True((await world.SignInAsync(said)).Found);
        Assert.Equal((short)AgeBand.OldTeen, await ScalarAsync<short>(Database, "SELECT band FROM privacy_players WHERE player_id = @me", ("me", adult.Id)));
    }

    [Fact]
    public async Task GoesWithTheAccount()
    {
        var (first, subject) = await world.LinkedAsync();
        using var phone = first;
        await phone.UnlinkAsync(Apple, await phone.ProveAsync(Apple, subject));
        var privacy = phone.Client.Service<IPrivacyService>();
        var export = await privacy.ExportData(new() { RequestId = Guid.NewGuid() });
        var file = new StringBuilder();
        for (var part = 0; part < export.Parts; part++) file.Append(Encoding.UTF8.GetString((await privacy.GetExportPart(new() { Id = export.Id, Part = part })).Content));
        Assert.Contains("\"kept_until\": \"20", file.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(subject, file.ToString(), StringComparison.Ordinal);

        await DeleteAsync(phone);
        Assert.Equal(0L, await RowsAsync(subject));
        Assert.False((await world.SignInAsync(await world.SignInRequestAsync(Apple, subject))).Found);
        using var next = await world.PlayerAsync();
        await next.LinkAsync(Apple, subject); // free at once
    }

    /// <summary>The days run out while the owner signs in on one server and somebody else links the login on another.</summary>
    [Fact]
    public async Task OneWins()
    {
        await using var second = await TestServer.StartAsync(Database, world.Log, world.Provider.Settings);
        var ends = new List<bool>();
        for (var round = 0; round < 12; round++)
        {
            var (first, subject) = await world.LinkedAsync();
            using var owner = first;
            await owner.UnlinkAsync(Apple, await owner.ProveAsync(Apple, subject));
            using var other = await world.PlayerAsync(on: second);
            var signIn = await world.SignInRequestAsync(Apple, subject);
            var link = new LinkRequest { RequestId = Guid.NewGuid(), Login = await other.ProveAsync(Apple, subject) };
            await EndsInAsync(subject, $"{round * 4} milliseconds");
            var (opens, linked) = (world.SignInAsync(signIn), Record.ExceptionAsync(async () => await other.Links.Link(link)));
            var (found, refused) = ((await opens).Found, await linked);
            if (refused != null) Assert.Equal(LinkingErrorCodes.LoginTaken, Assert.IsType<RpcException>(refused).Status.Detail);
            Assert.False(found && refused == null);
            // Whoever won has it, linked and alone. If the link came a moment too early and the owner a moment too late, nobody has.
            Assert.Equal(found || refused == null ? 1L : 0L,
                await ScalarAsync<long>(Database, "SELECT count(*) FROM account_links WHERE subject = @subject AND kept_until IS NULL AND player_id = @me", ("subject", subject), ("me", found ? owner.Id : other.Id)));
            ends.Add(found);
        }

        // The two orders in which they can meet at the row. The owner began in time, and holds it.
        foreach (var ownerFirst in new[] { true, false })
        {
            var (first, subject) = await world.LinkedAsync();
            using var owner = first;
            await owner.UnlinkAsync(Apple, await owner.ProveAsync(Apple, subject));
            using var other = await world.PlayerAsync(on: second);
            await using var held = await ChoicePhones.HoldAsync(Database);
            if (ownerFirst)
            {
                // To the one who links the days are over. It waits for the row, and then sees that it is linked again.
                await EndsInAsync(subject, "0");
                await held.RunAsync("UPDATE account_links SET off_no = NULL, kept_until = NULL WHERE subject = @subject", ("subject", subject));
                var link = Record.ExceptionAsync(() => other.LinkAsync(Apple, subject));
                await held.UntilWaitingAsync(1);
                await held.CommitAsync();
                Assert.Equal(LinkingErrorCodes.LoginTaken, Assert.IsType<RpcException>(await link).Status.Detail);
                Assert.True(Of(await owner.LookAsync(), Apple).IsLinked);
            }
            else
            {
                // The owner is in time by their own clock, and somebody else has it already. Nothing of the sign-in stays.
                await held.RunAsync("DELETE FROM account_links WHERE subject = @subject", ("subject", subject));
                await held.RunAsync("INSERT INTO account_links (player_id, provider, subject) VALUES (@me, 'apple', @subject)", ("me", other.Id), ("subject", subject));
                var opens = world.SignInAsync(await world.SignInRequestAsync(Apple, subject));
                await held.UntilWaitingAsync(1);
                await held.CommitAsync();
                Assert.False((await opens).Found);
                Assert.Empty((await owner.LookAsync()).OtherPhones);
            }
        }
    }

    /// <summary>It runs out, so an account that had nothing else would be lost with it.</summary>
    [Fact]
    public async Task AKeptLoginIsNotTheLastWayIn()
    {
        var (phone, _) = await world.LinkedAsync();
        using var other = phone;
        Assert.Equal(PostgresErrorCodes.RestrictViolation, (await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(Database,
            "WITH gone AS (DELETE FROM logins WHERE player_id = @me) UPDATE account_links SET off_no = nextval('link_order'), kept_until = now() + interval '1 day' WHERE player_id = @me",
            ("me", other.Id)))).SqlState);
        await other.IsInAsync();
    }

    /// <summary>A config from before the value. Without a way back a thief could take the login off for good, so it stays on.</summary>
    [Fact]
    public async Task WithoutTheDaysNothingIsTakenOff()
    {
        await using var server = await world.StartAsync();
        var (first, subject) = await world.LinkedAsync(on: server);
        using var phone = first;
        using var scope = server.Services.CreateScope();
        server.Services.GetRequiredService<PrivacyKnobs>().Terms = scope.ServiceProvider.GetRequiredService<PrivacyTerms>() with { LinkWayBack = null };
        await Refusal.IsAsync(StatusCode.FailedPrecondition, PrivacyErrorCodes.Closed, async () => await phone.UnlinkAsync(Apple, await phone.ProveAsync(Apple, subject)));
        Assert.True(Of(await phone.LookAsync(), Apple).IsLinked);
        using var there = await world.SignInAsync(Apple, subject, server);
        Assert.Equal(phone.Id, there.Id);
    }

    private static async Task SeenAsync(params LinkPhone[] phones)
    {
        foreach (var phone in phones) await phone.Links.SeeNews(new() { RequestId = Guid.NewGuid(), UpTo = long.MaxValue });
    }

    private static async Task DeleteAsync(LinkPhone phone)
    {
        var privacy = phone.Client.Service<IPrivacyService>();
        await privacy.DeleteAccount(new() { RequestId = Guid.NewGuid(), Choice = DeletionChoice.Now, Seen = await privacy.GetDeletionWarning(new() { Choice = DeletionChoice.Now }) });
    }

    private static LinkInfo Of(LinksInfo info, LoginProvider provider) => Assert.Single(info.Providers, one => one.Provider == provider);

    private static IEnumerable<(LinkNewsKind, LoginProvider)> NewsOf(LinksInfo info) => info.News.Select(news => (news.Kind, news.Provider));

    private Task EndsInAsync(string subject, string time) => ExecuteAsync(Database,
        "UPDATE account_links SET kept_until = clock_timestamp() + @time::interval WHERE subject = @subject AND kept_until IS NOT NULL", ("subject", subject), ("time", time));

    private Task<long> RowsAsync(string subject) => ScalarAsync<long>(Database, "SELECT count(*) FROM account_links WHERE subject = @subject", ("subject", subject));
}
