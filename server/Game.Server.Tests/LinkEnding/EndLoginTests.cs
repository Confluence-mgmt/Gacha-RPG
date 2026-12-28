using System.Text;
using Game.Contracts;
using Game.Server.LinkEnding;
using Game.Server.Linking;
using Game.Server.Tests.AccountChoice;
using Game.Server.Tests.Linking;
using Game.Server.Tests.Privacy;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.AccountChoice.ChoicePhones;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.LinkEnding;

/// <summary>What happens at Apple, or does not, and what the player is told of it.</summary>
public sealed partial class LinkEndingTests
{
    [Fact]
    public async Task RevokesAndKeepsNothing()
    {
        await using var server = await world.StartAsync();
        var apple = PretendPartner.Of(server);
        var (first, subject) = await world.LinkedAsync(on: server);
        using var phone = first;
        await phone.LinkAsync(Google, LinkServer.NewSubject(), await phone.ProveAsync(Apple, subject));
        // Nobody ends anything for an account that stays: a thief could do that to an owner who hears nothing of it.
        await RefusedAsync(PrivacyErrorCodes.NoDeletion, () => EndAsync(phone, apple.NewCode(subject)));

        var before = await WarningAsync(phone, DeletionChoice.AfterWait);
        Assert.Equal([Apple, Google], before.Running.LiveLinks); // before the yes
        Assert.Equal([Apple], before.Running.EndsWithCode); // nobody is there for Google
        var planned = await DeleteAsync(phone);
        Assert.Equal("Apple, Google; Apple", Left(planned));

        var code = apple.NewCode(subject);
        var request = new EndLoginRequest { RequestId = Guid.NewGuid(), Provider = Apple, Code = code };
        var ended = await Ending(phone).EndLogin(request);
        Assert.Equal([subject], apple.Ended);
        Assert.Equal(("Google; ", true, true), (Left(ended), ended.IsRunning, ended.CanTakeBack));
        // The answer got lost: the same again asks Apple nothing.
        Assert.Equivalent(ended, await Ending(phone).EndLogin(request), strict: true);
        Assert.Equal(1, apple.Asked);
        Assert.Equivalent(ended, await LookAsync(phone), strict: true);

        // Neither the code nor the token is anywhere, in no form.
        var token = Assert.Single(apple.Tokens);
        foreach (var secret in new[] { code, token })
        {
            foreach (var table in await AgeServiceTests.TablesAsync(server.Database)) Assert.False(await HoldsAsync(server.Database, table, secret), $"{table} holds it");
            Assert.DoesNotContain(world.Log.Lines, line => line.Contains(secret, StringComparison.Ordinal));
        }

        // Here it still opens the account, as long as that is there. Whoever signed in has a link at Apple again, and it is said.
        using var back = await world.SignInAsync(Apple, subject, server);
        Assert.Equal(phone.Id, back.Id);
        Assert.Equal([Apple, Google], (await LookAsync(back)).LiveLinks);
        await EndAsync(back, apple.NewCode(subject));
        Assert.Equal("Google; ", Left(await LookAsync(back)));
        Assert.Equal([subject, subject], apple.Ended);
        await GoesAsync(phone);
    }

    /// <summary>Apple is away, slow for ever, or says no. Or nobody can sign in there any more. The account goes on its day, and nothing says that the link ended.</summary>
    [Fact]
    public async Task DeletionNeverHangs()
    {
        await using var server = await world.StartAsync(("LinkEnding:PartnerSeconds", "1"));
        var apple = PretendPartner.Of(server);
        var never = new TaskCompletionSource();
        var firsts = new List<string>(); // whose code was never traded in time
        var troubles = new (string Code, Func<Task>? Trade, Func<Task>? Revoke)[]
        {
            (LinkingErrorCodes.ProviderAway, () => never.Task, null), // and does not heed its token
            (LinkingErrorCodes.ProviderAway, null, () => never.Task),
            (LinkingErrorCodes.ProviderAway, () => throw new HttpRequestException("secret text"), null),
            (LinkingErrorCodes.ProviderAway, null, () => throw new HttpRequestException("secret text")),
            (LinkingErrorCodes.ProviderAway, null, () => throw new TaskCanceledException("secret text")),
            (LinkingErrorCodes.NotProven, null, null), // a code that Apple does not know
        };
        foreach (var (refusal, trade, revoke) in troubles)
        {
            var (first, subject) = await world.LinkedAsync(on: server);
            using var phone = first;
            if (revoke == null) firsts.Add(subject);
            (apple.AtTrade, apple.AtRevoke) = (trade, revoke);
            var planned = await DeleteAsync(phone); // asks Apple nothing
            Assert.Equal((true, Apple), (planned.IsRunning, Assert.Single(planned.LiveLinks)));

            var begun = System.Diagnostics.Stopwatch.StartNew();
            var code = refusal == LinkingErrorCodes.NotProven ? "wrong" : apple.NewCode(subject);
            await LinkRefusal.IsAsync(refusal, () => EndAsync(phone, code));
            Assert.InRange(begun.Elapsed.TotalSeconds, 0, 6);
            var now = await LookAsync(phone);
            Assert.Equal(("Apple; Apple", true), (Left(now), now.IsRunning)); // by hand, or once more
            await GoesAsync(phone); // still with that trouble
            Assert.False(await HoldsAsync(server.Database, "account_links", subject));
        }
        Assert.DoesNotContain(world.Log.Lines, line => line.Contains("secret text", StringComparison.Ordinal));
        never.SetResult(); // now Apple answers the first code. The player was told that it did not work, so nothing goes on
        await Task.Delay(300);
        Assert.DoesNotContain(firsts, apple.Ended.Contains);
    }

    /// <summary>A code that belongs to another login ends nothing, and never makes the one of this account look ended.</summary>
    [Fact]
    public async Task OnlyTheOwnLoginEnds()
    {
        var apple = PretendPartner.Of(Server);
        var ((first, subject), (second, others)) = (await world.LinkedAsync(), await world.LinkedAsync());
        using var phone = first;
        using var other = second;
        await DeleteAsync(phone);
        foreach (var strange in new[] { others, LinkServer.NewSubject() }) await LinkRefusal.IsAsync(LinkingErrorCodes.NotLinked, () => EndAsync(phone, apple.NewCode(strange)));
        Assert.DoesNotContain(others, apple.Ended);
        Assert.Equal([Apple], (await LookAsync(phone)).LiveLinks);
        Assert.Equal([Apple], (await LookAsync(other)).LiveLinks);

        // With two of Apple, one taken off, a code ends only its own.
        await Privacy(phone).KeepAccount(new() { RequestId = Guid.NewGuid() });
        await phone.UnlinkAsync(Apple, await phone.ProveAsync(Apple, subject));
        var newer = LinkServer.NewSubject();
        await phone.LinkAsync(Apple, newer, await phone.ProveAsync(Apple, subject));
        await DeleteAsync(phone);
        Assert.Equal([Apple], (await EndAsync(phone, apple.NewCode(newer))).LiveLinks);
        Assert.Empty((await EndAsync(phone, apple.NewCode(subject))).LiveLinks);

        // Nobody for Google, nonsense, and a phone that is out.
        await LinkRefusal.IsAsync(LinkingErrorCodes.Off, async () =>
        {
            var (third, googles) = await world.LinkedAsync(Google);
            using var one = third;
            var planned = await DeleteAsync(one);
            Assert.Equal("Google; ", Left(planned));
            await Ending(one).EndLogin(new() { RequestId = Guid.NewGuid(), Provider = Google, Code = "code" });
        });
        foreach (var (provider, code) in new[] { (LoginProvider.None, "x"), ((LoginProvider)9, "x"), (Apple, ""), (Apple, null), (Apple, "a b"), (Apple, "é"), (Apple, new string('x', 2049)) })
            await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, async () => await Ending(phone).EndLogin(new() { RequestId = Guid.NewGuid(), Provider = provider, Code = code! }));
        using var there = await world.SignInAsync(Apple, newer);
        await there.SignOutOthersAsync();
        await Refusal.IsAsync(StatusCode.Unauthenticated, ErrorCodes.NotLoggedIn, () => EndAsync(phone, "x"));
    }

    /// <summary>The owner signs a lost phone out while Apple still thinks about what that phone sent. It writes nothing any more, and the link counts as alive.</summary>
    [Fact]
    public async Task ASignedOutPhoneNotesNothing()
    {
        var apple = PretendPartner.Of(Server);
        var (first, subject) = await world.LinkedAsync();
        using var lost = first;
        using var owner = await world.SignInAsync(Apple, subject);
        await DeleteAsync(lost);
        apple.AtRevoke = owner.SignOutOthersAsync;
        try
        {
            await Refusal.IsAsync(StatusCode.Unauthenticated, ErrorCodes.NotLoggedIn, () => EndAsync(lost, apple.NewCode(subject)));
        }
        finally
        {
            apple.AtRevoke = null;
        }
        Assert.Equal("Apple; Apple", Left(await LookAsync(owner)));
    }

    /// <summary>
    /// Whoever has a new code has opened Apple's window, and with that the link lives again. So every new code is traded, and when that fails
    /// nothing says any more that it ended.
    /// </summary>
    [Fact]
    public async Task ANewCodeIsAlwaysTraded()
    {
        var apple = PretendPartner.Of(Server);
        var (first, subject) = await world.LinkedAsync();
        using var phone = first;
        await DeleteAsync(phone);
        Assert.Equal("; ", Left(await EndAsync(phone, apple.NewCode(subject))));
        Assert.Equal("; ", Left(await EndAsync(phone, apple.NewCode(subject))));
        Assert.Equal(2, apple.Ended.Count(subject.Equals));
        foreach (var (trade, revoke) in new (Func<Task>?, Func<Task>?)[] { (() => throw new HttpRequestException(), null), (null, () => throw new HttpRequestException()), (null, null) })
        {
            Assert.Equal("; ", Left(await LookAsync(phone)));
            (apple.AtTrade, apple.AtRevoke) = (trade, revoke);
            try
            {
                await LinkRefusal.IsAsync((trade ?? revoke) is null ? LinkingErrorCodes.NotProven : LinkingErrorCodes.ProviderAway, () => EndAsync(phone, (trade ?? revoke) is null ? "too-old" : apple.NewCode(subject)));
            }
            finally
            {
                (apple.AtTrade, apple.AtRevoke) = (null, null);
            }
            Assert.Equal("Apple; Apple", Left(await LookAsync(phone)));
            await EndAsync(phone, apple.NewCode(subject));
        }
    }

    /// <summary>Somebody signs in between Apple's word that it ended and our note of it. That sign-in made it live again.</summary>
    [Fact]
    public async Task ASignInBeforeOurNote()
    {
        var apple = PretendPartner.Of(Server);
        var (first, subject) = await world.LinkedAsync();
        using var phone = first;
        await DeleteAsync(phone);
        apple.AtRevoke = async () => (await world.SignInAsync(Apple, subject)).Dispose();
        try
        {
            Assert.Equal("Apple; Apple", Left(await EndAsync(phone, apple.NewCode(subject))));
        }
        finally
        {
            apple.AtRevoke = null;
        }
    }

    /// <summary>Another account takes a login over that had run out, or support ends one: the account that had it still says that something may be left at Apple.</summary>
    [Fact]
    public async Task ALoginThatWentAnotherWayIsRemembered()
    {
        var ((first, subject), (second, others)) = (await world.LinkedAsync(), await world.LinkedAsync());
        using var one = first;
        using var two = second;
        await one.UnlinkAsync(Apple, await one.ProveAsync(Apple, subject));
        await ExecuteAsync(Database, "UPDATE account_links SET kept_until = now() WHERE player_id = @me", ("me", one.Id));
        using var taker = await world.PlayerAsync();
        await taker.LinkAsync(Apple, subject);
        await Server.Services.GetRequiredService<Game.Server.Data.ChangeHandler>().RunForJobAsync($"Test.EndForGood{Guid.NewGuid()}", DateOnly.FromDateTime(DateTime.UtcNow), two.Id,
            async (change, _) => await LinkDesk.EndForGoodAsync(change, (await two.LookAsync()).Logins.Single().Id), default);
        foreach (var phone in new[] { one, two })
        {
            Assert.Empty((await phone.LookAsync()).Logins);
            Assert.Equal("Apple; ", Left(await LookAsync(phone)));
        }
        Assert.Equal("Apple; Apple", Left(await LookAsync(taker)));
    }

    /// <summary>Of a login that ended at Apple and then ran out here, nothing is left to be told.</summary>
    [Fact]
    public async Task WhatEndedThereIsNotRemembered()
    {
        var (first, subject) = await world.LinkedAsync();
        using var phone = first;
        Assert.Equal(NoticeEnd.TakenOff, await TakeAsync(Says(Revoked, subject)));
        await ExecuteAsync(Database, "UPDATE account_links SET kept_until = now() WHERE player_id = @me", ("me", phone.Id));
        await Server.Services.GetRequiredService<LinkNumbersJob>().RunOnceAsync(default);
        Assert.Empty((await phone.LookAsync()).Logins);
        Assert.Equal("; ", Left(await LookAsync(phone)));
        Assert.True((await DeleteAsync(phone, DeletionChoice.Now)).IsDone);
    }

    [Fact]
    public async Task LoginIsFreeAgain()
    {
        var (first, subject) = await world.LinkedAsync();
        using var phone = first;
        var kept = LinkServer.NewSubject();
        await phone.LinkAsync(Google, kept, await phone.ProveAsync(Apple, subject));
        await phone.UnlinkAsync(Google, await phone.ProveAsync(Google, kept));
        await phone.Client.Service<ITestWalletService>().Trade(new() { RequestId = Guid.NewGuid(), Give = [new() { Item = "crystals", Count = 77 }] });
        await DeleteAsync(phone);
        await GoesAsync(phone);
        await NothingLeftAsync(phone.Id, subject, kept);

        foreach (var (provider, login) in new[] { (Apple, subject), (Google, kept) })
        {
            // It opens nothing, and the same phone or another one begins anew with it.
            Assert.False((await world.SignInAsync(await world.SignInRequestAsync(provider, login))).Found);
            using var next = provider == Apple ? await phone.LogInAsync() : await world.PlayerAsync();
            Assert.NotEqual(phone.Id, next.Id);
            await next.AnswerAgeAsync(1990);
            var info = await next.LinkAsync(provider, login);
            Assert.Equal((provider, true), (Assert.Single(info.Logins).Provider, info.Logins[0].IsLinked));
            Assert.Empty(info.News);
            Assert.False((await LookAsync(next)).IsRunning);
            Assert.Equal(0, (await next.Client.Service<IWalletService>().GetWallet()).CrystalsFree);
            using var there = await world.SignInAsync(provider, login);
            Assert.Equal(next.Id, there.Id);
        }
    }

    [Fact]
    public async Task AllPhonesKnow()
    {
        var (first, subject) = await world.LinkedAsync();
        using var asks = first;
        using var second = await world.SignInAsync(Apple, subject);
        using var third = await world.SignInAsync(Apple, subject);
        foreach (var phone in new[] { asks, second, third }) await phone.Links.SeeNews(new() { RequestId = Guid.NewGuid(), UpTo = long.MaxValue });

        var planned = await DeleteAsync(asks);
        foreach (var phone in new[] { second, third })
        {
            Assert.Equal((LinkNewsKind.DeletionPlanned, LoginProvider.None), Of(Assert.Single((await phone.LookAsync()).News)));
            Assert.Equivalent(planned, await LookAsync(phone), strict: true); // when, and that it can be taken back
        }
        Assert.Empty((await asks.LookAsync()).News); // it has the answer
        using var later = await world.SignInAsync(Apple, subject);
        Assert.True((await LookAsync(later)).IsRunning);

        // Any of them takes it back. Whoever has not read the news need not any more.
        await second.Links.SeeNews(new() { RequestId = Guid.NewGuid(), UpTo = long.MaxValue });
        await Privacy(second).KeepAccount(new() { RequestId = Guid.NewGuid() });
        foreach (var phone in new[] { asks, second, third, later })
        {
            Assert.DoesNotContain((await phone.LookAsync()).News, news => news.Kind == LinkNewsKind.DeletionPlanned);
            // Or a thief quietly keeps an account that the owner wanted gone.
            Assert.Equal(phone == second ? 0 : 1, (await phone.LookAsync()).News.Count(news => news is { Kind: LinkNewsKind.DeletionTakenBack, Provider: LoginProvider.None }));
            Assert.False((await LookAsync(phone)).IsRunning);
        }
        // A refused one is no news.
        await Assert.ThrowsAsync<RpcException>(() => DeleteAsync(asks, DeletionChoice.Now));
        Assert.DoesNotContain((await third.LookAsync()).News, news => news.Kind == LinkNewsKind.DeletionPlanned);
    }

    [Fact]
    public async Task ExportNamesTheLink()
    {
        var (first, apple) = await world.LinkedAsync();
        using var phone = first;
        var google = LinkServer.NewSubject();
        Assert.Equal([("apple", null)], await LinksInExportAsync());
        await phone.LinkAsync(Google, google, await phone.ProveAsync(Apple, apple));
        await phone.UnlinkAsync(Apple, await phone.ProveAsync(Apple, apple));
        var both = await LinksInExportAsync();
        Assert.Equal(["apple", "google"], both.Select(one => one.Provider));
        Assert.Equal((true, false), (both[0].Until != null, both[1].Until != null)); // taken off, and linked
        // Of one that is long gone it still says that something may be left there.
        await ExecuteAsync(Database, "UPDATE account_links SET kept_until = now() WHERE player_id = @me AND kept_until IS NOT NULL", ("me", phone.Id));
        await Server.Services.GetRequiredService<LinkNumbersJob>().RunOnceAsync(default);
        Assert.Equal([("google", null)], await LinksInExportAsync());
        Assert.Contains("\"link_left\"", await ExportAsync());

        async Task<(string Provider, string? Until)[]> LinksInExportAsync()
        {
            using var file = System.Text.Json.JsonDocument.Parse(await ExportAsync());
            var part = file.RootElement.GetProperty("parts").EnumerateArray().Single(one => one.GetProperty("name").GetString() == "account_links");
            return [.. part.GetProperty("entries").EnumerateArray().Select(one => (one.GetProperty("provider").GetString()!, one.GetProperty("kept_until").GetString()))];
        }
        async Task<string> ExportAsync()
        {
            await ExecuteAsync(Database, "DELETE FROM privacy_exports WHERE player_id = @me", ("me", phone.Id)); // the next one at once
            var export = await Privacy(phone).ExportData(new() { RequestId = Guid.NewGuid() });
            var file = new StringBuilder();
            for (var part = 0; part < export.Parts; part++) file.Append(Encoding.UTF8.GetString((await Privacy(phone).GetExportPart(new() { Id = export.Id, Part = part })).Content));
            foreach (var secret in new[] { apple, google }) Assert.DoesNotContain(secret, file.ToString());
            return file.ToString();
        }
    }

    /// <summary>
    /// Somebody takes over a login that has run out while the account that had it goes. What is written down about it goes too, whoever is first.
    /// </summary>
    [Fact]
    public async Task ALoginThatIsTakenOverWhileItsAccountGoes()
    {
        var (first, subject) = await world.LinkedAsync();
        using var phone = first;
        await phone.UnlinkAsync(Apple, await phone.ProveAsync(Apple, subject));
        await ExecuteAsync(Database, "UPDATE account_links SET kept_until = now() WHERE player_id = @me", ("me", phone.Id));
        await using var held = await HoldAsync(Database);
        await held.RunAsync("DELETE FROM account_links WHERE player_id = @me", ("me", phone.Id)); // the other account is at it, and has not committed
        await held.RunAsync("INSERT INTO link_left VALUES (@me, 'apple')", ("me", phone.Id));
        var going = DeleteAsync(phone, DeletionChoice.Now);
        await held.UntilWaitingAsync(1);
        await held.CommitAsync();
        Assert.True((await going).IsDone);
        await NothingLeftAsync(phone.Id, subject);
    }

    /// <summary>The job tidies up what runs out while somebody asks for the deletion. Either it is gone before, or it is held.</summary>
    [Fact]
    public async Task TheJobTakesNothingThatADeletionHolds()
    {
        var (first, subject) = await world.LinkedAsync();
        using var phone = first;
        await phone.UnlinkAsync(Apple, await phone.ProveAsync(Apple, subject));
        await using var held = await HoldAsync(Database, phone.Id);
        // Asked for while it still opened the account, and not committed yet.
        await held.RunAsync("INSERT INTO privacy_deletions (player_id, ends_at, latest_at, is_final) VALUES (@me, now() + interval '14 days', now() + interval '14 days', false)", ("me", phone.Id));
        await ExecuteAsync(Database, "UPDATE account_links SET kept_until = clock_timestamp() + interval '20 milliseconds' WHERE player_id = @me", ("me", phone.Id));
        await Task.Delay(60);
        await Server.Services.GetRequiredService<LinkNumbersJob>().RunOnceAsync(default); // it waits for nobody
        await held.CommitAsync();
        await Server.Services.GetRequiredService<LinkNumbersJob>().RunOnceAsync(default);
        using var back = await world.SignInAsync(Apple, subject);
        Assert.Equal(phone.Id, back.Id);
    }

    /// <summary>No server of today has a partner. Then everything is ended by hand, and nothing says otherwise.</summary>
    [Fact]
    public void OnlyTheTestsHaveAPartner() =>
        Assert.DoesNotContain(typeof(ILinkPartner).Assembly.GetTypes(), type => type is { IsClass: true } && type.IsAssignableTo(typeof(ILinkPartner)));

    /// <summary>What may be left there, and then what a code can end.</summary>
    private static string Left(DeletionInfo deletion) => $"{string.Join(", ", deletion.LiveLinks)}; {string.Join(", ", deletion.EndsWithCode)}";

    private static ILinkEndingService Ending(LinkPhone phone) => phone.Client.Service<ILinkEndingService>();

    private static async Task<DeletionInfo> EndAsync(LinkPhone phone, string code) => await Ending(phone).EndLogin(new() { RequestId = Guid.NewGuid(), Provider = Apple, Code = code });

    private static Task RefusedAsync(string code, Func<Task> call) => Refusal.IsAsync(StatusCode.FailedPrecondition, code, call);

    private static (LinkNewsKind, LoginProvider) Of(LinkNews news) => (news.Kind, news.Provider);
}
