using System.Text.Json.Nodes;
using Game.Contracts;
using Game.Server.LinkEnding;
using Game.Server.Tests.AccountChoice;
using Game.Server.Tests.Linking;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.LinkEnding;

/// <summary>What Apple says by itself. The web door for it comes with T-109, so these hand the text over where that door will.</summary>
public sealed partial class LinkEndingTests
{
    private const string Revoked = "consent-revoked", Deleted = "account-deleted";

    [Theory]
    [InlineData(true)] // "events" as the page shows it
    [InlineData(false)] // and as a text with that in it
    public async Task NoticesOfApple(bool asObject)
    {
        // The player ended it in the settings of the iPhone. The game account stays, and all its phones hear it.
        var (first, subject) = await world.LinkedAsync();
        using var one = first;
        using var two = await world.SignInAsync(Apple, subject);
        await SeenAsync(one, two);
        Assert.Equal(NoticeEnd.TakenOff, await TakeAsync(Says(Revoked, subject, asObject: asObject)));
        foreach (var phone in new[] { one, two })
        {
            var info = await phone.LookAsync();
            Assert.Equal((LinkNewsKind.EndedByProvider, Apple), Of(Assert.Single(info.News)));
            Assert.False(info.Providers.Single(provider => provider.Provider == Apple).IsLinked);
            Assert.False(info.OnlyThisPhone);
            Assert.False((await LookAsync(phone)).IsRunning);
            Assert.Empty((await LookAsync(phone)).LiveLinks); // Apple said itself that it is over
        }
        // Ruling R93: whoever takes it off, it stays a way back for the days. Else a thief ends it at Apple, and then deletes at once.
        Assert.Equal(PrivacyErrorCodes.HasLogin, (await WarningAsync(one, DeletionChoice.Now)).Refused);
        await two.SignOutOthersAsync();
        Assert.True((await two.LookAsync()).OnlyThisPhone); // it runs out, so: link another one
        using var back = await world.SignInAsync(Apple, subject);
        Assert.Equal(one.Id, back.Id);
        Assert.True((await back.LookAsync()).Logins.Single().IsLinked);
        Assert.Equal([Apple], (await LookAsync(back)).LiveLinks);

        // The account at Apple goes. Most likely nobody can prove this login again, so it keeps no new one out. But it is not final at once either.
        await SeenAsync(two, back);
        await back.SignOutOthersAsync();
        Assert.Equal(NoticeEnd.TakenOff, await TakeAsync(Says(Deleted, subject, asObject: asObject)));
        var now = await back.LookAsync();
        Assert.Equal((LinkNewsKind.EndedByProvider, Apple), Of(Assert.Single(now.News)));
        Assert.Equal((false, true, null), (Assert.Single(now.Logins).IsLinked, now.OnlyThisPhone, now.LinkWaitsUntilMs));
        Assert.Equal(PrivacyErrorCodes.HasLogin, (await WarningAsync(back, DeletionChoice.Now)).Refused);
        Assert.Equal(NoticeEnd.Nothing, await TakeAsync(Says(Deleted, subject)));
        Assert.Equal(NoticeEnd.Nothing, await TakeAsync(Says(Revoked, subject)));
        await back.IsInAsync();
        Assert.Empty((await LookAsync(back)).LiveLinks);
        var newer = LinkServer.NewSubject();
        Assert.False((await back.LinkAsync(Apple, newer)).OnlyThisPhone);
        // They thought better of it at Apple, and signed in: linked again, and the rules for a kept login count again too.
        using var again = await world.SignInAsync(Apple, subject);
        Assert.Equal(one.Id, again.Id);
        Assert.NotNull((await again.LookAsync()).LinkWaitsUntilMs);
        await LinkRefusal.IsAsync(LinkingErrorCodes.KeptLogin, () => again.LinkAsync(Google, LinkServer.NewSubject()));
    }

    /// <summary>Apple sends one after our own call too. It must not take off what the player may need to take the deletion back.</summary>
    [Fact]
    public async Task TheEchoOfOurOwnCallChangesNothing()
    {
        var apple = PretendPartner.Of(Server);
        var (first, subject) = await world.LinkedAsync();
        using var phone = first;
        await DeleteAsync(phone);
        await EndAsync(phone, apple.NewCode(subject));
        Assert.Equal(NoticeEnd.Nothing, await TakeAsync(Says(Revoked, subject)));
        var info = await phone.LookAsync();
        Assert.True(Assert.Single(info.Logins).IsLinked);
        Assert.Empty(info.News);
        await Privacy(phone).KeepAccount(new() { RequestId = Guid.NewGuid() });

        // Quicker than our own note: taken off, and it opens the account to the end all the same.
        await phone.ProveAsync(Apple, subject);
        using (await world.SignInAsync(Apple, subject)) await DeleteAsync(phone);
        Assert.Equal(NoticeEnd.TakenOff, await TakeAsync(Says(Revoked, subject)));
        await PassAsync(phone, days: 13);
        await ExecuteAsync(Database, "UPDATE account_links SET kept_until = now() - interval '1 day' WHERE player_id = @me", ("me", phone.Id));
        using var back = await world.SignInAsync(Apple, subject);
        Assert.Equal(phone.Id, back.Id);
    }

    /// <summary>Sent twice, the second one comes after the player has signed in again. It is about the time before.</summary>
    [Fact]
    public async Task OnceIsOnce()
    {
        var (first, subject) = await world.LinkedAsync();
        using var phone = first;
        var notice = Signed(await OfNowAsync(Says(Revoked, subject)));
        Assert.Equal(NoticeEnd.TakenOff, await TakeAsync(notice));
        using var back = await world.SignInAsync(Apple, subject);
        await SeenAsync(phone, back);
        Assert.Equal(NoticeEnd.Nothing, await TakeAsync(notice, forget: true)); // also where the store of requests knows nothing of it
        await Task.WhenAll(TakeAsync(notice), TakeAsync(notice));
        Assert.True(Assert.Single((await phone.LookAsync()).Logins).IsLinked);
        Assert.Empty((await phone.LookAsync()).News);
        // So old that nobody remembers: a person is told instead.
        Assert.Equal(NoticeEnd.TooOld, await TakeAsync(Says(Revoked, subject, DateTimeOffset.UtcNow.AddDays(-5.1))));
        Assert.Equal(NoticeEnd.TakenOff, await TakeAsync(Says(Revoked, subject, DateTimeOffset.UtcNow.AddDays(-4.9))));
        Assert.Contains(world.Log.Lines, line => line.StartsWith("Error A notice of Apple", StringComparison.Ordinal));
        Assert.DoesNotContain(world.Log.Lines, line => line.Contains(subject, StringComparison.Ordinal));
    }

    /// <summary>Notices and sign-ins overtake each other. Only what happened after the last sign-in ends anything, and only a later sign-in undoes it.</summary>
    [Theory]
    [InlineData(Revoked, false)]
    [InlineData(Deleted, false)]
    [InlineData(Revoked, true)] // in milliseconds
    public async Task WhatHappenedLastCounts(string kind, bool milliseconds)
    {
        // Two hours old, and the player has signed in since.
        var (first, subject) = await world.LinkedAsync();
        using var phone = first;
        Assert.Equal(NoticeEnd.Nothing, await TakeAsync(At(DateTimeOffset.UtcNow.AddHours(-2))));
        // Signed just now, and still about what was two hours ago.
        Assert.Equal(NoticeEnd.Nothing, await TakeAsync(At(DateTimeOffset.UtcNow.AddHours(-2), told: DateTimeOffset.UtcNow.AddSeconds(30))));
        Assert.True((await phone.LookAsync()).Logins.Single().IsLinked);
        Assert.Equal("Apple; Apple", Left((await WarningAsync(phone, DeletionChoice.AfterWait)).Running));

        // A sign-in is under way, and the notice is about something later: it goes on opening, but does not make the link live again.
        var waiting = await world.SignInRequestAsync(Apple, subject);
        Assert.Equal(NoticeEnd.TakenOff, await TakeAsync(At(DateTimeOffset.UtcNow.AddSeconds(60))));
        Assert.True((await world.SignInAsync(waiting)).Found);
        Assert.Equal("; ", Left(await LookAsync(phone)));
        var info = await phone.LookAsync();
        Assert.Equal(kind == Revoked, info.Logins.Single().IsLinked); // one whose account goes is not linked again: nobody could take it off
        if (kind == Deleted) Assert.True((await phone.LinkAsync(Apple, LinkServer.NewSubject())).Logins.Count(login => login.IsLinked) == 1);

        string At(DateTimeOffset at, DateTimeOffset? told = null)
        {
            var says = Says(kind, subject, told ?? at);
            says["events"]!["event_time"] = milliseconds ? at.ToUnixTimeMilliseconds() : at.ToUnixTimeSeconds();
            return Signed(says);
        }
    }

    /// <summary>
    /// A code that is worth nothing, or for which Apple is away, does not undo Apple's word that the account there goes. Else the login would keep
    /// every new one out once the deletion is taken back.
    /// </summary>
    [Fact]
    public async Task AWorthlessCodeUndoesNothing()
    {
        var apple = PretendPartner.Of(Server);
        var (first, subject) = await world.LinkedAsync();
        using var phone = first;
        Assert.Equal(NoticeEnd.TakenOff, await TakeAsync(Says(Deleted, subject)));
        await DeleteAsync(phone);
        await LinkRefusal.IsAsync(LinkingErrorCodes.NotProven, () => EndAsync(phone, "worthless"));
        apple.AtTrade = () => throw new HttpRequestException();
        try
        {
            await LinkRefusal.IsAsync(LinkingErrorCodes.ProviderAway, () => EndAsync(phone, apple.NewCode(subject)));
        }
        finally
        {
            apple.AtTrade = null;
        }
        Assert.Equal("; ", Left(await LookAsync(phone)));
        await Privacy(phone).KeepAccount(new() { RequestId = Guid.NewGuid() });
        Assert.Null((await phone.LookAsync()).LinkWaitsUntilMs);
        Assert.True((await phone.LinkAsync(Apple, LinkServer.NewSubject())).Providers.Single(one => one.Provider == Apple).IsLinked);
    }

    /// <summary>The player ends it in the settings, and some days later asks Apple to delete the whole account. The second one frees the place.</summary>
    [Fact]
    public async Task FirstRevokedThenDeleted()
    {
        var (first, subject) = await world.LinkedAsync();
        using var phone = first;
        Assert.Equal(NoticeEnd.TakenOff, await TakeAsync(Says(Revoked, subject)));
        var kept = (await phone.LookAsync()).Logins.Single().KeptUntilMs;
        await LinkRefusal.IsAsync(LinkingErrorCodes.KeptLogin, () => phone.LinkAsync(Apple, LinkServer.NewSubject()));
        Assert.Equal(NoticeEnd.TakenOff, await TakeAsync(Says(Deleted, subject)));
        Assert.Equal(kept, (await phone.LookAsync()).Logins.Single().KeptUntilMs);
        Assert.True((await phone.LinkAsync(Apple, LinkServer.NewSubject())).Providers.Single(one => one.Provider == Apple).IsLinked);
    }

    [Fact]
    public async Task WhateverIsNotApplesChangesNothing()
    {
        var (first, subject) = await world.LinkedAsync();
        using var phone = first;
        await SeenAsync(phone);
        var good = Signed(Says(Deleted, subject));
        using var stranger = new StandInKey("Apple-1"); // the name of a good key
        var bad = new List<string>
        {
            "", "x", "a.b.c", good[..^4], good + ".x.y", new('a', 9000),
            world.Provider.Token(Apple, Says(Deleted, subject), stranger),
            world.Provider.Token(Google, Says(Deleted, subject)),
            StandInProvider.Signed(new() { ["alg"] = "none" }, Says(Deleted, subject), _ => []),
            // A sign-in of the player that somebody found is no notice, whatever was put into it.
            world.Provider.Token(Apple, StandInProvider.Says(Apple, subject, "n")),
        };
        foreach (var spoil in new Action<JsonObject>[]
        {
            says => says["iss"] = "https://accounts.google.com", says => says["aud"] = "com.other.app", says => says["aud"] = new JsonArray(StandInProvider.AppleClient, "com.other.app"),
            says => says.Remove("iat"), says => says["iat"] = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds(), says => says["exp"] = DateTimeOffset.UtcNow.AddHours(-1).ToUnixTimeSeconds(),
            says => says["nonce"] = "n", says => says.Remove("jti"), says => says["jti"] = 5, says => says.Remove("events"), says => says["events"] = "no json", says => says["events"] = 7,
            says => says["events"] = new JsonArray(), says => says["events"] = new JsonObject { ["type"] = Deleted }, says => says["events"] = new JsonObject { ["type"] = Deleted, ["sub"] = 5 },
            says => says["events"] = new JsonObject { ["type"] = Deleted, ["sub"] = "a\nb" }, says => says["events"] = null,
        })
        {
            var says = Says(Deleted, subject);
            spoil(says);
            bad.Add(Signed(says));
        }
        foreach (var notice in bad) Assert.Equal((notice, NoticeEnd.NotApples), (notice, await TakeAsync(notice)));

        // Apple's, and nothing for us to do.
        foreach (var kind in new[] { "email-disabled", "email-enabled", "something-new" }) Assert.Equal(NoticeEnd.Nothing, await TakeAsync(Says(kind, subject)));
        Assert.Equal(NoticeEnd.Nothing, await TakeAsync(Says(Deleted, LinkServer.NewSubject())));
        var info = await phone.LookAsync();
        Assert.True(Assert.Single(info.Logins).IsLinked);
        Assert.Empty(info.News);

        // While Apple's keys cannot be had, nobody can say what it is. It is not taken for a forgery: the door makes Apple send it again.
        await using var server = await world.StartAsync();
        world.Provider.Trouble = http => { http.Response.StatusCode = 500; return Task.CompletedTask; };
        try
        {
            Assert.Equal(LinkingErrorCodes.ProviderAway, (await Assert.ThrowsAsync<Hosting.RefusedException>(() => TakeAsync(good, server))).Message);
        }
        finally
        {
            world.Provider.Trouble = null;
        }
        await OfNowAsync(Says(Deleted, subject));
        Assert.Equal(NoticeEnd.TakenOff, await TakeAsync(good));
    }

    private static JsonObject Says(string kind, string subject, DateTimeOffset? at = null, bool asObject = true)
    {
        var time = (at ?? DateTimeOffset.UtcNow.AddSeconds(-10)).ToUnixTimeSeconds();
        var events = new JsonObject { ["type"] = kind, ["sub"] = subject, ["event_time"] = time };
        return new()
        {
            ["iss"] = "https://appleid.apple.com",
            ["aud"] = StandInProvider.AppleClient,
            ["iat"] = time,
            ["jti"] = Guid.NewGuid().ToString("N"),
            ["events"] = asObject ? events : events.ToJsonString(),
        };
    }

    private string Signed(JsonObject says) => world.Provider.Token(Apple, says);

    /// <summary>Whoever it is about signed in for the last time before it. The tests are quicker than people.</summary>
    private async Task<JsonObject> OfNowAsync(JsonObject says)
    {
        var events = says["events"] is JsonObject inside ? inside : JsonNode.Parse((string)says["events"]!)!.AsObject();
        await ExecuteAsync(Database, "UPDATE account_links SET signed_in_at = least(signed_in_at, to_timestamp(@at) - interval '1 hour') WHERE subject = @subject",
            ("at", (double)(long)events["event_time"]!), ("subject", (string)events["sub"]!));
        return says;
    }

    private async Task<NoticeEnd> TakeAsync(JsonObject says) => await TakeAsync(Signed(await OfNowAsync(says)));

    private async Task<NoticeEnd> TakeAsync(string signed, TestServer? server = null, bool forget = false)
    {
        if (forget) await ExecuteAsync(Database, "DELETE FROM requests WHERE call LIKE 'Job:LinkEnding.%'");
        await using var scope = (server ?? Server).Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppleNotices>().TakeAsync(signed, default);
    }

    private static async Task SeenAsync(params LinkPhone[] phones)
    {
        foreach (var phone in phones) await phone.Links.SeeNews(new() { RequestId = Guid.NewGuid(), UpTo = long.MaxValue });
    }
}
