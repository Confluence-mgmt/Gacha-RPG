using System.Text;
using Game.Config;
using Game.Contracts;
using Game.Server.AccountChoice;
using Game.Server.Arena;
using Game.Server.Battles;
using Game.Server.Box;
using Game.Server.Equipment;
using Game.Server.Growth;
using Game.Server.Privacy;
using Game.Server.Tests.Linking;
using Game.Server.Tests.Privacy;
using Game.Server.Tests.Wiring;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.AccountChoice.ChoicePhones;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.AccountChoice;

[Collection(ServerTests.Name)]
public sealed class AccountChoiceTests(LinkServer world) : IClassFixture<LinkServer>
{
    private TestServer Server => world.Server;

    private string Database => Server.Database;

    [Fact]
    public async Task ShowsBoth()
    {
        var (theirs, subject) = await world.LinkedAsync();
        using var other = theirs;
        using var mine = await world.PlayerAsync();
        await other.HasAsync(300, 40, "u01", "u02", "u04", "u05", "u06", "u06");
        await mine.HasAsync(0, 7, "u02");
        var foreign = await other.ProveAsync(Apple, subject);
        await ExecuteAsync(Database, "UPDATE players SET rank = 17 WHERE id = @me", ("me", other.Id));
        await ExecuteAsync(Database, "UPDATE units SET level = CASE unit WHEN 'u06' THEN 60 WHEN 'u04' THEN 50 WHEN 'u01' THEN 1 ELSE 30 END WHERE player_id = @me", ("me", other.Id));
        await ExecuteAsync(Database, "UPDATE logins SET session_expires_at = '2026-01-03 00:00Z' WHERE player_id = @me", ("me", other.Id));
        await ExecuteAsync(Database, "DELETE FROM friend_books WHERE player_id = @me", ("me", other.Id));

        // Nothing without a sign-in that is good, for this account and for this call.
        var forged = await mine.LookRequestAsync(LinkServer.NewSubject());
        forged.Login.Token = world.Provider.Token(Apple, subject, new() { Number = "x", Nonce = "y" });
        await LinkRefusal.IsAsync(LinkingErrorCodes.NotProven, async () => await mine.Choices().Look(forged));
        await LinkRefusal.IsAsync(LinkingErrorCodes.NumberOver, async () => await mine.Choices().Look(new() { RequestId = Guid.NewGuid(), Login = foreign }));

        var request = await mine.LookRequestAsync(subject);
        var both = await mine.Choices().Look(request);
        Assert.Equal((LoginOpens.OtherAccount, false), (both.Opens, both.MakesOtherYounger));
        Assert.InRange(both.EndsAtMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), 1, 600_000);
        var (left, right) = (both.Mine!, both.Other!);
        Assert.Equal((17, 300L, 40L, 0L, true), (right.Rank, right.CrystalsPaid, right.CrystalsFree, right.CrystalsOwed, right.HasBought));
        Assert.Equal(4, right.Units.Length); // one kind once, and the weakest is left out
        Assert.Equal([("u06", 60), ("u04", 50)], right.Units.Take(2).Select(unit => (unit.Unit, unit.Level)));
        Assert.DoesNotContain(right.Units, unit => unit.Unit == "u01");
        Assert.Equal(new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds(), right.LastPlayedMs);
        Assert.Equal([Apple], right.Linked);
        Assert.Equal((1, 0L, 7L, false), (left.Rank, left.CrystalsPaid, left.CrystalsFree, left.HasBought));
        Assert.Equal(["u02"], left.Units.Select(unit => unit.Unit));
        Assert.Empty(left.Linked);
        Assert.InRange(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - left.LastPlayedMs!.Value, -5_000, 600_000);
        Assert.NotEqual(left.Tag, right.Tag);
        Assert.Equal((null, null), (left.DeletedAtMs, right.DeletedAtMs));

        // A repeat shows how it is now, under the same choice.
        await ExecuteAsync(Database, "UPDATE players SET rank = 18 WHERE id = @me", ("me", other.Id));
        var again = await mine.Choices().Look(request);
        Assert.Equal((both.ChoiceId, 18), (again.ChoiceId, again.Other!.Rank));

        // What is stored about it names neither the login nor what the other account has.
        var stored = await ScalarAsync<byte[]>(Database, "SELECT answer FROM requests WHERE player_id = @me AND request_id = @id", ("me", mine.Id), ("id", request.RequestId));
        Assert.DoesNotContain("u06", Encoding.Latin1.GetString(stored), StringComparison.Ordinal);
        Assert.DoesNotContain(await RowsAboutAsync(Database, mine.Id), row => row.Contains(subject, StringComparison.Ordinal));
    }

    /// <summary>What they wear counts too: an item puts the second one first.</summary>
    [Fact]
    public async Task StrongestWithWhatTheyWear()
    {
        const string Spear = "eq_clapper_spear";
        await using var server = await world.StartAsync(RealSeamsFeature.Setting); // the numbers of /config, not those of the doubles
        var (theirs, subject) = await world.LinkedAsync(on: server);
        using var other = theirs;
        using var mine = await world.PlayerAsync(on: server);
        long worth;
        (string Unit, int Level, long Power) first, second;
        await using (var scope = server.Services.CreateAsyncScope())
        {
            var (config, fighters) = (scope.ServiceProvider.GetRequiredService<GameConfig>(), scope.ServiceProvider.GetRequiredService<Fighters>());
            var power = ArenaTerms.From(config).Terms!.Power;
            long Of(string unit, int level, params OwnedItem[] worn) =>
                power.Of([fighters.Make(config, new(1, unit, new(UnitTier.Star5, level, 0, 0, 0, new(0, 0, 0))), worn, null, 0, 0)]);
            worth = Of("u01", 40, new OwnedItem(1, Spear, new(10, 0), Worn: new(1, 0))) - Of("u01", 40);
            var all = Enumerable.Range(30, 30).SelectMany(level => new[] { "u01", "u02", "u04" }.Select(unit => (Unit: unit, Level: level, Power: Of(unit, level)))).ToArray();
            (first, second) = all.SelectMany(a => all.Select(b => (a, b))).First(pair => pair.a.Unit != pair.b.Unit && pair.a.Power > pair.b.Power && pair.a.Power - pair.b.Power < worth);
        }
        await other.HasAsync(0, 0, first.Unit, second.Unit);
        foreach (var one in new[] { first, second })
            await ExecuteAsync(server.Database, "UPDATE units SET level = @level, tier = 2 WHERE player_id = @me AND unit = @unit", ("me", other.Id), ("unit", one.Unit), ("level", one.Level));
        Assert.Equal([first.Unit, second.Unit], (await mine.LookAtBothAsync(subject)).Other!.Units.Select(unit => unit.Unit));

        await ExecuteAsync(server.Database, "INSERT INTO equipment (player_id, id, item, level, breaks, worn_by, worn_slot) SELECT @me, 900000001, @item, 10, 0, id, 0 FROM units WHERE player_id = @me AND unit = @unit",
            ("me", other.Id), ("item", Spear), ("unit", second.Unit));
        Assert.Equal([second.Unit, first.Unit], (await mine.LookAtBothAsync(subject)).Other!.Units.Select(unit => unit.Unit));
    }

    [Fact]
    public async Task NothingToChoose()
    {
        var (first, subject) = await world.LinkedAsync();
        using var mine = first;
        var own = await mine.LookAtBothAsync(subject);
        Assert.Equal((LoginOpens.ThisAccount, Guid.Empty, null, null), (own.Opens, own.ChoiceId, own.Mine, own.Other));
        var free = await mine.LookAtBothAsync(LinkServer.NewSubject(), Google);
        Assert.Equal((LoginOpens.Nothing, Guid.Empty, null, null), (free.Opens, free.ChoiceId, free.Mine, free.Other));
        Assert.Equal(0L, await ChoicesOfAsync(mine));
    }

    [Fact]
    public async Task NothingMovesOrMerges()
    {
        var (theirs, subject) = await world.LinkedAsync();
        using var other = theirs;
        using var mine = await world.PlayerAsync();
        await other.HasAsync(300, 40, "u01", "u02");
        await mine.HasAsync(120, 7, "u02", "u04");
        await mine.LinkAsync(Google, LinkServer.NewSubject());
        var before = await RowsAboutAsync(Database, mine.Id, other.Id);

        using var phone = await mine.GoOnAsync(world, (await mine.LookAtBothAsync(subject)).ChoiceId);
        Assert.Equal(other.Id, phone.Id);
        await phone.IsInAsync();
        var after = await RowsAboutAsync(Database, mine.Id, other.Id);
        Assert.Empty(before.Except(after)); // every row of both is there as it was
        Assert.Equal(["link_news", "link_numbers", "logins", "requests", "requests"], after.Except(before).Select(row => row.Split(':')[0]).Order(StringComparer.Ordinal));
        Assert.Contains(other.Id.ToString(), after.Except(before).Single(row => row.StartsWith("logins:", StringComparison.Ordinal)), StringComparison.Ordinal);

        // The other phone hears of it, and the own account does not.
        Assert.Equal([(LinkNewsKind.PhoneAdded, Apple)], (await other.LookAsync()).News.Select(news => (news.Kind, news.Provider)));
        Assert.Empty((await mine.LookAsync()).News);
        await other.IsInAsync();
    }

    [Fact]
    public async Task DoingNothingIsSafe()
    {
        var (theirs, subject) = await world.LinkedAsync();
        using var other = theirs;
        using var mine = await world.PlayerAsync();
        await mine.HasAsync(120, 7, "u02");
        var before = await RowsAboutAsync(Database, mine.Id, other.Id);
        var both = await mine.LookAtBothAsync(subject);
        var after = await RowsAboutAsync(Database, mine.Id, other.Id);
        Assert.Empty(before.Except(after));
        Assert.Equal(["account_choices", "link_numbers", "requests"], after.Except(before).Select(row => row.Split(':')[0]).Order(StringComparer.Ordinal));

        // The app was closed: it goes by itself, and the other one that is still open does not.
        using var second = await world.PlayerAsync();
        await second.LookAtBothAsync(subject);
        await ExpireAsync(both.ChoiceId);
        await Server.Services.GetRequiredService<ChoicesJob>().RunOnceAsync(default);
        Assert.Equal((0L, 1L), (await ChoicesOfAsync(mine), await ChoicesOfAsync(second)));
        await mine.IsInAsync();
        await other.IsInAsync();
        Assert.Empty((await other.LookAsync()).News);
    }

    [Fact]
    public async Task OnlyWhatWasShown()
    {
        var (theirs, subject) = await world.LinkedAsync();
        using var other = theirs;
        using var mine = await world.PlayerAsync();
        var shown = await mine.LookAtBothAsync(subject);

        // Another phone of the same account, and another account, cannot use it.
        var google = LinkServer.NewSubject();
        await mine.LinkAsync(Google, google);
        using var tablet = await world.SignInAsync(Google, google);
        using var stranger = await world.PlayerAsync();
        foreach (var phone in new[] { tablet, stranger }) await IsOverAsync(phone, shown.ChoiceId);
        await IsOverAsync(mine, Guid.NewGuid());

        // The login changes hands. Nobody gets into either account, and a new look shows the new one.
        await other.LinkAsync(Google, LinkServer.NewSubject(), await other.ProveAsync(Apple, subject));
        await other.UnlinkAsync(Apple, await other.ProveAsync(Apple, subject));
        await IsChangedAsync(mine, shown.ChoiceId);
        using var next = await world.PlayerAsync();
        await ExecuteAsync(Database, "UPDATE players SET rank = 23 WHERE id = @me", ("me", next.Id));
        await next.LinkAsync(Apple, subject);
        await IsChangedAsync(mine, shown.ChoiceId);
        // Another login of the same maker in its place is not the one that was proven.
        await other.LinkAsync(Apple, LinkServer.NewSubject(), await other.ProveAsync(Google, await SubjectAsync(other, "google")));
        await IsChangedAsync(mine, shown.ChoiceId);
        Assert.Equal((1L, 1L), (await PhonesAsync(other), await PhonesAsync(next)));
        var anew = await mine.LookAtBothAsync(subject);
        Assert.Equal(23, anew.Other!.Rank);

        // Only the newest look counts, for some minutes and for one switch.
        await IsOverAsync(mine, shown.ChoiceId);
        await ExpireAsync(anew.ChoiceId);
        await IsOverAsync(mine, anew.ChoiceId);
        var last = await mine.LookAtBothAsync(subject);
        using var switched = await mine.GoOnAsync(world, last.ChoiceId);
        Assert.Equal(next.Id, switched.Id);
        await IsOverAsync(mine, last.ChoiceId);
        // A look at something else ends the one before.
        var old = await mine.LookAtBothAsync(subject);
        await mine.LookAtBothAsync(LinkServer.NewSubject());
        await IsOverAsync(mine, old.ChoiceId);
        Assert.Equal((1L, 2L), (await PhonesAsync(other), await PhonesAsync(next)));
    }

    /// <summary>It changes hands, or the phone is signed out, while the choice waits for the locks.</summary>
    [Fact]
    public async Task WhatHappensWhileItWaitsCounts()
    {
        var (theirs, subject) = await world.LinkedAsync();
        using var other = theirs;
        using var mine = await world.PlayerAsync();
        var shown = await mine.LookAtBothAsync(subject);
        await using (var held = await HoldAsync(Database, other.Id))
        {
            var going = Record.ExceptionAsync(async () => await mine.Choices().GoOn(GoOnRequest(shown.ChoiceId)));
            await held.UntilWaitingAsync(1);
            await held.RunAsync("DELETE FROM account_links WHERE player_id = @me", ("me", other.Id));
            await held.CommitAsync();
            Assert.Equal(AccountChoiceErrorCodes.Changed, Assert.IsType<RpcException>(await going).Status.Detail);
        }
        await other.LinkAsync(Apple, subject);
        shown = await mine.LookAtBothAsync(subject);
        await using (var held = await HoldAsync(Database, mine.Id))
        {
            var going = Record.ExceptionAsync(async () => await mine.Choices().GoOn(GoOnRequest(shown.ChoiceId)));
            await held.UntilWaitingAsync(1);
            await held.RunAsync("UPDATE logins SET session_expires_at = now() WHERE player_id = @me", ("me", mine.Id));
            await held.CommitAsync();
            Assert.Equal(ErrorCodes.NotLoggedIn, Assert.IsType<RpcException>(await going).Status.Detail);
        }
        Assert.Equal(1L, await PhonesAsync(other));

        // Two looks: while they wait the login goes to an account that they did not lock.
        using var third = await world.PlayerAsync();
        using var again = await mine.LogInAsync();
        var request = await again.LookRequestAsync(subject);
        await using (var held = await HoldAsync(Database, other.Id))
        {
            var looking = Record.ExceptionAsync(async () => await again.Choices().Look(request));
            await held.UntilWaitingAsync(1);
            await held.RunAsync("DELETE FROM account_links WHERE player_id = @me", ("me", other.Id));
            await held.RunAsync("INSERT INTO account_links VALUES (@me, 'apple', @subject)", ("me", third.Id), ("subject", subject));
            await held.CommitAsync();
            Assert.Equal(ErrorCodes.TryAgain, Assert.IsType<RpcException>(await looking).Status.Detail);
        }
        await ExecuteAsync(Database, "UPDATE players SET rank = 9 WHERE id = @me", ("me", third.Id));
        Assert.Equal(9, (await again.Choices().Look(request)).Other!.Rank);
    }

    [Fact]
    public async Task WayBack()
    {
        var (theirs, subject) = await world.LinkedAsync();
        using var other = theirs;
        using var mine = await world.PlayerAsync();
        await mine.HasAsync(120, 7, "u02");
        using var there = await mine.GoOnAsync(world, (await mine.LookAtBothAsync(subject)).ChoiceId);
        // Nothing was linked to the account set aside, and it has no other phone. Its own secret opens it, as often as one likes.
        for (var round = 0; round < 2; round++)
        {
            using var back = await mine.LogInAsync();
            Assert.Equal(mine.Id, back.Id);
            Assert.Equal((120L, 7L), await CrystalsAsync(back));
            using var forth = await there.LogInAsync();
            Assert.Equal(other.Id, forth.Id);
        }
        Assert.Equal((1L, 2L), (await PhonesAsync(mine), await PhonesAsync(other)));
    }

    /// <summary>The answer got lost, or came twice.</summary>
    [Fact]
    public async Task OneChoiceIsOneWayIn()
    {
        var (theirs, subject) = await world.LinkedAsync();
        using var other = theirs;
        using var mine = await world.PlayerAsync();
        var shown = await mine.LookAtBothAsync(subject);
        // The secret of the own account never becomes one of the other.
        var wrong = GoOnRequest(shown.ChoiceId);
        wrong.DeviceSecret = mine.Account.Secret;
        await LinkRefusal.IsAsync(LinkingErrorCodes.SecretTaken, async () => await mine.Choices().GoOn(wrong));
        wrong.DeviceSecret = new byte[32];
        await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, async () => await mine.Choices().GoOn(wrong));

        var request = GoOnRequest(shown.ChoiceId);
        var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ => await mine.Choices().GoOn(request)));
        Assert.Single(answers.Select(answer => (answer.PlayerId, answer.SessionToken)).Distinct());
        // Two requests for one choice: one of them.
        shown = await mine.LookAtBothAsync(subject);
        var ends = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Record.ExceptionAsync(async () => await mine.Choices().GoOn(GoOnRequest(shown.ChoiceId)))));
        Assert.Single(ends, end => end == null);
        Assert.All(ends.OfType<RpcException>(), end => Assert.Equal(AccountChoiceErrorCodes.Over, end.Status.Detail));
        Assert.Equal(3L, await PhonesAsync(other));
        // The stored answer does not hold the session.
        var stored = await ScalarAsync<byte[]>(Database, "SELECT answer FROM requests WHERE player_id = @me AND request_id = @id", ("me", mine.Id), ("id", request.RequestId));
        Assert.DoesNotContain(answers[0].SessionToken, Encoding.Latin1.GetString(stored), StringComparison.Ordinal);
    }

    /// <summary>The first login as a guest and the switch with one secret at the same moment.</summary>
    [Fact]
    public async Task ASecretOpensOneAccount()
    {
        var (theirs, subject) = await world.LinkedAsync();
        using var other = theirs;
        for (var round = 0; round < 10; round++)
        {
            using var mine = await world.PlayerAsync();
            var request = GoOnRequest((await mine.LookAtBothAsync(subject)).ChoiceId);
            using var stranger = Server.Connect();
            var login = stranger.Account.Login(new() { RequestId = Guid.NewGuid(), DeviceSecret = request.DeviceSecret }).ResponseAsync;
            var refused = await Record.ExceptionAsync(async () => await mine.Choices().GoOn(request));
            var opened = (await login).PlayerId;
            if (refused == null) Assert.Equal(other.Id, opened);
            else Assert.Equal((LinkingErrorCodes.SecretTaken, false), (Assert.IsType<RpcException>(refused).Status.Detail, opened == other.Id));
        }
    }

    [Fact]
    public async Task WarnsAboutBoughtThings()
    {
        var (theirs, subject) = await world.LinkedAsync();
        using var other = theirs;
        using var nothing = await world.PlayerAsync();
        using var paid = await world.PlayerAsync();
        using var card = await world.PlayerAsync();
        using var open = await world.PlayerAsync();
        await nothing.HasAsync(0, 500, "u01");
        await paid.HasAsync(1, 0);
        Server.Services.GetRequiredService<PrivacyKnobs>().Loses[card.Id] = (12, false);
        await ExecuteAsync(Database, "INSERT INTO privacy_purchases VALUES (@me, 'open', 499, '2026-12-01', @open), (@me, 'done', 499, '2026-12-01', @done)", ("me", open.Id), ("open", (short)PurchaseStep.Open), ("done", (short)PurchaseStep.Paid));
        foreach (var (phone, crystals, days, payments) in new[] { (nothing, 0L, 0, 0), (paid, 1L, 0, 0), (card, 0L, 12, 0), (open, 0L, 0, 1) })
        {
            var stays = (await phone.LookAtBothAsync(subject)).Mine!;
            Assert.Equal((crystals, days, payments, phone != nothing), (stays.CrystalsPaid, stays.CardDays, stays.OpenPayments, stays.HasBought));
        }
    }

    [Fact]
    public async Task NoTakingAway()
    {
        var (theirs, subject) = await world.LinkedAsync();
        using var other = theirs;
        using var mine = await world.PlayerAsync();
        var shown = await mine.LookAtBothAsync(subject);
        await LinkRefusal.IsAsync(LinkingErrorCodes.LoginTaken, () => mine.LinkAsync(Apple, subject));
        await LinkRefusal.IsAsync(LinkingErrorCodes.NeedsConfirm, async () => await mine.UnlinkAsync(Apple, await mine.ProveAsync(Apple, subject)));
        await OpensAsync(other);
        using var there = await mine.GoOnAsync(world, shown.ChoiceId);
        await OpensAsync(other);
        // The account set aside still cannot have it, also when it is the same phone that is in both.
        await LinkRefusal.IsAsync(LinkingErrorCodes.LoginTaken, () => mine.LinkAsync(Apple, subject));
        await mine.SignOutOthersAsync();
        await OpensAsync(other);
        await there.IsInAsync();

        // Only the one place that asks who it is writes the links. Deleting an account is the eraser's, for all tables.
        Assert.Equal(["LinkDesk.cs"], Directory.EnumerateFiles(FeatureTests.ServerSource(), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(file => new[] { "INTO account_links", "UPDATE account_links", "FROM account_links WHERE player_id = @me AND provider" }.Any(File.ReadAllText(file).Contains)).Select(Path.GetFileName));

        async Task OpensAsync(LinkPhone account) =>
            Assert.Equal(account.Id, await ScalarAsync<Guid>(Database, "SELECT player_id FROM account_links WHERE provider = 'apple' AND subject = @subject", ("subject", subject)));
    }

    /// <summary>Ruling R81: an existing link opens its account, but no phone makes that a child's.</summary>
    [Fact]
    public async Task AChildsPhoneMakesNobodyAChild()
    {
        var childhood = DateTime.UtcNow.Year - 8;
        var (theirs, subject) = await world.LinkedAsync();
        using var other = theirs;
        using var child = await world.PlayerAsync(childhood);
        await IsTooYoungAsync(async () => await child.LookAtBothAsync(subject));
        Assert.Equal(0L, await ChoicesOfAsync(child));
        // Or it became one after it was shown, or the phone says so only then.
        using var guest = await world.PlayerAsync();
        await IsTooYoungAsync(async () => await guest.LookAtBothAsync(subject, says: PlayerAgeBand.Child));
        var shown = await guest.LookAtBothAsync(subject);
        await IsTooYoungAsync(async () => await guest.GoOnAsync(world, shown.ChoiceId, PlayerAgeBand.Child));
        await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, async () => await guest.GoOnAsync(world, shown.ChoiceId, (PlayerAgeBand)9));
        await guest.AnswerAgeAsync(childhood);
        await IsTooYoungAsync(async () => await guest.GoOnAsync(world, shown.ChoiceId));
        Assert.Equal((AgeBand.Adult, 1L), (await other.BandAsync(), await PhonesAsync(other)));

        // The other one is a child's by now: it opens, for a child and for anybody.
        await other.AnswerAgeAsync(childhood);
        using var opened = await child.GoOnAsync(world, (await child.LookAtBothAsync(subject)).ChoiceId);
        Assert.Equal(other.Id, opened.Id);

        static Task IsTooYoungAsync(Func<Task> call) => Refusal.IsAsync(StatusCode.FailedPrecondition, PlayerAccess.Refusal(AccessRefusal.Age).Message, call);
    }

    [Fact]
    public async Task TheYoungerAgeGoesAlong()
    {
        // A guest who was not asked yet is no child.
        var (theirs, subject) = await world.LinkedAsync();
        using var other = theirs;
        using var guest = await world.PlayerAsync(born: null);
        var shown = await guest.LookAtBothAsync(subject);
        Assert.False(shown.MakesOtherYounger);
        using var first = await guest.GoOnAsync(world, shown.ChoiceId);
        Assert.Equal(AgeBand.Adult, await other.BandAsync());

        // A teenager does not get an older account by it, and hears before that this one becomes younger.
        using var teen = await world.PlayerAsync(DateTime.UtcNow.Year - 14);
        shown = await teen.LookAtBothAsync(subject, says: PlayerAgeBand.Adult);
        Assert.True(shown.MakesOtherYounger);
        Assert.Equal(AgeBand.Adult, await other.BandAsync());
        using var second = await teen.GoOnAsync(world, shown.ChoiceId, PlayerAgeBand.Adult);
        Assert.Equal(AgeBand.YoungTeen, await other.BandAsync());
        Assert.False((await teen.LookAtBothAsync(subject)).MakesOtherYounger);

        // Nobody becomes older, also not by a correction of the own account, and one of the other account holds.
        using var corrected = await world.PlayerAsync();
        await corrected.CorrectAsync(AgeBand.Adult);
        using var third = await corrected.GoOnAsync(world, (await corrected.LookAtBothAsync(subject)).ChoiceId);
        Assert.Equal(AgeBand.YoungTeen, await other.BandAsync());
        await other.CorrectAsync(AgeBand.Adult);
        shown = await teen.LookAtBothAsync(subject);
        Assert.False(shown.MakesOtherYounger);
        using var fourth = await teen.GoOnAsync(world, shown.ChoiceId);
        Assert.Equal(AgeBand.Adult, await other.BandAsync());
        Assert.Equal(AgeBand.YoungTeen, await teen.BandAsync());
    }

    [Fact]
    public async Task AnAccountThatLeaves()
    {
        var (theirs, subject) = await world.LinkedAsync();
        using var other = theirs;
        using var mine = await world.PlayerAsync();
        // The way to take a deletion back is inside, so it opens, and the card says it.
        await DeleteAsync(other, DeletionChoice.AfterWait);
        var shown = await mine.LookAtBothAsync(subject);
        Assert.InRange(shown.Other!.DeletedAtMs!.Value, DateTimeOffset.UtcNow.AddDays(13).ToUnixTimeMilliseconds(), DateTimeOffset.UtcNow.AddDays(15).ToUnixTimeMilliseconds());
        using var there = await mine.GoOnAsync(world, shown.ChoiceId);
        Assert.Equal(other.Id, there.Id);

        // Gone: nothing names it any more, and the login is free.
        shown = await mine.LookAtBothAsync(subject);
        await DeleteAsync(other, DeletionChoice.Now);
        Assert.Equal(0L, await ChoicesOfAsync(mine));
        await IsOverAsync(mine, shown.ChoiceId);
        Assert.Equal(LoginOpens.Nothing, (await mine.LookAtBothAsync(subject)).Opens);

        // It goes while a look waits: nothing is saved about it.
        var (late, lates) = await world.LinkedAsync();
        using var leaving = late;
        await using var held = await HoldAsync(Database, leaving.Id);
        var looking = mine.LookAtBothAsync(lates);
        await held.UntilWaitingAsync(1);
        await held.RunAsync("DELETE FROM account_links WHERE player_id = @me", ("me", leaving.Id));
        await held.CommitAsync();
        Assert.Equal(LoginOpens.Nothing, (await looking).Opens);
        Assert.Equal(0L, await ChoicesOfAsync(mine));
        // And with a phone that is signed out goes what it was shown.
        await leaving.LinkAsync(Apple, lates);
        await mine.LookAtBothAsync(lates);
        await ExecuteAsync(Database, "DELETE FROM logins WHERE player_id = @me", ("me", mine.Id));
        Assert.Equal(0L, await ChoicesOfAsync(mine));

        static async Task DeleteAsync(LinkPhone phone, DeletionChoice choice)
        {
            var privacy = phone.Client.Service<IPrivacyService>();
            await privacy.DeleteAccount(new() { RequestId = Guid.NewGuid(), Choice = choice, Seen = await privacy.GetDeletionWarning(new() { Choice = choice }) });
        }
    }

    /// <summary>As after a sign-in: with too many phones the one that was silent the longest goes.</summary>
    [Fact]
    public async Task TooManyPhones()
    {
        await using var server = await world.StartAsync(("Linking:MostPhones", "2"));
        var (theirs, subject) = await world.LinkedAsync(on: server);
        using var other = theirs;
        using var second = await world.SignInAsync(Apple, subject, server);
        await ExecuteAsync(server.Database, "UPDATE logins SET session_expires_at = session_expires_at - interval '1 hour' WHERE session_hash = (SELECT session_hash FROM logins WHERE player_id = @me ORDER BY id LIMIT 1)", ("me", other.Id));
        using var mine = await world.PlayerAsync(on: server);
        using var third = await mine.GoOnAsync(world, (await mine.LookAtBothAsync(subject)).ChoiceId);
        await other.IsOutAsync();
        await second.IsInAsync();
        await third.IsInAsync();
        await mine.IsInAsync();
    }

    private static Task IsOverAsync(LinkPhone phone, Guid choice) => IsAsync(phone, choice, AccountChoiceErrorCodes.Over);

    private static Task IsChangedAsync(LinkPhone phone, Guid choice) => IsAsync(phone, choice, AccountChoiceErrorCodes.Changed);

    private static Task IsAsync(LinkPhone phone, Guid choice, string code) =>
        Refusal.IsAsync(StatusCode.FailedPrecondition, code, async () => await phone.Choices().GoOn(GoOnRequest(choice)));

    private Task<int> ExpireAsync(Guid choice) => ExecuteAsync(Database, "UPDATE account_choices SET ends_at = now() - interval '1 second' WHERE id = @id", ("id", choice));

    private static Task<long> ChoicesOfAsync(LinkPhone phone) => ScalarAsync<long>(phone.Server.Database, "SELECT count(*) FROM account_choices WHERE player_id = @me", ("me", phone.Id));

    private static Task<long> PhonesAsync(LinkPhone phone) => ScalarAsync<long>(phone.Server.Database, "SELECT count(*) FROM logins WHERE player_id = @me", ("me", phone.Id));

    private static Task<string> SubjectAsync(LinkPhone phone, string provider) =>
        ScalarAsync<string>(phone.Server.Database, "SELECT subject FROM account_links WHERE player_id = @me AND provider = @provider", ("me", phone.Id), ("provider", provider));

    private static async Task<(long Paid, long Free)> CrystalsAsync(LinkPhone phone)
    {
        var wallet = await phone.Client.Service<IWalletService>().GetWallet();
        return (wallet.CrystalsPaid, wallet.CrystalsFree);
    }
}
