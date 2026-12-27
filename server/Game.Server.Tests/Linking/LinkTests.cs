using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Game.Contracts;
using Game.Server.Privacy;
using Game.Server.Rooms;
using Game.Server.Tests.Rooms;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Linking;

[Collection(ServerTests.Name)]
public sealed class LinkTests(LinkServer world) : IClassFixture<LinkServer>
{
    private const LoginProvider Apple = LoginProvider.Apple, Google = LoginProvider.Google;

    private TestServer Server => world.Server;

    [Fact]
    public async Task OneToOneInARace()
    {
        for (var round = 0; round < 8; round++)
        {
            // One login, many accounts.
            var players = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => world.PlayerAsync()));
            var subject = LinkServer.NewSubject();
            var requests = await Task.WhenAll(players.Select(async one => new LinkRequest { RequestId = Guid.NewGuid(), Login = await one.ProveAsync(Apple, subject) }));
            var ends = await Task.WhenAll(players.Select((one, i) => Record.ExceptionAsync(async () => await one.Links.Link(requests[i]))));
            Assert.Single(ends, end => end == null);
            Assert.All(ends.OfType<Exception>(), end => Assert.Equal(LinkingErrorCodes.LoginTaken, Assert.IsType<RpcException>(end).Status.Detail));
            var winner = players[Array.IndexOf(ends, null)];
            Assert.Equal(winner.Id, await OwnerAsync("apple", subject));

            // One account with two phones, many logins of one provider.
            using var second = await world.SignInAsync(Apple, subject);
            Assert.Equal(winner.Id, second.Id);
            LinkPhone[] phones = [winner, second];
            var logins = Enumerable.Range(0, 6).Select(_ => LinkServer.NewSubject()).ToArray();
            var more = new List<(LinkPhone Phone, LinkRequest Request)>();
            for (var i = 0; i < logins.Length; i++)
                more.Add((phones[i % 2], new() { RequestId = Guid.NewGuid(), Login = await phones[i % 2].ProveAsync(Google, logins[i]), Confirm = await phones[i % 2].ProveAsync(Apple, subject) }));
            ends = await Task.WhenAll(more.Select(one => Record.ExceptionAsync(async () => await one.Phone.Links.Link(one.Request))));
            Assert.Single(ends, end => end == null);
            Assert.All(ends.OfType<Exception>(), end => Assert.Equal(LinkingErrorCodes.OtherLogin, Assert.IsType<RpcException>(end).Status.Detail));
            Assert.Equal(logins[Array.IndexOf(ends, null)], await ScalarAsync<string>(Server.Database, "SELECT string_agg(subject, ' ') FROM account_links WHERE player_id = @me AND provider = 'google'", ("me", winner.Id)));

            // Two accounts that want each other's login at one moment do not wait in a circle.
            var (a, b) = (players.First(one => one != winner), players.Last(one => one != winner));
            var (x, y) = (LinkServer.NewSubject(), LinkServer.NewSubject());
            var cross = await Task.WhenAll(new[] { (a, Apple, x), (b, Apple, x), (a, Google, y), (b, Google, y) }.Select(one => Record.ExceptionAsync(() => one.Item1.LinkAsync(one.Item2, one.Item3))));
            Assert.All(cross.OfType<Exception>(), end => Assert.Contains(Assert.IsType<RpcException>(end).Status.Detail, new[] { LinkingErrorCodes.LoginTaken, LinkingErrorCodes.NeedsConfirm }));
            foreach (var one in players) one.Dispose();
        }
        Assert.Equal(0L, await ScalarAsync<long>(Server.Database, "SELECT count(*) FROM (SELECT FROM account_links GROUP BY provider, subject HAVING count(*) > 1) AS twice"));
    }

    [Fact]
    public async Task ALoginStaysWithItsAccount()
    {
        var (mine, subject) = await world.LinkedAsync();
        using var other = await world.PlayerAsync();
        await LinkRefusal.IsAsync(LinkingErrorCodes.LoginTaken, () => other.LinkAsync(Apple, subject));
        Assert.Equal(mine.Id, await OwnerAsync("apple", subject));
        Assert.Empty((await mine.LookAsync()).News);

        // Again is no error, and no news.
        Assert.True(Linked(await mine.LinkAsync(Apple, subject), Apple));
        // Another one of the same provider is not put in its place.
        await LinkRefusal.IsAsync(LinkingErrorCodes.OtherLogin, async () => await mine.LinkAsync(Apple, LinkServer.NewSubject(), await ConfirmAsync()));
        // No statement moves it either.
        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(Server.Database, "UPDATE account_links SET player_id = @other WHERE subject = @subject", ("other", other.Id), ("subject", subject)));
        Assert.Equal(mine.Id, await OwnerAsync("apple", subject));

        // One request, twice and at once: one link, one answer.
        var google = LinkServer.NewSubject();
        var request = new LinkRequest { RequestId = Guid.NewGuid(), Login = await mine.ProveAsync(Google, google), Confirm = await ConfirmAsync() };
        var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ => await mine.Links.Link(request)));
        Assert.All(answers, answer => Assert.True(Linked(answer, Google) && Linked(answer, Apple)));
        // The same id with another content is not a repeat.
        await Refusal.IsAsync(StatusCode.AlreadyExists, ErrorCodes.RequestIdReused, async () =>
            await mine.Links.Link(new() { RequestId = request.RequestId, Login = await mine.ProveAsync(Google, google) }));
        mine.Dispose();

        Task<LoginProof> ConfirmAsync() => mine.ProveAsync(Apple, subject);
    }

    [Fact]
    public async Task NewPhoneSameAccount()
    {
        var (first, subject) = await world.LinkedAsync();
        using var old = first;
        await ExecuteAsync(Server.Database, "UPDATE players SET rank = 17 WHERE id = @me", ("me", old.Id));
        var players = await ScalarAsync<long>(Server.Database, "SELECT count(*) FROM players");
        using var phone = await world.SignInAsync(Apple, subject);
        Assert.Equal(old.Id, phone.Id);
        Assert.NotEqual(old.Account.Token, phone.Account.Token);
        Assert.Equal((old.Id, 17), (await phone.Client.Player.GetState() is var state ? state.PlayerId : default, (await phone.Client.Player.GetState()).PlayerRank));
        Assert.Equal(players, await ScalarAsync<long>(Server.Database, "SELECT count(*) FROM players"));

        // From now on it needs neither Apple nor the old phone. And the old one goes on.
        using var later = await phone.LogInAsync();
        Assert.Equal(old.Id, later.Id);
        await old.IsInAsync();
        await phone.IsOutAsync(); // its session before that

        // The same phone signs in once more: no second way in.
        var again = await world.SignInAsync(await world.SignInRequestAsync(Apple, subject, phone.Account.Secret));
        Assert.Equal(old.Id, again.Session!.PlayerId);
        Assert.Equal(2L, await PhonesAsync(old.Id));

        // Nobody has this login: no account is made, and the phone goes on as a guest.
        var nobody = await world.SignInRequestAsync(Apple, LinkServer.NewSubject());
        var none = await world.SignInAsync(nobody);
        Assert.False(none.Found);
        Assert.Null(none.Session);
        Assert.Equal(players, await ScalarAsync<long>(Server.Database, "SELECT count(*) FROM players"));

        // The key of a guest account on this phone is never turned into a key of another account.
        using var guest = await world.PlayerAsync();
        await LinkRefusal.IsAsync(LinkingErrorCodes.SecretTaken, async () => await world.SignInAsync(await world.SignInRequestAsync(Apple, subject, guest.Account.Secret)));
        await guest.IsInAsync();
        await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, async () => await world.SignInAsync(new() { RequestId = Guid.NewGuid(), DeviceSecret = new byte[32], Login = nobody.Login }));
    }

    /// <summary>The first login as a guest and the sign-in of one phone at the same moment.</summary>
    [Fact]
    public async Task ASecretOpensOneAccount()
    {
        var (first, subject) = await world.LinkedAsync();
        using var old = first;
        for (var round = 0; round < 10; round++)
        {
            var secret = TestServer.NewSecret();
            var request = await world.SignInRequestAsync(Apple, subject, secret);
            using var stranger = Server.Connect();
            var guest = stranger.Account.Login(new() { RequestId = Guid.NewGuid(), DeviceSecret = secret }).ResponseAsync;
            var refused = await Record.ExceptionAsync(() => world.SignInAsync(request));
            Assert.True(refused is null or RpcException { Status.Detail: LinkingErrorCodes.SecretTaken }, refused?.Message);
            Assert.Equal(refused is null, (await guest).PlayerId == old.Id);
        }
    }

    [Fact]
    public async Task LocksTheLostPhone()
    {
        await using var rooms = await RoomServer.StartAsync(world.Postgres, world.Provider.Settings);
        using var lost = await world.PlayerAsync(on: rooms.Server);
        var subject = LinkServer.NewSubject();
        await lost.LinkAsync(Apple, subject);
        var phone = await world.SignInAsync(Apple, subject, rooms.Server);

        // The other phone has a message, and only that one.
        var news = Assert.Single((await lost.LookAsync()).News);
        Assert.Equal((LinkNewsKind.PhoneAdded, Apple), (news.Kind, news.Provider));
        Assert.Empty((await phone.LookAsync()).News);
        Assert.NotNull(Assert.Single((await phone.LookAsync()).OtherPhones).LastLoginMs);
        Assert.Empty((await lost.Links.SeeNews(new() { RequestId = Guid.NewGuid(), UpTo = news.Id })).News);
        await phone.LinkAsync(Google, LinkServer.NewSubject(), await phone.ProveAsync(Apple, subject));
        Assert.Equal((LinkNewsKind.Linked, Google), (await lost.LookAsync()).News.Select(one => (one.Kind, one.Provider)).Single());

        // It sits in a live room. Its fight and its calls end at once, not with the next round of a job.
        var (lostScreen, ownScreen) = (new RoomScreen(), new RoomScreen());
        var keeper = rooms.Keeper;
        bool isCut = false, ownIsCut = false;
        var hub = keeper.Open(lost.Id, Guid.NewGuid(), lostScreen, () => isCut = true, SHA256.HashData(Base64Url.DecodeFromChars(lost.Account.Token)));
        var answer = await phone.SignOutOthersAsync();
        Assert.Empty(answer.OtherPhones);
        await lost.IsOutAsync();
        Assert.Equal((ErrorCodes.NotLoggedIn, ErrorCodes.NotLoggedIn), (hub.ClosedFor, lostScreen.Closed));
        Assert.True(SpinWait.SpinUntil(() => isCut, TimeSpan.FromSeconds(60)));
        await phone.IsInAsync();
        keeper.Gone(hub);

        // Its secret opens nothing any more: the app there begins as somebody new.
        using var stranger = await lost.LogInAsync();
        Assert.NotEqual(phone.Id, stranger.Id);
        Assert.Equal(1L, await ScalarAsync<long>(rooms.Server.Database, "SELECT count(*) FROM logins WHERE player_id = @me", ("me", phone.Id)));

        Assert.Equal(0L, await ScalarAsync<long>(rooms.Server.Database, "SELECT count(*) FROM link_news")); // its messages went with it

        // Whoever asks may be in a room as well, and stays there while another phone is signed out.
        using var third = await world.SignInAsync(Apple, subject, rooms.Server);
        var own = keeper.Open(phone.Id, Guid.NewGuid(), ownScreen, () => ownIsCut = true, SHA256.HashData(Base64Url.DecodeFromChars(phone.Account.Token)));
        await phone.SignOutOthersAsync();
        await third.IsOutAsync();
        Assert.Null(own.ClosedFor);
        Assert.False(ownIsCut);
        keeper.Gone(own);
        phone.Dispose();
    }

    /// <summary>A repeat of its old calls does not bring a lost phone back.</summary>
    [Fact]
    public async Task TheLostPhoneDoesNotComeBack()
    {
        var (first, subject) = await world.LinkedAsync();
        using var owner = first;
        var request = await world.SignInRequestAsync(Apple, subject);
        var thief = (await world.SignInAsync(request)).Session!;
        using var stolen = Server.Connect(thief.SessionToken);
        await stolen.Player.GetState();
        await owner.SignOutOthersAsync();
        await Record.ExceptionAsync(() => world.SignInAsync(request)); // the same answer or a refusal, but no way in
        await OutAsync();
        using var phone = Server.Connect();
        Assert.NotEqual(owner.Id, (await phone.Account.Login(new() { RequestId = Guid.NewGuid(), DeviceSecret = request.DeviceSecret })).PlayerId);
        await OutAsync();
        await Refusal.IsAsync(StatusCode.Unauthenticated, ErrorCodes.NotLoggedIn, async () => await stolen.Service<ILinkingService>().SignOutOthers(new() { RequestId = Guid.NewGuid() }));
        Assert.Equal(1L, await PhonesAsync(owner.Id));

        Task OutAsync() => Refusal.IsAsync(StatusCode.Unauthenticated, ErrorCodes.NotLoggedIn, async () => await stolen.Player.GetState());
    }

    [Fact]
    public async Task NeverTheLastWayIn()
    {
        // Two phones that sign each other out at one moment: one of them stays, always.
        for (var round = 0; round < 15; round++)
        {
            var (a, subject) = await world.LinkedAsync();
            using var one = a;
            using var two = await world.SignInAsync(Apple, subject);
            using var three = await world.SignInAsync(Apple, subject);
            LinkPhone[] phones = [one, two, three];
            var confirm = await two.ProveAsync(Apple, subject);
            var ends = await Task.WhenAll([.. phones.Select(phone => Record.ExceptionAsync(phone.SignOutOthersAsync)), Record.ExceptionAsync(() => two.UnlinkAsync(Apple, confirm))]);
            Assert.Single(ends[..3], end => end == null);
            Assert.All(ends.OfType<Exception>(), end => Assert.Equal(ErrorCodes.NotLoggedIn, Assert.IsType<RpcException>(end).Status.Detail));
            await phones[Array.IndexOf(ends[..3], null)].IsInAsync();
            Assert.Equal(1L, await PhonesAsync(one.Id));
        }

        // A link can go, because this phone stays a way in. Then the account is a guest's again, and the login is free.
        var (phoneOf, its) = await world.LinkedAsync();
        using var mine = phoneOf;
        Assert.False(Linked(await mine.UnlinkAsync(Apple, await mine.ProveAsync(Apple, its)), Apple));
        using var after = await mine.LogInAsync();
        Assert.Equal(mine.Id, after.Id);
        Assert.False((await world.SignInAsync(await world.SignInRequestAsync(Apple, its))).Found);
        await after.LinkAsync(Apple, its);

        // Whatever a later call does wrong: the database does not let the last one go.
        await using var source = NpgsqlDataSource.Create(Server.Database);
        await using var connection = await source.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        foreach (var table in new[] { "logins", "account_links" })
        {
            await using var delete = new NpgsqlCommand($"DELETE FROM {table} WHERE player_id = @me", connection, transaction) { Parameters = { new("me", mine.Id) } };
            Assert.Equal(1, await delete.ExecuteNonQueryAsync());
        }
        Assert.Equal(PostgresErrorCodes.RestrictViolation, (await Assert.ThrowsAsync<PostgresException>(() => transaction.CommitAsync())).SqlState);
        await after.IsInAsync();
    }

    /// <summary>Who only has the phone in hand cannot turn the account over: neither lock the owner out for good nor leave a door open.</summary>
    [Fact]
    public async Task AStolenPhoneIsNotEnough()
    {
        var (stolen, subject) = await world.LinkedAsync();
        using var phone = stolen;
        var thiefs = LinkServer.NewSubject();
        await LinkRefusal.IsAsync(LinkingErrorCodes.NeedsConfirm, () => phone.LinkAsync(Google, thiefs));
        await LinkRefusal.IsAsync(LinkingErrorCodes.NeedsConfirm, async () => await phone.LinkAsync(Google, thiefs, await phone.ProveAsync(Google, thiefs)));
        await LinkRefusal.IsAsync(LinkingErrorCodes.NeedsConfirm, async () => await phone.LinkAsync(Google, thiefs, await phone.ProveAsync(Apple, LinkServer.NewSubject())));
        await LinkRefusal.IsAsync(LinkingErrorCodes.NeedsConfirm, async () => await phone.UnlinkAsync(Apple, await phone.ProveAsync(Google, thiefs)));
        await LinkRefusal.IsAsync(LinkingErrorCodes.NeedsConfirm, async () => await phone.UnlinkAsync(Apple, await phone.ProveAsync(Apple, LinkServer.NewSubject())));
        // Nor does it hear whether another login has an account.
        var (other, taken) = await world.LinkedAsync(Google);
        await LinkRefusal.IsAsync(LinkingErrorCodes.NeedsConfirm, () => phone.LinkAsync(Google, taken));
        other.Dispose();

        await phone.SignOutOthersAsync(); // all a thief can do, and the owner comes back all the same
        using var owner = await world.SignInAsync(Apple, subject);
        await owner.SignOutOthersAsync();
        await phone.IsOutAsync();

        // The owner can do all of it, with either login.
        var google = LinkServer.NewSubject();
        await owner.LinkAsync(Google, google, await owner.ProveAsync(Apple, subject));
        await LinkRefusal.IsAsync(LinkingErrorCodes.NeedsConfirm, async () => await owner.UnlinkAsync(Apple, await owner.ProveAsync(Google, taken)));
        Assert.False(Linked(await owner.UnlinkAsync(Apple, await owner.ProveAsync(Google, google)), Apple));
        await LinkRefusal.IsAsync(LinkingErrorCodes.NotLinked, async () => await owner.UnlinkAsync(Apple, await owner.ProveAsync(Google, google)));
    }

    [Fact]
    public async Task AgeCounts()
    {
        var thisYear = DateTime.UtcNow.Year;
        // No answer, and a child.
        foreach (var born in new int?[] { null, thisYear - 8 })
        {
            using var child = await world.PlayerAsync(born);
            Assert.Equal(PrivacyErrorCodes.NotForThisAccount, (await child.LookAsync()).LinkRefused);
            await RefusedAsync(() => child.LinkAsync(Apple, LinkServer.NewSubject()));
            await RefusedAsync(() => child.LinkAsync(Apple, LinkServer.NewSubject(), says: PlayerAgeBand.Adult)); // no phone makes older
            Assert.False(Linked(await child.LookAsync(), Apple));
        }

        // The phone remembers a child, the account says an adult.
        using var adult = await world.PlayerAsync();
        Assert.Null((await adult.LookAsync()).LinkRefused);
        await RefusedAsync(() => adult.LinkAsync(Apple, LinkServer.NewSubject(), says: PlayerAgeBand.Child));
        await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, () => adult.LinkAsync(Apple, LinkServer.NewSubject(), says: (PlayerAgeBand)9));
        Assert.Equal((short)AgeBand.Adult, await BandAsync(adult.Id));

        // A teenager: linked, and the account is a teenager's from now on.
        var subject = LinkServer.NewSubject();
        await adult.LinkAsync(Apple, subject, says: PlayerAgeBand.OldTeen);
        Assert.Equal((short)AgeBand.OldTeen, await BandAsync(adult.Id));

        // The same on a new phone. An older phone changes nothing, a child's opens nothing and leaves nothing behind.
        await SignInAsync(PlayerAgeBand.Adult);
        Assert.Equal((short)AgeBand.OldTeen, await BandAsync(adult.Id));
        var phones = await PhonesAsync(adult.Id);
        await RefusedAsync(() => SignInAsync(PlayerAgeBand.Child));
        Assert.Equal((phones, (short)AgeBand.OldTeen), (await PhonesAsync(adult.Id), await BandAsync(adult.Id)));
        await SignInAsync(PlayerAgeBand.YoungTeen);
        Assert.Equal((short)AgeBand.YoungTeen, await BandAsync(adult.Id));

        // What this device remembers of an account that was deleted counts as well.
        var secret = TestServer.NewSecret();
        await ExecuteAsync(Server.Database, "INSERT INTO privacy_devices (device, band, correction, kept_month) VALUES (sha256('privacy-device'::bytea || @hash), 0, 0, '2027-01-01')", ("hash", SHA256.HashData(secret)));
        await RefusedAsync(async () => await world.SignInAsync(await world.SignInRequestAsync(Apple, subject, secret)));

        // Younger since: no new link, but the old one opens the account as before (ruling R81) and can go, and the phone can lock out the
        // others. It opens it also for a phone that remembers the same: that brings nothing new.
        await adult.AnswerAgeAsync(thisYear - 8);
        Assert.Equal(PrivacyErrorCodes.NotForThisAccount, (await adult.LookAsync()).LinkRefused);
        await RefusedAsync(async () => await adult.LinkAsync(Google, LinkServer.NewSubject(), await adult.ProveAsync(Apple, subject)));
        await SignInAsync(null);
        await SignInAsync(PlayerAgeBand.Child);
        await SignInAsync(PlayerAgeBand.Adult);
        Assert.Equal((short)AgeBand.Child, await BandAsync(adult.Id));
        await adult.SignOutOthersAsync();
        Assert.False(Linked(await adult.UnlinkAsync(Apple, await adult.ProveAsync(Apple, subject)), Apple));

        async Task SignInAsync(PlayerAgeBand? says)
        {
            var request = await world.SignInRequestAsync(Apple, subject);
            request.PhoneSays = says;
            Assert.True((await world.SignInAsync(request)).Found);
        }
        static Task RefusedAsync(Func<Task> call) => Refusal.IsAsync(StatusCode.FailedPrecondition, PrivacyErrorCodes.NotForThisAccount, call);
    }

    /// <summary>Whoever finds an open phone answers the age as eight years old and signs the owner out (ruling R81).</summary>
    [Fact]
    public async Task AChildsAnswerDoesNotLockTheOwnerOut()
    {
        var (first, subject) = await world.LinkedAsync();
        using var owners = first;
        using var thief = await world.SignInAsync(Apple, subject);
        await thief.AnswerAgeAsync(DateTime.UtcNow.Year - 8);
        await thief.SignOutOthersAsync();
        await owners.IsOutAsync();
        // With the old secret, which remembers the child's band by now, and with a new one. The app may remember the band as well.
        foreach (var secret in new[] { owners.Account.Secret, TestServer.NewSecret() })
        {
            var request = await world.SignInRequestAsync(Apple, subject, secret);
            request.PhoneSays = PlayerAgeBand.Child;
            Assert.Equal(owners.Id, (await world.SignInAsync(request)).Session!.PlayerId);
        }
        using var owner = await world.SignInAsync(Apple, subject);
        await owner.SignOutOthersAsync();
        await thief.IsOutAsync();
        await owner.IsInAsync();
    }

    /// <summary>Being signed out is no way to an older band: by hand, and as the phone that was not used for longest.</summary>
    [Fact]
    public async Task ASignedOutPhoneKeepsItsBand()
    {
        await using var few = await world.StartAsync(("Linking:MostPhones", "2"));
        foreach (var server in new[] { Server, few })
        {
            using var teen = await world.PlayerAsync(DateTime.UtcNow.Year - 14, server);
            var subject = LinkServer.NewSubject();
            await teen.LinkAsync(Apple, subject);
            using var other = await world.SignInAsync(Apple, subject, server);
            if (server == Server) await other.SignOutOthersAsync();
            else (await world.SignInAsync(Apple, subject, server)).Dispose(); // the third of two
            await teen.IsOutAsync();
            using var next = await teen.LogInAsync();
            Assert.NotEqual(teen.Id, next.Id);
            await next.AnswerAgeAsync(1990);
            Assert.Equal((short)AgeBand.YoungTeen, await ScalarAsync<short>(server.Database, "SELECT band FROM privacy_players WHERE player_id = @me", ("me", next.Id)));
            // The phone that stays has lost nothing, so nothing is written about it.
            Assert.Equal(1L, await ScalarAsync<long>(server.Database, "SELECT count(*) FROM privacy_devices WHERE device IN (SELECT sha256('privacy-device'::bytea || h) FROM unnest(@both) h)",
                ("both", new[] { SHA256.HashData(teen.Account.Secret), SHA256.HashData(other.Account.Secret) })));
        }
    }

    /// <summary>A device whose lost account support had made older does not make another account older.</summary>
    [Fact]
    public async Task ACorrectionOfAnotherAccountMakesNobodyOlder()
    {
        var (first, subject) = await world.LinkedAsync();
        using var teen = first;
        await teen.AnswerAgeAsync(DateTime.UtcNow.Year - 14);
        var secret = TestServer.NewSecret();
        foreach (var device in new[] { teen.Account.Secret, secret })
            await ExecuteAsync(Server.Database, "INSERT INTO privacy_devices (device, band, correction, kept_month) VALUES (sha256('privacy-device'::bytea || @hash), 3, 2, '2027-01-01')", ("hash", SHA256.HashData(device)));
        await teen.LinkAsync(Google, LinkServer.NewSubject(), await teen.ProveAsync(Apple, subject));
        Assert.Equal((short)AgeBand.YoungTeen, await BandAsync(teen.Id));
        Assert.True((await world.SignInAsync(await world.SignInRequestAsync(Apple, subject, secret))).Found);
        Assert.Equal((short)AgeBand.YoungTeen, await BandAsync(teen.Id));
    }

    /// <summary>A real correction, carried by a phone that was signed out of the corrected account into that of a child.</summary>
    [Fact]
    public async Task ACorrectionDoesNotTravelWithAPhone()
    {
        var (adult, adults) = await world.LinkedAsync();
        using var corrected = adult;
        await CorrectAsync(corrected.Id);
        var (first, subject) = await world.LinkedAsync();
        using var child = first;
        await child.AnswerAgeAsync(DateTime.UtcNow.Year - 8);

        using var carrier = await world.SignInAsync(Apple, adults);
        await corrected.SignOutOthersAsync();
        Assert.Equal(child.Id, (await world.SignInAsync(await world.SignInRequestAsync(Apple, subject, carrier.Account.Secret))).Session!.PlayerId);
        Assert.Equal((short)AgeBand.Child, await BandAsync(child.Id));
        await Refusal.IsAsync(StatusCode.FailedPrecondition, PrivacyErrorCodes.AnsweredBefore, () => child.AnswerAgeAsync(1990));
        Assert.Equal((short)AgeBand.Child, await BandAsync(child.Id));
    }

    /// <summary>A phone that remembers a teenager goes through an older account, corrected or not, and is signed out there.</summary>
    [Fact]
    public async Task APhoneDoesNotForgetAYoungerAccount()
    {
        foreach (var corrected in new AgeBand?[] { null, AgeBand.OldTeen, AgeBand.Adult })
        {
            var (adult, adults) = await world.LinkedAsync();
            using var older = adult;
            if (corrected is { } to) await CorrectAsync(older.Id, to);
            using var teen = await world.PlayerAsync(DateTime.UtcNow.Year - 14);
            var subject = LinkServer.NewSubject();
            await teen.LinkAsync(Apple, subject);
            using (var second = await world.SignInAsync(Apple, subject)) await second.SignOutOthersAsync();

            Assert.True((await world.SignInAsync(await world.SignInRequestAsync(Apple, adults, teen.Account.Secret))).Found);
            Assert.Equal((short)(corrected ?? AgeBand.YoungTeen), await BandAsync(older.Id)); // no phone undoes a correction
            await older.SignOutOthersAsync();
            using var next = await teen.LogInAsync();
            Assert.NotEqual(older.Id, next.Id);
            await next.AnswerAgeAsync(1990);
            Assert.Equal((short)AgeBand.YoungTeen, await BandAsync(next.Id));
        }
    }

    /// <summary>A thief answered as a child, the owner's phone was signed out and remembers that, and support puts it right.</summary>
    [Fact]
    public async Task ACorrectionHoldsInItsOwnAccount()
    {
        var (first, subject) = await world.LinkedAsync();
        using var owners = first;
        using var thief = await world.SignInAsync(Apple, subject);
        await thief.AnswerAgeAsync(DateTime.UtcNow.Year - 8);
        await thief.SignOutOthersAsync();
        await CorrectAsync(owners.Id);

        // The old phone, which remembers the child, and its app too.
        var request = await world.SignInRequestAsync(Apple, subject, owners.Account.Secret);
        request.PhoneSays = PlayerAgeBand.Child;
        Assert.Equal(owners.Id, (await world.SignInAsync(request)).Session!.PlayerId);
        using var owner = await owners.LogInAsync();
        await owner.SignOutOthersAsync();
        await thief.IsOutAsync();
        await owner.AnswerAgeAsync(1990);
        await owner.LinkAsync(Google, LinkServer.NewSubject(), await owner.ProveAsync(Apple, subject));
        using var another = await world.SignInAsync(Apple, subject);
        await another.SignOutOthersAsync();
        Assert.True((await world.SignInAsync(await world.SignInRequestAsync(Apple, subject, owners.Account.Secret))).Found); // out and in again
        Assert.Equal((short)AgeBand.Adult, await BandAsync(owners.Id));
        await another.AnswerAgeAsync(DateTime.UtcNow.Year - 14); // the player can still become younger
        Assert.Equal((short)AgeBand.YoungTeen, await BandAsync(owners.Id));
    }

    /// <summary>Calls of a lost phone that passed the look at the session, and then waited for the lock while the owner signed it out.</summary>
    [Fact]
    public async Task WhoWaitsWhileBeingSignedOutChangesNothing()
    {
        var (first, subject) = await world.LinkedAsync();
        using var owner = first;
        using var thief = await world.SignInAsync(Apple, subject);
        var privacy = thief.Client.Service<IPrivacyService>();
        var seen = await privacy.GetDeletionWarning(new() { Choice = DeletionChoice.Now });
        var link = new LinkRequest { RequestId = Guid.NewGuid(), Login = await thief.ProveAsync(Google, LinkServer.NewSubject()), Confirm = await thief.ProveAsync(Apple, subject) };
        await using var held = await HeldAsync(owner.Id);
        Task<Exception?>[] calls =
        [
            Record.ExceptionAsync(() => thief.AnswerAgeAsync(DateTime.UtcNow.Year - 8)),
            Record.ExceptionAsync(async () => await privacy.DeleteAccount(new() { RequestId = Guid.NewGuid(), Choice = DeletionChoice.Now, Seen = seen })),
            Record.ExceptionAsync(async () => await thief.Links.Link(link)),
            Record.ExceptionAsync(thief.SignOutOthersAsync),
        ];
        await held.UntilWaitingAsync(calls.Length);
        await held.EndAsync("DELETE FROM logins WHERE player_id = @me AND session_hash <> @session", ("me", owner.Id), ("session", SHA256.HashData(Base64Url.DecodeFromChars(owner.Account.Token))));
        Assert.All(await Task.WhenAll(calls), end => Assert.Equal(ErrorCodes.NotLoggedIn, Assert.IsType<RpcException>(end).Status.Detail));
        await owner.IsInAsync();
        Assert.Equal((short)AgeBand.Adult, await BandAsync(owner.Id));
    }

    /// <summary>The same when nobody signed it out, but its session ran out while it waited.</summary>
    [Fact]
    public async Task ASessionThatRanOutChangesNothing()
    {
        var (first, subject) = await world.LinkedAsync();
        using var one = first;
        using var two = await world.SignInAsync(Apple, subject);
        await using var held = await HeldAsync(one.Id);
        var waits = Record.ExceptionAsync(one.SignOutOthersAsync);
        await held.UntilWaitingAsync(1);
        await held.EndAsync("UPDATE logins SET session_expires_at = now() - interval '1 second' WHERE player_id = @me AND session_hash = @session",
            ("me", one.Id), ("session", SHA256.HashData(Base64Url.DecodeFromChars(one.Account.Token))));
        Assert.Equal(ErrorCodes.NotLoggedIn, Assert.IsType<RpcException>(await waits).Status.Detail);
        await two.IsInAsync();
    }

    /// <summary>A number is asked for while the account goes: nothing is written for an account that is gone (0015_privacy.sql).</summary>
    [Fact]
    public async Task NoNumberForAnAccountThatIsGone()
    {
        using var player = await world.PlayerAsync();
        await using var held = await HeldAsync(player.Id);
        await using (var scope = Server.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<AccountEraser>().EraseAsync(held.Command(player.Id), DateTimeOffset.UtcNow, default);
        var waits = Record.ExceptionAsync(async () => await player.Links.BeginProof(new() { RequestId = Guid.NewGuid(), Provider = Apple }));
        await Task.WhenAny(waits, held.UntilWaitingAsync(1));
        await held.EndAsync("SELECT 1");
        Assert.Equal(ErrorCodes.NotLoggedIn, Assert.IsType<RpcException>(await waits).Status.Detail);
        Assert.Equal(0L, await ScalarAsync<long>(Server.Database, "SELECT count(*) FROM link_numbers WHERE player_id = @me", ("me", player.Id)));
    }

    /// <summary>The link goes while a sign-in with it waits for the lock.</summary>
    [Fact]
    public async Task AnUnlinkedLoginOpensNothingAnyMore()
    {
        var (first, subject) = await world.LinkedAsync();
        using var owner = first;
        var request = await world.SignInRequestAsync(Apple, subject);
        await using var held = await HeldAsync(owner.Id);
        var waits = world.SignInAsync(request);
        await held.UntilWaitingAsync(1);
        await held.EndAsync("DELETE FROM account_links WHERE player_id = @me", ("me", owner.Id));
        Assert.False((await waits).Found);
        Assert.Equal(1L, await PhonesAsync(owner.Id));
    }

    [Fact]
    public async Task EachPhoneReadsItsOwnNews()
    {
        var (first, subject) = await world.LinkedAsync();
        using var one = first;
        using var two = await world.SignInAsync(Apple, subject);
        using var three = await world.SignInAsync(Apple, subject);
        Assert.Single((await two.LookAsync()).News);
        Assert.Empty((await two.Links.SeeNews(new() { RequestId = Guid.NewGuid(), UpTo = long.MaxValue })).News);
        Assert.Equal(2, (await one.LookAsync()).News.Length);
    }

    /// <summary>So the owner learns that somebody took the login off.</summary>
    [Fact]
    public async Task UnlinkingIsNews()
    {
        var (first, subject) = await world.LinkedAsync();
        using var owner = first;
        using var thief = await world.SignInAsync(Apple, subject);
        await owner.Links.SeeNews(new() { RequestId = Guid.NewGuid(), UpTo = long.MaxValue });
        Assert.Empty((await thief.UnlinkAsync(Apple, await thief.ProveAsync(Apple, subject))).News);
        var news = Assert.Single((await owner.LookAsync()).News);
        Assert.Equal((LinkNewsKind.Unlinked, Apple), (news.Kind, news.Provider));
        Assert.InRange(news.AtMs, DateTimeOffset.UtcNow.AddMinutes(-5).ToUnixTimeMilliseconds(), DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeMilliseconds());
    }

    [Fact]
    public async Task APhoneKeepsTheNewestNews()
    {
        var (first, subject) = await world.LinkedAsync();
        using var one = first;
        using var two = await world.SignInAsync(Apple, subject);
        await ExecuteAsync(Server.Database, "INSERT INTO link_news (player_id, login_id, kind, provider) SELECT player_id, id, 1, 'google' FROM logins, generate_series(1, 30) WHERE player_id = @me", ("me", one.Id));
        await two.LinkAsync(Google, LinkServer.NewSubject(), await two.ProveAsync(Apple, subject));
        var news = (await one.LookAsync()).News;
        Assert.Equal((20, LinkNewsKind.Linked), (news.Length, news[^1].Kind));
        Assert.Equal(20, (await two.LookAsync()).News.Length);
    }

    /// <summary>One phone too many signs in, and the one that goes sits in a live room.</summary>
    [Fact]
    public async Task AForgottenPhoneLeavesItsRoom()
    {
        await using var rooms = await RoomServer.StartAsync(world.Postgres, [.. world.Provider.Settings, ("Linking:MostPhones", "2")]);
        var (first, subject) = await world.LinkedAsync(on: rooms.Server);
        using var forgotten = first;
        using var second = await world.SignInAsync(Apple, subject, rooms.Server);
        var screen = new RoomScreen();
        var hub = rooms.Keeper.Open(forgotten.Id, Guid.NewGuid(), screen, () => { }, SHA256.HashData(Base64Url.DecodeFromChars(forgotten.Account.Token)));
        using var third = await world.SignInAsync(Apple, subject, rooms.Server);
        await forgotten.IsOutAsync();
        Assert.Equal((ErrorCodes.NotLoggedIn, ErrorCodes.NotLoggedIn), (hub.ClosedFor, screen.Closed));
        rooms.Keeper.Gone(hub);
    }

    /// <summary>Everything that can happen, and then a look into every table, every answer and every line of the log.</summary>
    [Fact]
    public async Task KeepsOnlyTheNumber()
    {
        await using var server = await world.StartAsync();
        // Every piece of a secret, so that one that is kept in part is found too: 12 letters of the text, 8 bytes of what it stands for.
        var pieces = new HashSet<string>(StringComparer.Ordinal);
        var answers = new List<string>();
        var (apple, google) = (LinkServer.NewSubject(), LinkServer.NewSubject());
        using var phone = await world.PlayerAsync(on: server);
        Cut(Base64Url.EncodeToString(phone.Account.Secret));
        Cut(phone.Account.Token);
        await phone.LinkAsync(Apple, apple);
        var link = new LinkRequest { RequestId = Guid.NewGuid(), Login = Keep(await phone.ProveAsync(Google, google)), Confirm = Keep(await phone.ProveAsync(Apple, apple)) };
        Answer(await phone.Links.Link(link));
        var signIn = await world.SignInRequestAsync(Google, google, on: server);
        Keep(signIn.Login);
        Cut(Base64Url.EncodeToString(signIn.DeviceSecret));
        var opened = await world.SignInAsync(signIn, server);
        Cut(opened.Session!.SessionToken);
        opened.Session.SessionToken = ""; // the one place where it belongs
        Answer(opened);
        // Refused ones, for each reason.
        await Record.ExceptionAsync(async () => await phone.Links.Link(link));
        using var other = await world.PlayerAsync(on: server);
        foreach (var request in new[]
        {
            new LinkRequest { RequestId = Guid.NewGuid(), Login = Keep(await other.ProveAsync(Apple, apple)) }, // taken
            new() { RequestId = Guid.NewGuid(), Login = Keep(await other.ProveAsync(Google, LinkServer.NewSubject())), PhoneSays = PlayerAgeBand.Child },
            new() { RequestId = Guid.NewGuid(), Login = signIn.Login }, // of another
        })
            Assert.IsType<RpcException>(await Record.ExceptionAsync(async () => await other.Links.Link(request)));
        var broken = Keep(await other.ProveAsync(Apple, apple));
        broken.Token = broken.Token[..^4] + "AAAA";
        Assert.IsType<RpcException>(await Record.ExceptionAsync(async () => await other.Links.Link(new() { RequestId = Guid.NewGuid(), Login = Keep(broken) })));
        // A fault in the middle, so that an error with its stack is in the log.
        await ExecuteAsync(server.Database, "ALTER TABLE link_news RENAME TO link_news_gone");
        var fault = new LinkRequest { RequestId = Guid.NewGuid(), Login = Keep(await other.ProveAsync(Apple, LinkServer.NewSubject())) };
        await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, async () => await other.Links.Link(fault));
        await ExecuteAsync(server.Database, "ALTER TABLE link_news_gone RENAME TO link_news");
        Answer(await phone.LookAsync());

        Assert.Equal("player_id provider subject", await ScalarAsync<string>(server.Database,
            "SELECT string_agg(column_name, ' ' ORDER BY ordinal_position) FROM information_schema.columns WHERE table_name = 'account_links'"));
        await using var source = NpgsqlDataSource.Create(server.Database);
        var tables = new List<string>();
        await using (var list = source.CreateCommand("SELECT tablename::text FROM pg_tables WHERE schemaname = 'public'"))
        await using (var row = await list.ExecuteReaderAsync())
            while (await row.ReadAsync()) tables.Add(row.GetString(0));
        var places = new Dictionary<string, string> { ["the log"] = string.Join('\n', world.Log.Lines), ["the answers"] = string.Join('\n', answers) };
        foreach (var table in tables) places[table] = await ScalarAsync<string>(server.Database, $"SELECT coalesce(string_agg(t::text, ' '), '') FROM {table} t");
        Assert.Contains("link_news", places["the log"]); // the fault is in it

        foreach (var (place, text) in places)
        {
            foreach (var known in new[] { "someone.private", "Some Private Name" })
                foreach (var form in new[] { known, Hex(known), Base64Url.EncodeToString(Encoding.UTF8.GetBytes(known)) })
                    Assert.False(text.Contains(form, StringComparison.OrdinalIgnoreCase), $"{place} holds {form}");
            Assert.Equal((place, null), (place, PieceIn(text)));
            foreach (var subject in new[] { apple, google })
                Assert.Equal(place == "account_links", text.Contains(subject, StringComparison.Ordinal) || text.Contains(Hex(subject), StringComparison.OrdinalIgnoreCase));
        }

        // The player's own file says that there is a link, and holds no part of the lock.
        var privacy = phone.Client.Service<IPrivacyService>();
        var export = await privacy.ExportData(new() { RequestId = Guid.NewGuid() });
        var file = new StringBuilder();
        for (var part = 0; part < export.Parts; part++) file.Append(Encoding.UTF8.GetString((await privacy.GetExportPart(new() { Id = export.Id, Part = part })).Content));
        Assert.Contains("\"account_links\"", file.ToString());
        Assert.Contains("\"provider\": \"google\"", file.ToString());
        Assert.DoesNotContain(google, file.ToString());

        LoginProof Keep(LoginProof proof)
        {
            foreach (var part in (string[])[.. proof.Token.Split('.')[1..], proof.Number]) Cut(part);
            return proof;
        }
        void Cut(string secret)
        {
            for (var i = 0; i + 12 <= secret.Length; i++) pieces.Add(secret.Substring(i, 12));
            foreach (var bytes in new[] { Encoding.UTF8.GetBytes(secret), Base64Url.DecodeFromChars(secret) })
                for (var i = 0; i + 8 <= bytes.Length; i++) pieces.Add(Convert.ToHexStringLower(bytes, i, 8)); // as the database shows bytes
        }
        string? PieceIn(string text)
        {
            var find = pieces.GetAlternateLookup<ReadOnlySpan<char>>();
            foreach (var length in new[] { 12, 16 })
                for (var i = 0; i + length <= text.Length; i++)
                    if (find.TryGetValue(text.AsSpan(i, length), out var piece)) return piece;
            return null;
        }
        void Answer<T>(T answer) => answers.Add(JsonSerializer.Serialize(answer));
        static string Hex(string text) => Convert.ToHexStringLower(Encoding.UTF8.GetBytes(text));
    }

    [Fact]
    public async Task ADeletedAccountLeavesTheLoginFree()
    {
        var (first, subject) = await world.LinkedAsync();
        using var phone = first;
        using var other = await world.SignInAsync(Apple, subject);
        await phone.LookAsync();
        var privacy = phone.Client.Service<IPrivacyService>();

        // While it waits, a new phone still gets in: only there can it be taken back when the old one is lost.
        await privacy.DeleteAccount(new() { RequestId = Guid.NewGuid(), Choice = DeletionChoice.AfterWait, Seen = await privacy.GetDeletionWarning(new() { Choice = DeletionChoice.AfterWait }) });
        using var third = await world.SignInAsync(Apple, subject);
        Assert.Equal(phone.Id, third.Id);
        Assert.Equal(PrivacyErrorCodes.AccountLeaves, (await third.LookAsync()).LinkRefused);

        await privacy.DeleteAccount(new() { RequestId = Guid.NewGuid(), Choice = DeletionChoice.Now, Seen = await privacy.GetDeletionWarning(new() { Choice = DeletionChoice.Now }) });
        foreach (var table in new[] { "logins", "account_links", "link_news", "link_numbers" })
            Assert.Equal(0L, await ScalarAsync<long>(Server.Database, $"SELECT count(*) FROM {table} WHERE player_id = @me", ("me", phone.Id)));
        await other.IsOutAsync();
        Assert.False((await world.SignInAsync(await world.SignInRequestAsync(Apple, subject))).Found);
        using var next = await world.PlayerAsync();
        Assert.True(Linked(await next.LinkAsync(Apple, subject), Apple));
        // And nothing links the old one again.
        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(Server.Database, "INSERT INTO account_links VALUES (@me, 'google', 'x')", ("me", phone.Id)));
    }

    [Fact]
    public async Task TellsStrangersNothing()
    {
        var (first, subject) = await world.LinkedAsync();
        using var mine = first;
        // A bad token gets one and the same answer, whether the login in it has an account or not.
        foreach (var login in new[] { subject, LinkServer.NewSubject() })
        {
            var request = await world.SignInRequestAsync(Apple, login);
            var good = request.Login.Token;
            request.Login.Token = good[..good.LastIndexOf('.')] + ".AAAA";
            await LinkRefusal.IsAsync(LinkingErrorCodes.NotProven, async () => await world.SignInAsync(request));
            request.Login = new() { Provider = Apple, Number = "made up", Token = good };
            await LinkRefusal.IsAsync(LinkingErrorCodes.NotProven, async () => await world.SignInAsync(request));
        }

        // Many tries are slowed down, for a new phone by its address and for a player.
        await using var strict = await world.StartAsync(("Linking:TriesPerMinutePerAddress", "3"), ("Linking:TriesPerMinutePerPlayer", "4"));
        var tries = new List<string?>();
        for (var i = 0; i < 6; i++)
            tries.Add((await Record.ExceptionAsync(async () => await world.SignInAsync(new() { RequestId = Guid.NewGuid(), DeviceSecret = TestServer.NewSecret(), Login = new() { Provider = Apple, Number = "a", Token = "b" } }, strict)) as RpcException)?.Status.Detail);
        Assert.Equal([.. Enumerable.Repeat(LinkingErrorCodes.NotProven, 3), .. Enumerable.Repeat(ErrorCodes.TooManyRequests, 3)], tries);
        using var guest = await world.PlayerAsync(on: strict); // playing goes on, and another player has tries of their own
        using var second = await world.PlayerAsync(on: strict);
        tries.Clear();
        for (var i = 0; i < 6; i++)
            tries.Add((await Record.ExceptionAsync(async () => await guest.Links.Link(new() { RequestId = Guid.NewGuid(), Login = new() { Provider = Apple, Number = "a", Token = "b" } })) as RpcException)?.Status.Detail);
        Assert.Equal([.. Enumerable.Repeat(LinkingErrorCodes.NotProven, 4), .. Enumerable.Repeat(ErrorCodes.TooManyRequests, 2)], tries);
        Assert.True(Linked(await second.LinkAsync(Apple, LinkServer.NewSubject()), Apple));
        await guest.LookAsync();
    }

    [Fact]
    public async Task ForgottenPhonesGoFirst()
    {
        await using var few = await world.StartAsync(("Linking:MostPhones", "3"));
        var (first, subject) = await world.LinkedAsync(on: few);
        using var phone = first;
        using var second = await world.SignInAsync(Apple, subject, few);
        using var third = await world.SignInAsync(Apple, subject, few);
        using var back = await phone.LogInAsync(); // the first one is used again
        using var fourth = await world.SignInAsync(Apple, subject, few);
        await second.IsOutAsync();
        foreach (var one in new[] { back, third, fourth }) await one.IsInAsync();
        Assert.Equal(3L, await ScalarAsync<long>(few.Database, "SELECT count(*) FROM logins WHERE player_id = @me", ("me", phone.Id)));
    }

    /// <summary>What every server is today: nothing is set, nothing is there, and guests play as before.</summary>
    [Fact]
    public async Task WithoutClientIdsThereIsNoLinking()
    {
        await using var server = await TestServer.StartAsync(await world.Postgres.NewDatabaseAsync());
        using var guest = await world.PlayerAsync(on: server);
        Assert.Empty((await guest.LookAsync()).Providers);
        await LinkRefusal.IsAsync(LinkingErrorCodes.Off, async () => await guest.Links.BeginProof(new() { RequestId = Guid.NewGuid(), Provider = Apple }));
        await LinkRefusal.IsAsync(LinkingErrorCodes.Off, async () => await guest.Links.Link(new() { RequestId = Guid.NewGuid(), Login = new() { Provider = Google } }));
        await LinkRefusal.IsAsync(LinkingErrorCodes.Off, async () => await world.BeginAsync(Google, TestServer.NewSecret(), server));
        await LinkRefusal.IsAsync(LinkingErrorCodes.Off, async () => await world.SignInAsync(new() { RequestId = Guid.NewGuid(), DeviceSecret = TestServer.NewSecret(), Login = new() { Provider = Apple } }, server));
        using var again = await guest.LogInAsync();
        Assert.Equal(guest.Id, again.Id);
    }

    [Fact]
    public async Task ARealServerTakesNoStandIn()
    {
        var database = await world.Postgres.NewDatabaseAsync();
        foreach (var address in new[] { world.Provider.Address(Apple), "https://keys.example.com/keys", "https://appleid.apple.com/auth/keys/", "http://appleid.apple.com/auth/keys" })
            await FailsAsync("KeysAddress", ("Linking:Apple:KeysAddress", address));
        // Also where one is allowed, it is on this machine.
        await FailsAsync("127.0.0.1", LinkKnobsFeature.Allowed, ("Linking:Google:KeysAddress", "https://keys.example.com/keys"));
        await FailsAsync("ClientIds", ("Linking:Google:ClientIds", "*"));
        await FailsAsync("ClientIds", ("Linking:Google:ClientIds", "a, b"));
        // Its own address and real client ids are fine. Nobody is called at the start.
        await using var server = await TestServer.StartAsync(database, ("Linking:Apple:ClientIds", "com.example.game"), ("Linking:Apple:KeysAddress", "https://appleid.apple.com/auth/keys"));
        using var guest = await world.PlayerAsync(on: server);
        Assert.Equal([(Apple, false, true)], (await guest.LookAsync()).Providers.Select(one => (one.Provider, one.IsLinked, one.IsOpen)));

        async Task FailsAsync(string because, params (string, string)[] settings) =>
            Assert.Contains(because, (await Assert.ThrowsAsync<OptionsValidationException>(() => TestServer.StartAsync(database, settings))).Message);
    }

    /// <summary>Holds the lock of a player, so that calls wait where a slow server would let them wait.</summary>
    private async Task<Held> HeldAsync(Guid player)
    {
        var source = NpgsqlDataSource.Create(Server.Database);
        var connection = await source.OpenConnectionAsync();
        var held = new Held(source, connection, await connection.BeginTransactionAsync());
        await held.RunAsync("SELECT FROM players WHERE id = @me FOR NO KEY UPDATE", ("me", player));
        return held;
    }

    private sealed class Held(NpgsqlDataSource source, NpgsqlConnection connection, NpgsqlTransaction transaction) : IAsyncDisposable
    {
        /// <summary>For code that wants a transaction of this player.</summary>
        public Func<string, NpgsqlCommand> Command(Guid player) => sql => new(sql, connection, transaction) { Parameters = { new("me", player) } };

        public async Task RunAsync(string sql, params (string Name, object Value)[] values)
        {
            await using var run = new NpgsqlCommand(sql, connection, transaction);
            foreach (var (name, value) in values) run.Parameters.AddWithValue(name, value);
            await run.ExecuteNonQueryAsync();
        }

        /// <summary>Until that many stand behind this one.</summary>
        public async Task UntilWaitingAsync(int count)
        {
            await using var look = source.CreateCommand("SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'");
            var end = DateTime.UtcNow.AddSeconds(60);
            while ((long)(await look.ExecuteScalarAsync())! < count)
            {
                Assert.True(DateTime.UtcNow < end, "nobody waits for the lock");
                await Task.Delay(20);
            }
        }

        /// <summary>What another phone does meanwhile, and lets the others go on.</summary>
        public async Task EndAsync(string sql, params (string Name, object Value)[] values)
        {
            await RunAsync(sql, values);
            await transaction.CommitAsync();
        }

        public async ValueTask DisposeAsync()
        {
            await transaction.DisposeAsync();
            await connection.DisposeAsync();
            await source.DisposeAsync();
        }
    }

    /// <summary>As support does it on the admin page.</summary>
    private async Task CorrectAsync(Guid player, AgeBand to = AgeBand.Adult)
    {
        var state = AgeBook.CorrectBySupport(new((AgeBand)await BandAsync(player)), to);
        await ExecuteAsync(Server.Database, "UPDATE privacy_players SET band = @band, correction = @correction WHERE player_id = @me", ("me", player), ("band", (short)state.Band), ("correction", state.Correction));
    }

    private Task<short> BandAsync(Guid player) => ScalarAsync<short>(Server.Database, "SELECT band FROM privacy_players WHERE player_id = @me", ("me", player));

    private static bool Linked(LinksInfo info, LoginProvider provider) => info.Providers.Any(one => one.Provider == provider && one.IsLinked);

    private Task<Guid> OwnerAsync(string provider, string subject) =>
        ScalarAsync<Guid>(Server.Database, "SELECT player_id FROM account_links WHERE provider = @provider AND subject = @subject", ("provider", provider), ("subject", subject));

    private Task<long> PhonesAsync(Guid player) => ScalarAsync<long>(Server.Database, "SELECT count(*) FROM logins WHERE player_id = @me", ("me", player));
}
