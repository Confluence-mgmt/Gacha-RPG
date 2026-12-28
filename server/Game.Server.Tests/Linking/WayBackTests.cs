using System.Text;
using Game.Contracts;
using Game.Server.Data;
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
        Assert.False(Of(off, Apple).IsLinked);
        // The player sees that there is a way back, and until when.
        var days = DateTimeOffset.FromUnixTimeMilliseconds(Assert.NotNull(KeptOf(off, Apple))) - DateTimeOffset.UtcNow;
        Assert.InRange(days.TotalDays, 13.9, 14.1);
        Assert.Equal(KeptOf(off, Apple), off.LinkWaitsUntilMs);
        await SeenAsync(one, two);

        // Up to the last hour.
        await EndsInAsync(subject, "1 hour");
        using var back = await world.SignInAsync(Apple, subject);
        Assert.Equal(one.Id, back.Id);
        foreach (var phone in new[] { one, two })
        {
            var info = await phone.LookAsync();
            Assert.Equal([(LinkNewsKind.Linked, Apple), (LinkNewsKind.PhoneAdded, Apple)], NewsOf(info));
            Assert.Equal((true, null, null), (Of(info, Apple).IsLinked, KeptOf(info, Apple), info.LinkWaitsUntilMs));
            // Before the tap it says how long it would be kept.
            var would = DateTimeOffset.FromUnixTimeMilliseconds(Assert.Single(info.Logins).KeptUntilMs!.Value) - DateTimeOffset.UtcNow;
            Assert.InRange(would.TotalDays, 13.9, 14.1);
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
        Assert.Empty((await owner.LookAsync()).Logins);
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
    /// Somebody has the open phone and can open the window of Apple there. They take the login off, link their own one and sign out all others.
    /// </summary>
    [Theory]
    [InlineData(Apple, false, false)]
    [InlineData(Google, false, false)]
    [InlineData(Google, true, false)] // linked their own one first
    [InlineData(Google, true, true)] // and took it off again, so that it is hidden
    public async Task StolenPhone(LoginProvider theirs, bool first, bool hidden)
    {
        var (lost, subject) = await world.LinkedAsync();
        using var owners = lost;
        using var thief = await world.SignInAsync(Apple, subject);
        var own = LinkServer.NewSubject();
        if (first) await LinkOwnAsync();
        if (hidden) await thief.UnlinkAsync(Google, await thief.ProveAsync(Google, own));
        await thief.UnlinkAsync(Apple, await thief.ProveAsync(Apple, subject));
        if (!first) await LinkOwnAsync();
        await thief.SignOutOthersAsync();
        await owners.IsOutAsync();

        using var back = await world.SignInAsync(Apple, subject);
        Assert.Equal(owners.Id, back.Id);
        var info = await back.LookAsync();
        Assert.True(Of(info, Apple).IsLinked);
        // Two of one provider cannot be linked. The newer one makes room, and the new phone hears of it too.
        Assert.Equal(theirs == Apple ? [(LinkNewsKind.Unlinked, Apple)] : [], NewsOf(info));
        await back.SignOutOthersAsync();
        await thief.IsOutAsync();
        if (theirs == Google && !hidden) info = await back.UnlinkAsync(Google, await back.ProveAsync(Apple, subject));
        // The owner sees the thief's login, and that it opens the account for some days more.
        var kept = Assert.Single(info.Logins, one => !one.IsLinked);
        Assert.Equal((theirs, kept.KeptUntilMs), (kept.Provider, info.LinkWaitsUntilMs));

        // After them it opens nothing, and the owner is still in.
        await EndsInAsync(own, "0");
        Assert.False((await world.SignInAsync(await world.SignInRequestAsync(theirs, own))).Found);
        info = await back.LookAsync();
        Assert.Equal((Apple, true, null), (Assert.Single(info.Logins).Provider, info.Logins[0].IsLinked, info.LinkWaitsUntilMs));

        async Task LinkOwnAsync() => await thief.LinkAsync(theirs, own, await thief.ProveAsync(Apple, subject));
    }

    /// <summary>A thief who comes back again and again is ended by support. It is the only thing that is for good (ruling R93).</summary>
    [Fact]
    public async Task SupportEndsALoginForGood()
    {
        var (first, subject) = await world.LinkedAsync();
        using var owner = first;
        var own = LinkServer.NewSubject();
        await owner.LinkAsync(Google, own, await owner.ProveAsync(Apple, subject));
        await owner.UnlinkAsync(Google, await owner.ProveAsync(Apple, subject));
        using var thief = await world.SignInAsync(Google, own);
        await owner.UnlinkAsync(Google, await owner.ProveAsync(Apple, subject));
        var id = Assert.Single((await owner.LookAsync()).Logins, one => !one.IsLinked).Id;
        await SeenAsync(owner);

        var (second, _) = await world.LinkedAsync();
        using var stranger = second;
        Assert.False(await EndAsync(stranger, id)); // of another account
        Assert.True(await EndAsync(owner, id));
        Assert.False(await EndAsync(owner, id));
        Assert.Equal([(LinkNewsKind.Unlinked, Google)], NewsOf(await owner.LookAsync()));
        Assert.False((await world.SignInAsync(await world.SignInRequestAsync(Google, own))).Found);
        await owner.LinkAsync(Google, LinkServer.NewSubject(), await owner.ProveAsync(Apple, subject)); // and nothing waits any more

        async Task<bool> EndAsync(LinkPhone player, long login)
        {
            using var scope = world.Server.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<ChangeHandler>()
                .RunForJobAsync($"Test.EndLogin{Guid.NewGuid()}", DateOnly.FromDateTime(DateTime.UtcNow), player.Id, async (change, _) => await LinkDesk.EndForGoodAsync(change, login), default);
        }
    }

    /// <summary>
    /// Four ways in which a thief once shut the owner out for good (ruling R93). Whatever the thief does, a login that the owner still has
    /// opens the account for as long as the owner comes back within the days.
    /// </summary>
    [Theory]
    [InlineData("the later login taken off with the first")]
    [InlineData("the same once more after the owner came back")]
    [InlineData("a hidden login")]
    [InlineData("a login that stays linked while the owner changes theirs")]
    public async Task TheOwnerStaysTheOwner(string way)
    {
        var (first, apple) = await world.LinkedAsync();
        using var phone = first; // the thief has it from some moment on
        var (google, theirs) = (LinkServer.NewSubject(), LinkServer.NewSubject());
        switch (way)
        {
            case "the later login taken off with the first":
            case "the same once more after the owner came back":
                await phone.LinkAsync(Google, google, await phone.ProveAsync(Apple, apple));
                await phone.UnlinkAsync(Google, await phone.ProveAsync(Apple, apple));
                await phone.SignOutOthersAsync();
                await ComesBackAsync(Google, google);
                if (way.StartsWith("the later", StringComparison.Ordinal)) break;
                for (var again = 0; again < 3; again++)
                {
                    using var thief = await world.SignInAsync(Apple, apple); // that window still opens on the lost phone
                    await thief.UnlinkAsync(Google, await thief.ProveAsync(Apple, apple));
                    await thief.SignOutOthersAsync();
                    await ComesBackAsync(Google, google);
                }
                break;
            case "a hidden login":
                {
                    await phone.LinkAsync(Google, theirs, await phone.ProveAsync(Apple, apple));
                    await phone.UnlinkAsync(Google, await phone.ProveAsync(Google, theirs));
                    await phone.SignOutOthersAsync();
                    using var owner = await world.SignInAsync(Apple, apple);
                    // Nothing is laid over it in good faith.
                    await LinkRefusal.IsAsync(LinkingErrorCodes.KeptLogin, async () => await owner.LinkAsync(Google, google, await owner.ProveAsync(Apple, apple)));
                    await owner.UnlinkAsync(Apple, await owner.ProveAsync(Apple, apple));
                    await DaysGoByAsync(owner.Id, 13);
                    using var thief = await world.SignInAsync(Google, theirs);
                    await thief.SignOutOthersAsync();
                    await ComesBackAsync(Apple, apple);
                    break;
                }
            default:
                {
                    await phone.LinkAsync(Google, theirs, await phone.ProveAsync(Apple, apple));
                    using var owner = await world.SignInAsync(Apple, apple);
                    var next = LinkServer.NewSubject();
                    await owner.UnlinkAsync(Apple, await owner.ProveAsync(Apple, apple));
                    await owner.LinkAsync(Apple, next, await owner.ProveAsync(Apple, apple));
                    await DaysGoByAsync(owner.Id, 15);
                    for (var again = 0; again < 3; again++)
                    {
                        using var thief = await world.SignInAsync(Google, theirs);
                        await thief.UnlinkAsync(Apple, await thief.ProveAsync(Google, theirs));
                        await thief.SignOutOthersAsync();
                        await DaysGoByAsync(owner.Id, 13);
                        await ComesBackAsync(Apple, next);
                    }
                    break;
                }
        }

        async Task ComesBackAsync(LoginProvider provider, string subject)
        {
            using var owner = await world.SignInAsync(provider, subject);
            Assert.Equal(phone.Id, owner.Id);
            Assert.Contains(provider, (await owner.LookAsync()).Providers.Where(one => one.IsLinked).Select(one => one.Provider));
            await owner.SignOutOthersAsync();
        }
        Task DaysGoByAsync(Guid player, int days) => ExecuteAsync(Database,
            "UPDATE account_links SET kept_until = kept_until - make_interval(days => @days) WHERE player_id = @me", ("me", player), ("days", days));
    }

    /// <summary>
    /// A login that was taken off may be a hidden one of a thief. So nothing new is linked beside it without it, also not with a link, and
    /// the page says until when.
    /// </summary>
    [Fact]
    public async Task NothingIsLinkedBesideAKeptOneInSilence()
    {
        var (first, apple) = await world.LinkedAsync();
        using var phone = first;
        var (google, mine) = (LinkServer.NewSubject(), LinkServer.NewSubject());
        await phone.LinkAsync(Google, google, await phone.ProveAsync(Apple, apple));
        await phone.UnlinkAsync(Google, await phone.ProveAsync(Google, google));
        await KeptAsync(Google, mine, null);
        await KeptAsync(Google, mine, (Apple, apple)); // a link is not enough
        await KeptAsync(Google, mine, (Google, mine));

        // Two are kept, and one call can prove only one of them. The day is that of the first that runs out.
        var info = await phone.UnlinkAsync(Apple, await phone.ProveAsync(Apple, apple));
        Assert.Equal((2, KeptOf(info, Google)), (info.Logins.Length, info.LinkWaitsUntilMs));
        Assert.All(info.Logins, one => Assert.False(one.IsLinked));
        await KeptAsync(Google, mine, (Apple, apple));
        await KeptAsync(Google, mine, (Google, google));
        await EndsInAsync(google, "0");
        info = await phone.LookAsync();
        Assert.Equal(KeptOf(info, Apple), info.LinkWaitsUntilMs);
        await KeptAsync(Google, mine, null);
        // With a proof of the last one it goes.
        info = await phone.LinkAsync(Google, mine, await phone.ProveAsync(Apple, apple));
        Assert.Equal([(Apple, false), (Google, true)], info.Logins.Select(one => (one.Provider, one.IsLinked)));

        // The kept one comes back and takes nothing away of another provider.
        using var back = await world.SignInAsync(Apple, apple);
        Assert.Equal((phone.Id, 2), (back.Id, (await back.LookAsync()).Logins.Count(one => one.IsLinked)));

        // Of the same provider the newer one makes room, and comes back in the same way.
        var next = LinkServer.NewSubject();
        await back.UnlinkAsync(Apple, await back.ProveAsync(Apple, apple));
        await back.LinkAsync(Apple, next, await back.ProveAsync(Apple, apple));
        foreach (var one in new[] { apple, next, apple })
        {
            using var phoneOf = await world.SignInAsync(Apple, one);
            Assert.Equal(phone.Id, phoneOf.Id);
            Assert.Equal((one, 2L), (await ScalarAsync<string>(Database, "SELECT subject FROM account_links WHERE player_id = @me AND provider = 'apple' AND kept_until IS NULL", ("me", phone.Id)),
                await ScalarAsync<long>(Database, "SELECT count(*) FROM account_links WHERE player_id = @me AND provider = 'apple' AND (kept_until IS NULL OR kept_until > now() + interval '13 days')", ("me", phone.Id))));
        }

        async Task KeptAsync(LoginProvider provider, string subject, (LoginProvider Provider, string Subject)? confirm) =>
            await LinkRefusal.IsAsync(LinkingErrorCodes.KeptLogin, async () =>
                await phone.LinkAsync(provider, subject, confirm is { } proof ? await phone.ProveAsync(proof.Provider, proof.Subject) : null));
    }

    /// <summary>With three kept logins the page names the day on which all but one have run out: from then on the last one can be proven.</summary>
    [Fact]
    public async Task WithThreeKeptTheDayIsThatOfTheSecondLast()
    {
        var (first, apple) = await world.LinkedAsync();
        using var phone = first;
        var (google, next) = (LinkServer.NewSubject(), LinkServer.NewSubject());
        await phone.LinkAsync(Google, google, await phone.ProveAsync(Apple, apple));
        await phone.UnlinkAsync(Google, await phone.ProveAsync(Google, google));
        await phone.LinkAsync(Google, next, await phone.ProveAsync(Google, google));
        await phone.UnlinkAsync(Google, await phone.ProveAsync(Google, next));
        await phone.UnlinkAsync(Apple, await phone.ProveAsync(Apple, apple));
        foreach (var (subject, days) in new[] { (google, "9 days"), (next, "3 days"), (apple, "5 days") }) await EndsInAsync(subject, days);
        var info = await phone.LookAsync();
        Assert.Equal((3, KeptOf(info, Apple)), (info.Logins.Count(one => !one.IsLinked), info.LinkWaitsUntilMs));
    }

    /// <summary>The page shows one login, and another one is linked by the time of the tap. And only a link confirms, not a kept one.</summary>
    [Fact]
    public async Task TakesOffOnlyWhatWasShown()
    {
        var (first, apple) = await world.LinkedAsync();
        using var phone = first;
        var old = Assert.Single((await phone.LookAsync()).Logins).Id;
        await phone.UnlinkAsync(Apple, await phone.ProveAsync(Apple, apple));
        await LinkRefusal.IsAsync(LinkingErrorCodes.NeedsConfirm, async () => await phone.UnlinkAsync(Apple, await phone.ProveAsync(Apple, apple)));
        var next = LinkServer.NewSubject();
        var now = Assert.Single((await phone.LinkAsync(Apple, next, await phone.ProveAsync(Apple, apple))).Logins, one => one.IsLinked).Id;
        await LinkRefusal.IsAsync(LinkingErrorCodes.NotLinked, () => TakeOffAsync(old));
        Assert.True(Of(await phone.LookAsync(), Apple).IsLinked);
        await TakeOffAsync(now);
        Assert.False(Of(await phone.LookAsync(), Apple).IsLinked);

        async Task TakeOffAsync(long id) => await phone.Links.Unlink(new() { RequestId = Guid.NewGuid(), Provider = Apple, LoginId = id, Confirm = await phone.ProveAsync(Apple, next) });
    }

    /// <summary>The provider is switched off, and its kept login still stands in the way of a new one. So the page shows it.</summary>
    [Fact]
    public async Task AKeptLoginOfAClosedProviderIsShown()
    {
        var (first, subject) = await world.LinkedAsync(Google);
        using var phone = first;
        await phone.UnlinkAsync(Google, await phone.ProveAsync(Google, subject));
        await using var without = await TestServer.StartAsync(Database, world.Log, [.. world.Provider.Settings, ("Linking:Google:ClientIds", "")]);
        using var there = new LinkPhone(world, without, phone.Account);
        var info = await there.LookAsync();
        Assert.Equal((false, false), (Of(info, Google).IsLinked, Of(info, Google).IsOpen));
        Assert.Equal((Google, false), (Assert.Single(info.Logins).Provider, info.Logins[0].IsLinked));
        Assert.NotNull(info.LinkWaitsUntilMs);
        await LinkRefusal.IsAsync(LinkingErrorCodes.KeptLogin, () => there.LinkAsync(Apple, LinkServer.NewSubject()));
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

        await DeleteAsync(phone, DeletionChoice.AfterWait);
        await phone.GoesAsync();
        await phone.IsOutAsync();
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
            var (reply, refused) = (await opens, await linked);
            // The link may have been through before the sign-in began. Then the login opens the account that has it now.
            var found = reply.Session?.PlayerId == owner.Id;
            Assert.True(found || !reply.Found || (refused == null && reply.Session!.PlayerId == other.Id));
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
                await held.RunAsync("UPDATE account_links SET kept_until = NULL WHERE subject = @subject", ("subject", subject));
                var link = Record.ExceptionAsync(() => other.LinkAsync(Apple, subject));
                await held.UntilWaitingAsync(1);
                await held.CommitAsync();
                Assert.Equal(LinkingErrorCodes.LoginTaken, Assert.IsType<RpcException>(await link).Status.Detail);
                Assert.True(Of(await owner.LookAsync(), Apple).IsLinked);
            }
            else
            {
                // The owner is in time by their own clock, and somebody else has it already. Nothing of the sign-in stays.
                // First it waits for the owner's lock, past the look at whose login it is, and then for the row.
                var player = await ChoicePhones.HoldAsync(Database, owner.Id);
                var opens = world.SignInAsync(await world.SignInRequestAsync(Apple, subject));
                await held.UntilWaitingAsync(1);
                await held.RunAsync("DELETE FROM account_links WHERE subject = @subject", ("subject", subject));
                await held.RunAsync("INSERT INTO account_links (player_id, provider, subject) VALUES (@me, 'apple', @subject)", ("me", other.Id), ("subject", subject));
                await player.DisposeAsync();
                await UntilAtTheRowAsync();
                await held.CommitAsync();
                Assert.False((await opens).Found);
                Assert.Empty((await owner.LookAsync()).OtherPhones);
            }
        }

        async Task UntilAtTheRowAsync()
        {
            for (var i = 0; await ScalarAsync<long>(Database, "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock' AND query LIKE '%FROM account_links%FOR UPDATE%'") == 0; i++)
            {
                Assert.True(i < 400, "the sign-in does not wait for the row");
                await Task.Delay(10);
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
            "WITH gone AS (DELETE FROM logins WHERE player_id = @me) UPDATE account_links SET kept_until = now() + interval '1 day' WHERE player_id = @me",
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
        var info = await phone.LookAsync();
        Assert.Equal((true, null), (Of(info, Apple).IsLinked, Assert.Single(info.Logins).KeptUntilMs));
        using var there = await world.SignInAsync(Apple, subject, server);
        Assert.Equal(phone.Id, there.Id);
    }

    private static async Task SeenAsync(params LinkPhone[] phones)
    {
        foreach (var phone in phones) await phone.Links.SeeNews(new() { RequestId = Guid.NewGuid(), UpTo = long.MaxValue });
    }

    private static async Task DeleteAsync(LinkPhone phone, DeletionChoice choice = DeletionChoice.Now)
    {
        var privacy = phone.Client.Service<IPrivacyService>();
        await privacy.DeleteAccount(new() { RequestId = Guid.NewGuid(), Choice = choice, Seen = await privacy.GetDeletionWarning(new() { Choice = choice }) });
    }

    /// <summary>Until when the login of this provider that was taken off is kept.</summary>
    private static long? KeptOf(LinksInfo info, LoginProvider provider) => info.Logins.SingleOrDefault(one => !one.IsLinked && one.Provider == provider)?.KeptUntilMs;

    private static LinkInfo Of(LinksInfo info, LoginProvider provider) => Assert.Single(info.Providers, one => one.Provider == provider);

    private static IEnumerable<(LinkNewsKind, LoginProvider)> NewsOf(LinksInfo info) => info.News.Select(news => (news.Kind, news.Provider));

    private Task EndsInAsync(string subject, string time) => ExecuteAsync(Database,
        "UPDATE account_links SET kept_until = clock_timestamp() + @time::interval WHERE subject = @subject AND kept_until IS NOT NULL", ("subject", subject), ("time", time));

    private Task<long> RowsAsync(string subject) => ScalarAsync<long>(Database, "SELECT count(*) FROM account_links WHERE subject = @subject", ("subject", subject));
}
