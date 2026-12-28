using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Net.Tests;
using NUnit.Framework;

namespace Game.Purchases.Tests
{
    /// <summary>The ticket T-113, line by line. The net code, the contracts, the texts and the config are the real ones; the stores and the server are PretendShop.</summary>
    public sealed class PurchaseFlowTests
    {
        private string _folder = "";

        private SynchronizationContext? _unity;

        /// <summary>Unity has a queue for whatever goes on after a wait. Without it all goes on at once, as these tests expect, and none can wait for itself.</summary>
        [SetUp]
        public void NewFolder()
        {
            _unity = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            Directory.CreateDirectory(_folder = Path.Combine(Path.GetTempPath(), "purchases-" + Guid.NewGuid().ToString("N")));
        }

        [TearDown]
        public void NoFolder()
        {
            SynchronizationContext.SetSynchronizationContext(_unity);
            Directory.Delete(_folder, true);
        }

        // Criterion 1

        [Test]
        public void ClosesLast([Values(PurchaseStore.Apple, PurchaseStore.Google)] PurchaseStore store, [Values(false, true)] bool tellsFirst)
        {
            var shop = new PretendShop(store);
            var phone = new Phone(shop, _folder);
            phone.Front.TellsFirst = tellsFirst;
            var news = phone.Buy();
            Assert.AreEqual(PurchaseEnd.Arrived, news.End);
            Assert.AreEqual((10L, true, "crystals_5"), (news.Crystals, news.WasDouble, news.Offer));
            CollectionAssert.AreEqual(new[] { "started", "paid", "booked", "finished" }, shop.Happened);
            Assert.AreEqual(1, phone.Heard.Count, "said once");
            Assert.AreEqual("Your purchase has arrived: 10 crystals.", news.Text(Phone.Words.Value));
        }

        /// <summary>Whatever the server says without Finish, the app leaves it open at the store: else Google would not pay it back, and Apple would not tell it again.</summary>
        [TestCase(PurchaseOutcome.Held, PurchaseEnd.Held)]
        [TestCase(PurchaseOutcome.MoneyBack, PurchaseEnd.MoneyBack)]
        [TestCase(PurchaseOutcome.NotPaid, PurchaseEnd.NotPaid)]
        [TestCase((PurchaseOutcome)99, PurchaseEnd.Held)]
        public void WhatIsNotGivenIsNotFinished(PurchaseOutcome outcome, PurchaseEnd end)
        {
            var shop = new PretendShop(PurchaseStore.Apple) { Instead = outcome };
            var phone = new Phone(shop, _folder);
            Assert.AreEqual(end, phone.Buy().End);
            phone.Flow.LookAgain();
            Assert.AreEqual(0, shop.Papers.Single().Finished);
            Assert.AreEqual(1, phone.Heard.Count, "the same again is no news");
            // It is asked anew at the next start, and may be given then.
            shop.Instead = null;
            Assert.AreEqual(PurchaseEnd.Arrived, new Phone(shop, _folder).Flow.News.Single().End);
            Assert.AreEqual(1, shop.Papers.Single().Finished);
        }

        [Test]
        public void AForgedOneIsNotFinishedEither()
        {
            var shop = new PretendShop(PurchaseStore.Google) { DeliveryRefused = PurchasesErrorCodes.NotGood };
            var phone = new Phone(shop, _folder);
            Assert.AreEqual(PurchaseEnd.NotGood, phone.Buy().End);
            Assert.AreEqual(0, shop.Papers.Single().Finished);
            Assert.AreEqual(1, shop.Server.Calls.Count(c => c == "DeliverPurchase"));
        }

        /// <summary>The store does not take the word. It is tried again, and nobody hears twice that something came.</summary>
        [Test]
        public void FinishingIsTriedAgain()
        {
            var shop = new PretendShop(PurchaseStore.Apple);
            var phone = new Phone(shop, _folder);
            phone.Front.FinishFault = new IOException();
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Buy().End);
            // Our server is down when it is tried again: what was said stays true.
            shop.Server.Offline = true;
            phone.Later(TimeSpan.FromMinutes(5));
            shop.Server.Offline = false;
            phone.Front.FinishFault = null;
            phone.Later(TimeSpan.FromMinutes(5));
            Assert.AreEqual(1, shop.Papers.Single().Finished);
            Assert.AreEqual(1, phone.Heard.Count);
            Assert.AreEqual(10, shop.Crystals[shop.Player]);
            phone.Front.Tell(shop.Papers.Single());
            Assert.AreEqual(1, shop.Papers.Single().Finished, "it is over, whatever the store says again");
        }

        /// <summary>
        /// T-183: each start counts for the limit until it is over. The answer to one got lost, so the player taps again: it is the same start, and one
        /// counts. After a no, for another pack, for another player or when the first one is nearly over it is a new one.
        /// </summary>
        [Test]
        public void ATapAfterNoAnswerIsTheSameStart()
        {
            var shop = new PretendShop(PurchaseStore.Google);
            var phone = new Phone(shop, _folder);
            void LoseTheStart()
            {
                shop.Server.Accidents.Enqueue(FakeServer.Accident.None); // the country is asked before each start
                for (var i = 0; i < 4; i++) shop.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer); // the connection itself tries so often
            }
            LoseTheStart();
            Assert.AreEqual(PurchaseEnd.NoAnswer, phone.Buy().End);
            Assert.AreEqual((1, 1), (shop.Starts.Count, shop.Held));
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Buy().End);
            Assert.AreEqual((1, 0), (shop.Starts.Count, shop.Held), "the same one, and it is paid");

            // For the next purchase a new one, although it is the same pack.
            Assert.AreEqual(PurchaseEnd.Cancelled, phone.Buy(InTheWindow.Cancels).End);
            Assert.AreEqual(2, shop.Starts.Count);

            // Nearly over: its window would stay open longer than it counts.
            LoseTheStart();
            Assert.AreEqual(PurchaseEnd.NoAnswer, phone.Buy().End);
            phone.Later(TimeSpan.FromMinutes(51));
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Buy().End);
            Assert.AreEqual(4, shop.Starts.Count);

            // Another pack is another start.
            LoseTheStart();
            Assert.AreEqual(PurchaseEnd.NoAnswer, phone.Buy().End);
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Buy(offer: "crystals_13").End);
            Assert.AreEqual(6, shop.Starts.Count);
            Assert.AreEqual(shop.Starts.Count, shop.Starts.Select(s => s.Id).Distinct().Count());

            // Somebody else signs in and taps the same pack: never with the start of the one before.
            LoseTheStart();
            Assert.AreEqual(PurchaseEnd.NoAnswer, phone.Buy().End);
            phone.SignIn("you");
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Buy().End);
            Assert.AreEqual((8, shop.Player, 10L), (shop.Starts.Count, shop.Starts[7].Player, shop.Crystals[shop.Player]));
        }

        /// <summary>A no of the server ends the request: the next tap is a new one. And a lost start for one banner is never taken for the same banner with other chances.</summary>
        [Test]
        public void ARefusedStartAndAnotherBannerAreNewStarts()
        {
            var shop = new PretendShop(PurchaseStore.Google);
            var phone = new Phone(shop, _folder);
            Guid[] Asked()
            {
                return shop.Server.Arrived.Where(a => a.Call.EndsWith("/StartPurchase", StringComparison.Ordinal)).Select(a => MessagePack.MessagePackSerializer.Deserialize<StartPurchaseRequest>(a.Bytes).RequestId).ToArray();
            }
            shop.Gate = PrivacyErrorCodes.OverLimit;
            Assert.AreEqual(PurchaseEnd.Refused, phone.Buy().End);
            shop.Gate = null;
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Buy().End);
            Assert.AreEqual(2, Asked().Distinct().Count());

            BannerInfo Seen(string id, string version, int pulls) => new BannerInfo { Id = id, Version = version, Counters = new PullCounters { Pulls = pulls } };
            foreach (var (then, now) in new[] { (Seen("a", "1", 0), Seen("a", "2", 0)), (Seen("a", "2", 0), Seen("b", "2", 0)), (Seen("b", "2", 0), Seen("b", "2", 1)) })
            {
                shop.Server.Accidents.Enqueue(FakeServer.Accident.None);
                for (var i = 0; i < 4; i++) shop.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
                Assert.AreEqual(PurchaseEnd.NoAnswer, phone.Flow.BuyAsync("crystals_5", then).Result.End);
                var before = shop.Starts.Count;
                Assert.AreEqual(PurchaseEnd.Arrived, phone.Flow.BuyAsync("crystals_5", now).Result.End);
                Assert.AreEqual(before + 1, shop.Starts.Count);
                var asked = shop.Starts[before].Asked;
                Assert.AreEqual((now.Id, now.Version, now.Counters.Pulls), (asked.Banner, asked.BannerVersion, asked.SeenPulls));
            }
        }

        // Criterion 2

        /// <summary>
        /// The app ends at every step, and the next run at each of its steps too. A step is before and after each call to our server and to the store, and right after the
        /// money was taken. The third run is whole. What was paid is there once, and finished; what was not paid is not there.
        /// </summary>
        [Test]
        public void KilledAnywhere([Values(PurchaseStore.Apple, PurchaseStore.Google)] PurchaseStore store, [Values(InTheWindow.Pays, InTheWindow.Waits)] InTheWindow act, [Values(false, true)] bool tellsFirst)
        {
            var runs = 0;
            for (var first = 1; ; first++)
            {
                var wasWhole = false;
                for (var second = 1; ; second++, runs++)
                {
                    var folder = Path.Combine(_folder, first + "-" + second);
                    var shop = new PretendShop(store);
                    var one = new Phone(shop, folder, first);
                    one.Front.TellsFirst = tellsFirst;
                    one.Front.Next = act;
                    if (!one.IsEnded) _ = one.Flow.BuyAsync("crystals_5");
                    wasWhole = !one.IsEnded;
                    foreach (var paper in shop.Papers.Where(p => p.Money == Money.Waits)) paper.Money = Money.Taken; // the parent says yes while the app is closed
                    var two = new Phone(shop, folder, second);
                    var last = new Phone(shop, folder);

                    var where = $"ended at step {first}, then at step {second}: {string.Join(", ", shop.Happened)}";
                    Assert.LessOrEqual(shop.Papers.Count, 1, where);
                    Assert.AreEqual(shop.Papers.Count * 10, shop.Crystals.Values.Sum(), where);
                    Assert.IsTrue(shop.Papers.All(p => p.Finished > 0), where);
                    if (shop.Happened.Contains("finished")) Assert.Less(shop.Happened.IndexOf("booked"), shop.Happened.IndexOf("finished"), where);
                    // The player can go on: nothing is left that blocks the pack.
                    Assert.AreEqual(PurchaseEnd.Arrived, last.Buy().End, where);
                    if (!two.IsEnded) break;
                }
                if (wasWhole) break;
            }
            Assert.Greater(runs, 60);
        }

        /// <summary>No answer, or none that anybody heard: the same request again, or a new one, gives it once.</summary>
        [Test]
        public void ALostAnswerGivesOnce([Values(1, 4)] int lost)
        {
            var shop = new PretendShop(PurchaseStore.Google);
            var phone = new Phone(shop, _folder);
            phone.Front.StaysOpen = new TaskCompletionSource<bool>();
            var buying = phone.Flow.BuyAsync("crystals_5");
            for (var i = 0; i < lost; i++) shop.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            phone.Front.StaysOpen.SetResult(true);
            Assert.AreEqual(lost == 4 ? PurchaseEnd.NotConfirmed : PurchaseEnd.Arrived, buying.Result.End);
            phone.Later(PurchaseFlow.FirstPause);
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Flow.News.Single().End, "the newer word takes the place of the older one");
            Assert.AreEqual(10, shop.Crystals[shop.Player]);
            Assert.AreEqual(1, shop.Papers.Single().Finished);
        }

        /// <summary>One that gets no answer, or an answer that is no end, holds up no other.</summary>
        [Test]
        public void OneThatHangsHoldsUpNoOther([Values(PurchasesErrorCodes.StoreAway, ErrorCodes.TryAgain, ErrorCodes.Internal)] string code)
        {
            var shop = new PretendShop(PurchaseStore.Apple);
            var stuck = shop.NewPaper("crystals_5", null, Money.Taken);
            stuck.Refused = code;
            shop.NewPaper("crystals_13", null, Money.Taken);
            var phone = new Phone(shop, _folder);
            Assert.AreEqual((0, 1), (stuck.Finished, shop.Papers[1].Finished));
            stuck.Refused = null;
            phone.Later(PurchaseFlow.FirstPause);
            Assert.AreEqual(2, shop.Papers.Count(p => p.Finished == 1));
            Assert.AreEqual(36, shop.Crystals[shop.Player]);
        }

        [Test]
        public void TheAppGoesOnTryingLessAndLessOften()
        {
            var shop = new PretendShop(PurchaseStore.Google);
            var phone = new Phone(shop, _folder);
            shop.DeliveryRefused = PurchasesErrorCodes.StoreAway;
            Assert.AreEqual(PurchaseEnd.NotConfirmed, phone.Buy().End);
            int Tries() => shop.Server.Calls.Count(c => c == "DeliverPurchase");
            var before = Tries();
            for (var i = 0; i < 3600; i++) phone.Later(TimeSpan.FromSeconds(1));
            Assert.That(Tries() - before, Is.InRange(12, 30));
            shop.DeliveryRefused = null;
            phone.Later(PurchaseFlow.LongestPause);
            Assert.AreEqual(1, shop.Papers.Single().Finished);
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Flow.News.Single().End);
        }

        // Criterion 3

        [Test]
        public void WaitingEnds([Values(PurchaseStore.Apple, PurchaseStore.Google)] PurchaseStore store, [Values(false, true)] bool closed, [Values("approved", "approved, and the server knows first", "declined", "run out")] string how)
        {
            var shop = new PretendShop(store);
            var phone = new Phone(shop, _folder);
            var news = phone.Buy(InTheWindow.Waits);
            Assert.AreEqual(PurchaseEnd.Waits, news.End);
            var until = shop.Server.TimeMs + 72 * PretendShop.Hour;
            Assert.AreEqual(until, news.UntilMs);
            Assert.AreEqual("This purchase is not paid yet. It waits for the payment, or for approval, such as from a parent, until then. You can buy other packs meanwhile.", news.Text(Phone.Words.Value, _ => "then"));
            Assert.AreEqual(0, shop.Crystals.Count);

            // Hours later it still waits, with the same end, also after a new start of the app. That is no news, the pack shows it.
            phone.Later(TimeSpan.FromHours(5));
            phone = new Phone(shop, _folder);
            Assert.IsTrue(phone.Flow.IsWaiting("crystals_5", out var still));
            Assert.AreEqual(until, still);
            Assert.IsEmpty(phone.Flow.News);

            var paper = shop.Papers.Single();
            if (how == "declined")
            {
                paper.Money = Money.Never;
                // Google tells our server. Apple tells nobody.
                if (store == PurchaseStore.Google) shop.Starts.Single().Step = "over";
            }
            else if (how == "run out")
            {
                paper.Money = Money.Never;
                if (!closed) phone.Later(TimeSpan.FromHours(68));
                else shop.Server.TimeMs += 68 * PretendShop.Hour;
            }
            else paper.Money = Money.Taken;
            if (how.EndsWith("first", StringComparison.Ordinal)) shop.BookWithoutTheApp(paper);
            if (closed) phone = new Phone(shop, _folder);
            else if (how == "approved") phone.Front.Tell(paper);
            else phone.Flow.LookAgain();

            var waits = store == PurchaseStore.Apple && how == "declined"; // nobody knows it: it is said until when, and holds
            Assert.AreEqual(waits, phone.Flow.IsWaiting("crystals_5", out _));
            if (how.StartsWith("approved", StringComparison.Ordinal))
            {
                Assert.AreEqual(10, shop.Crystals[shop.Player]);
                Assert.AreEqual(1, paper.Finished);
                // Google's was finished by the server, so the store does not tell the app any more.
                var end = store == PurchaseStore.Google && how != "approved" ? PurchaseEnd.WaitOver : PurchaseEnd.Arrived;
                Assert.AreEqual(end, phone.Flow.News.Single().End);
            }
            else
            {
                Assert.AreEqual(0, shop.Crystals.Count);
                if (waits) Assert.IsEmpty(phone.Flow.News);
                else Assert.AreEqual(PurchaseEnd.WaitOver, phone.Flow.News.Single().End);
            }
            if (!waits) Assert.AreEqual(PurchaseEnd.Arrived, phone.Buy().End, "the pack is free again");
        }

        /// <summary>The word "it waits" gets lost, or the app ends before it goes out. It goes out again until there is an answer, and the time counts from the first one.</summary>
        [Test]
        public void TheServerHearsThatItWaits([Values(FakeServer.Accident.LostOnTheWay, FakeServer.Accident.LostAnswer)] FakeServer.Accident accident, [Values(false, true)] bool closed)
        {
            var shop = new PretendShop(PurchaseStore.Apple);
            var phone = new Phone(shop, _folder);
            phone.Front.StaysOpen = new TaskCompletionSource<bool>();
            phone.Front.Next = InTheWindow.Waits;
            var buying = phone.Flow.BuyAsync("crystals_5");
            for (var i = 0; i < 4; i++) shop.Server.Accidents.Enqueue(accident);
            phone.Front.StaysOpen.SetResult(true);
            Assert.AreEqual(PurchaseEnd.Waits, buying.Result.End);
            Assert.IsNull(buying.Result.UntilMs, "nobody knows it yet");
            var first = shop.Server.TimeMs;
            if (closed)
            {
                shop.Server.TimeMs += 20 * 60_000;
                phone = new Phone(shop, _folder);
            }
            else phone.Later(TimeSpan.FromMinutes(20));
            Assert.AreEqual("waits", shop.Starts.Single().Step);
            Assert.IsTrue(phone.Flow.IsWaiting("crystals_5", out var until));
            Assert.AreEqual((accident == FakeServer.Accident.LostAnswer ? first : first + 20 * 60_000) + 72 * PretendShop.Hour, until);
        }

        /// <summary>The word came after an hour, and the server silently does nothing. The parent can still say yes, so the app keeps the pack closed by itself, not for ever.</summary>
        [Test]
        public void TooLateForTheServer()
        {
            var shop = new PretendShop(PurchaseStore.Apple);
            var phone = new Phone(shop, _folder);
            phone.Front.StaysOpen = new TaskCompletionSource<bool>();
            phone.Front.Next = InTheWindow.Waits;
            var buying = phone.Flow.BuyAsync("crystals_5");
            phone.Later(TimeSpan.FromHours(2)); // the window was open for so long
            phone.Front.StaysOpen.SetResult(true);
            var until = shop.Server.TimeMs + 72 * PretendShop.Hour;
            Assert.AreEqual((PurchaseEnd.Waits, (long?)until), (buying.Result.End, buying.Result.UntilMs));
            Assert.IsFalse(shop.Page().Offers[0].Waits);

            phone = new Phone(shop, _folder);
            var windows = phone.Front.Windows;
            Assert.AreEqual((PurchaseEnd.Waits, (long?)until), (phone.Buy().End, phone.Buy().UntilMs));
            Assert.AreEqual(windows, phone.Front.Windows);
            phone.Later(TimeSpan.FromHours(73));
            Assert.IsFalse(phone.Flow.IsWaiting("crystals_5", out _));
            phone.Flow.LookAgain();
            Assert.AreEqual(PurchaseEnd.WaitOver, phone.Flow.News.Last().End);
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Buy().End);
        }

        /// <summary>At Google the token proves that it waits. Said without one, a wrong word would block the cancelling for three days.</summary>
        [Test]
        public void OnlyApplesWaitingIsSaid()
        {
            var shop = new PretendShop(PurchaseStore.Google);
            var phone = new Phone(shop, _folder);
            var news = phone.Buy(InTheWindow.WaitsAndTheWindowSaysNoMore);
            Assert.AreEqual(PurchaseEnd.Waits, news.End);
            Assert.AreEqual("waits", shop.Starts.Single().Step);
            CollectionAssert.DoesNotContain(shop.Server.Calls, "SayPurchaseWaits");
        }

        /// <summary>The parent is quicker than the word to the server.</summary>
        [Test]
        public void ApprovedBeforeTheServerHeardThatItWaits()
        {
            var shop = new PretendShop(PurchaseStore.Apple);
            var phone = new Phone(shop, _folder);
            phone.Front.StaysOpen = new TaskCompletionSource<bool>();
            phone.Front.Next = InTheWindow.Waits;
            _ = phone.Flow.BuyAsync("crystals_5");
            for (var i = 0; i < 4; i++) shop.Server.Accidents.Enqueue(FakeServer.Accident.LostOnTheWay);
            phone.Front.StaysOpen.SetResult(true);
            shop.Papers.Single().Money = Money.Taken;
            phone.Front.Tell(shop.Papers.Single());
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Flow.News.Single().End, "and nobody reads any more that it waits");
            phone.Later(TimeSpan.FromMinutes(5));
            Assert.IsFalse(phone.Flow.IsWaiting("crystals_5", out _));
            Assert.AreEqual(10, shop.Crystals[shop.Player]);
        }

        // Criterion 4

        [Test]
        public void EveryEndHasAText()
        {
            foreach (PurchaseEnd end in Enum.GetValues(typeof(PurchaseEnd)))
            {
                var text = new PurchaseNews(end).Text(Phone.Words.Value);
                StringAssert.DoesNotContain("[[", text);
                StringAssert.DoesNotContain("crystal", text, end.ToString());
                Assert.IsTrue(end == PurchaseEnd.Arrived || end == PurchaseEnd.WaitOver || !text.Contains("arrive"), text);
            }
            foreach (var code in typeof(PurchasesErrorCodes).GetFields().Select(f => (string)f.GetValue(null)!)) Assert.IsTrue(Phone.Words.Value.HasText("refused." + code), code);
            Assert.AreEqual("This cannot be bought now. Nothing was paid.", new PurchaseNews(PurchaseEnd.Refused) { Code = "something_newer" }.Text(Phone.Words.Value));
        }

        [TestCase(InTheWindow.Cancels, PurchaseEnd.Cancelled)]
        [TestCase(InTheWindow.IsDeclined, PurchaseEnd.Declined)]
        [TestCase(InTheWindow.FindsNoStore, PurchaseEnd.NoStore)]
        public void NothingWasPaid(InTheWindow act, PurchaseEnd end)
        {
            var shop = new PretendShop(PurchaseStore.Google);
            var phone = new Phone(shop, _folder);
            Assert.AreEqual(end, phone.Buy(act).End);
            Assert.AreEqual("over", shop.Starts.Single().Step, "the limit is free at once");
            Assert.AreEqual(end, phone.Flow.News.Single().End);
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Buy().End);
        }

        /// <summary>Without an answer of our server the store does not open, whether the network is gone or the server is down.</summary>
        [Test]
        public void NoAnswerNoWindow([Values(FakeServer.Accident.LostOnTheWay, FakeServer.Accident.Silence, FakeServer.Accident.TryAgain, FakeServer.Accident.LostAnswer)] FakeServer.Accident accident, [Values(0, 1)] int at)
        {
            var shop = new PretendShop(PurchaseStore.Apple);
            var phone = new Phone(shop, _folder);
            for (var i = 0; i < at; i++) shop.Server.Accidents.Enqueue(FakeServer.Accident.None);
            for (var i = 0; i < 4; i++) shop.Server.Accidents.Enqueue(accident);
            Assert.AreEqual(PurchaseEnd.NoAnswer, phone.Buy().End);
            Assert.AreEqual(0, phone.Front.Windows);
            shop.Server.Accidents.Clear();
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Buy().End);
        }

        /// <summary>A start that never went out does not go out at the next start of the app: it would open no window, hold the limit, and end a newer one.</summary>
        [Test]
        public void AnOldStartIsNotSentAgain([Values(false, true)] bool closed)
        {
            var shop = new PretendShop(PurchaseStore.Apple);
            var phone = new Phone(shop, _folder);
            shop.Server.Accidents.Enqueue(FakeServer.Accident.None); // the country
            for (var i = 0; i < 4; i++) shop.Server.Accidents.Enqueue(FakeServer.Accident.LostOnTheWay);
            Assert.AreEqual(PurchaseEnd.NoAnswer, phone.Buy().End);
            if (closed) _ = new Phone(shop, _folder);
            else phone.SignIn("me");
            Assert.IsEmpty(shop.Starts);
        }

        /// <summary>A child, a country, a limit of one's own: the word is the server's, and the app says it as it stands in the texts.</summary>
        [TestCase(PrivacyErrorCodes.NotForThisAccount, "This is not available for this account.")]
        [TestCase(PrivacyErrorCodes.CountryClosed, "This is not available in your country.")]
        [TestCase(PrivacyErrorCodes.OverLimit, "Your own limit for this month is reached.")]
        [TestCase(PrivacyErrorCodes.AccountLeaves, "This account is about to be deleted. Take that back in the settings first.")]
        [TestCase(PrivacyErrorCodes.Closed, "This is not open now.")]
        [TestCase(PurchasesErrorCodes.TooMany, "You started too many purchases today. Nothing was paid. Try again tomorrow.")]
        public void TheGateIsTheServers(string code, string text)
        {
            var shop = new PretendShop(PurchaseStore.Apple) { Gate = code };
            var phone = new Phone(shop, _folder);
            var news = phone.Buy();
            Assert.AreEqual((PurchaseEnd.Refused, code, text), (news.End, news.Code, news.Text(Phone.Words.Value)));
            Assert.AreEqual(0, phone.Front.Windows);
            Assert.AreEqual(code, phone.Flow.Offers!.Offers[0].Refused, "the shop knows it from now on");
            // An old no of the server decides nothing: it is asked again each time.
            shop.Gate = null;
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Buy().End);
        }

        [Test]
        public void AnOldAppOpensNoWindow()
        {
            var shop = new PretendShop(PurchaseStore.Apple);
            var phone = new Phone(shop, _folder);
            shop.Server.Accidents.Enqueue(FakeServer.Accident.UpdateNeeded);
            Assert.AreEqual(PurchaseEnd.UpdateNeeded, phone.Buy().End);
            Assert.AreEqual(PurchaseEnd.Refused, phone.Buy(offer: "newer_than_this_app").End);
            Assert.AreEqual(0, phone.Front.Windows);
        }

        [Test]
        public void APhoneWithoutAStore()
        {
            var phone = new Phone(new PretendShop(PurchaseStore.Apple), _folder, hasStore: false);
            Assert.AreEqual(PurchaseEnd.NoStore, phone.Buy().End);
            phone.Flow.LookAgain();
            CollectionAssert.DoesNotContain(phone.Shop.Server.Calls, "StartPurchase");
        }

        [Test]
        public void TheServerIsGoneWhileThePlayerPays([Values(false, true)] bool closed)
        {
            var shop = new PretendShop(PurchaseStore.Apple);
            var phone = new Phone(shop, _folder);
            phone.Front.StaysOpen = new TaskCompletionSource<bool>();
            var buying = phone.Flow.BuyAsync("crystals_5");
            shop.Server.Offline = true;
            phone.Front.StaysOpen.SetResult(true);
            Assert.AreEqual(PurchaseEnd.NotConfirmed, buying.Result.End);
            Assert.AreEqual(0, shop.Papers.Single().Finished);
            shop.Server.Offline = false;
            if (closed) phone = new Phone(shop, _folder);
            else phone.Later(PurchaseFlow.LongestPause);
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Flow.News.Single().End);
        }

        /// <summary>The store fails in the middle. Nobody says "nothing was paid", the start is not cancelled, and what was paid is found.</summary>
        [Test]
        public void TheStoreDoesNotKnow()
        {
            var shop = new PretendShop(PurchaseStore.Google);
            var phone = new Phone(shop, _folder);
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Buy(InTheWindow.PaysAndTheStoreFails).End);
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Buy(InTheWindow.PaysAndTheWindowHangs).End);
            Assert.AreEqual(PurchaseEnd.Unknown, phone.Buy(InTheWindow.NobodyKnows).End);
            Assert.AreEqual("open", shop.Starts.Last().Step);
            // It was paid after all, and the store finds that out later.
            shop.NewPaper("crystals_5", shop.Starts.Last().Id, Money.Taken);
            phone.Later(PurchaseFlow.FirstPause);
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Flow.News.Last().End);
            Assert.AreEqual(20, shop.Crystals[shop.Player]);
        }

        [Test]
        public void AStoreThatSaysNothingStopsNobody()
        {
            var shop = new PretendShop(PurchaseStore.Google);
            var phone = new Phone(shop, _folder);
            phone.Front.Fault = new IOException();
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Buy().End);
            Assert.IsNull(shop.Countries.Last(), "the store does not say it, and the server decides what follows");
            var paper = shop.NewPaper("crystals_13", null, Money.Taken);
            phone.Flow.LookAgain();
            Assert.AreEqual(0, paper.Finished);
            phone.Front.Fault = null;
            phone.Later(PurchaseFlow.FirstPause);
            Assert.AreEqual(1, paper.Finished, "the store was asked again");
        }

        /// <summary>The player comes back from the store, so the app looks and begins to deliver. Only then the window says that it was paid. The tap ends all the same.</summary>
        [Test]
        public void PaidWhileItIsDeliveredAlready([Values(false, true)] bool listsWithoutId)
        {
            var shop = new PretendShop(PurchaseStore.Google);
            var phone = new Phone(shop, _folder);
            phone.Front.ListsWithoutId = listsWithoutId;
            phone.Front.SaysLate = new TaskCompletionSource<bool>();
            var buying = phone.Flow.BuyAsync("crystals_5");
            var slow = new TaskCompletionSource<bool>();
            shop.Server.Slow = () => slow.Task;
            phone.Flow.LookAgain();
            phone.Front.SaysLate.SetResult(true);
            Assert.IsFalse(buying.IsCompleted);
            shop.Server.Slow = () => Task.CompletedTask;
            slow.SetResult(true);
            Assert.IsTrue(buying.IsCompleted, "the tap has an end");
            Assert.AreEqual(PurchaseEnd.Arrived, buying.Result.End);
            Assert.IsFalse(phone.Flow.IsBusy);
            Assert.AreEqual((1, 10L), (phone.Flow.News.Count, shop.Crystals[shop.Player]));
        }

        /// <summary>The window never says a word, and the store's list has the purchase.</summary>
        [Test]
        public void TheListKnowsWhatTheWindowDoesNotSay()
        {
            var shop = new PretendShop(PurchaseStore.Google);
            var phone = new Phone(shop, _folder);
            phone.Front.SaysLate = new TaskCompletionSource<bool>();
            var buying = phone.Flow.BuyAsync("crystals_5");
            phone.Flow.LookAgain();
            Assert.IsTrue(buying.IsCompleted);
            Assert.AreEqual(PurchaseEnd.Arrived, buying.Result.End);
            phone.Front.SaysLate.SetResult(true);
            Assert.AreEqual((1, 1), (phone.Heard.Count, shop.Papers.Single().Finished), "the late word is no news");
        }

        /// <summary>Nothing from the store for a long time: the shop is free again. What the window says in the end still counts.</summary>
        [TestCase(InTheWindow.Pays, PurchaseEnd.Arrived)]
        [TestCase(InTheWindow.Waits, PurchaseEnd.Waits)]
        [TestCase(InTheWindow.Cancels, PurchaseEnd.Cancelled)]
        [TestCase(InTheWindow.NobodyKnows, PurchaseEnd.Unknown)]
        public void AWindowThatNeverCloses(InTheWindow act, PurchaseEnd end)
        {
            var shop = new PretendShop(PurchaseStore.Apple);
            var phone = new Phone(shop, _folder) { StoreIsSilent = true };
            phone.Front.StaysOpen = new TaskCompletionSource<bool>();
            phone.Front.Next = act;
            var buying = phone.Flow.BuyAsync("crystals_5");
            Assert.IsTrue(buying.IsCompleted);
            Assert.AreEqual(PurchaseEnd.Unknown, buying.Result.End);
            Assert.IsFalse(phone.Flow.IsBusy);
            Assert.AreEqual("open", shop.Starts.Single().Step, "it may still be paid");
            phone.Flow.Read(buying.Result);
            phone.Front.StaysOpen.SetResult(true);
            if (end == PurchaseEnd.Unknown) Assert.IsEmpty(phone.Flow.News, "that was said");
            else Assert.AreEqual(end, phone.Flow.News.Single().End);
            Assert.AreEqual(act == InTheWindow.Waits, phone.Flow.IsWaiting("crystals_5", out _));
            phone.Front.Next = InTheWindow.Pays;
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Buy(offer: "crystals_13").End);
        }

        /// <summary>It came by itself long before, and then the window says "cancelled", or that it waits.</summary>
        [TestCase(InTheWindow.Cancels)]
        [TestCase(InTheWindow.NobodyKnows)]
        public void ALateWordTakesNothingBack(InTheWindow act)
        {
            var shop = new PretendShop(PurchaseStore.Apple);
            var phone = new Phone(shop, _folder) { StoreIsSilent = true };
            phone.Front.StaysOpen = new TaskCompletionSource<bool>();
            phone.Front.Next = act;
            _ = phone.Flow.BuyAsync("crystals_5");
            phone.Front.Tell(shop.NewPaper("crystals_5", shop.Starts.Single().Id, Money.Taken));
            phone.Front.StaysOpen.SetResult(true);
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Flow.News.Single().End);
        }

        [Test]
        public void TheOperatorsWordsAreShown()
        {
            var shop = new PretendShop(PurchaseStore.Apple) { Closed = new SwitchedOff { Text = "We repair the shop until noon." } };
            var phone = new Phone(shop, _folder);
            Assert.AreEqual("We repair the shop until noon.", phone.Buy().Text(Phone.Words.Value));
            shop.Closed.Text = "";
            Assert.AreEqual("This cannot be bought now. Nothing was paid.", phone.Buy().Text(Phone.Words.Value));
        }

        [Test]
        public void TooFastIsNoFaultOfTheConnection()
        {
            var shop = new PretendShop(PurchaseStore.Apple) { Gate = ErrorCodes.TooManyRequests };
            Assert.AreEqual("That was a little fast. Try again in a moment.", new Phone(shop, _folder).Buy().Text(Phone.Words.Value));
        }

        /// <summary>The word that a window was cancelled gets lost and the app ends: the next start frees the limit, and not only after an hour.</summary>
        [Test]
        public void ALostCancelIsSaidAtTheNextStart()
        {
            var shop = new PretendShop(PurchaseStore.Google);
            var phone = new Phone(shop, _folder);
            phone.Front.StaysOpen = new TaskCompletionSource<bool>();
            phone.Front.Next = InTheWindow.Cancels;
            var buying = phone.Flow.BuyAsync("crystals_5");
            shop.Server.Offline = true;
            phone.Front.StaysOpen.SetResult(true);
            Assert.AreEqual(PurchaseEnd.Cancelled, buying.Result.End);
            Assert.AreEqual("open", shop.Starts.Single().Step);
            shop.Server.Offline = false;
            _ = new Phone(shop, _folder);
            Assert.AreEqual("over", shop.Starts.Single().Step);
        }

        /// <summary>The store tells of it at every start, as long as it is not finished. Whoever has read it does not read it again, and what is new is said.</summary>
        [Test]
        public void ReadOnceIsEnough([Values(PurchaseOutcome.Held, PurchaseOutcome.MoneyBack, PurchaseOutcome.NotPaid)] PurchaseOutcome outcome)
        {
            var shop = new PretendShop(PurchaseStore.Apple) { Instead = outcome };
            _ = new Phone(shop, _folder).Buy();
            var phone = new Phone(shop, _folder);
            phone.Flow.Read(phone.Flow.News.Single()); // the first run ended before anybody read it
            for (var start = 0; start < 3; start++) Assert.IsEmpty(new Phone(shop, _folder).Flow.News);
            StringAssert.DoesNotContain("key-", File.ReadAllText(Path.Combine(_folder, "purchases", "waits")));
            Assert.AreEqual(1, new Phone(shop, _folder, who: "somebody else").Flow.News.Count, "he has not read it");
            shop.Instead = null;
            Assert.AreEqual(PurchaseEnd.Arrived, new Phone(shop, _folder).Flow.News.Single().End);
            _ = new Phone(shop, _folder);
            StringAssert.DoesNotContain("told " + shop.Player.ToString("N"), File.ReadAllText(Path.Combine(_folder, "purchases", "waits")), "the store tells no more of it");
        }

        // Criterion 5

        [Test]
        public void NoSecondStart()
        {
            var shop = new PretendShop(PurchaseStore.Apple);
            var phone = new Phone(shop, _folder);
            phone.Front.StaysOpen = new TaskCompletionSource<bool>();
            var first = phone.Flow.BuyAsync("crystals_5");
            Assert.IsTrue(phone.Flow.IsBusy);
            foreach (var offer in new[] { "crystals_5", "crystals_13" })
            {
                var second = phone.Flow.BuyAsync(offer);
                Assert.IsTrue(second.IsCompleted, "a second window is open");
                Assert.AreEqual(PurchaseEnd.Busy, second.Result.End);
            }
            phone.Front.StaysOpen.SetResult(true);
            Assert.AreEqual(PurchaseEnd.Arrived, first.Result.End);
            Assert.IsFalse(phone.Flow.IsBusy);
            Assert.AreEqual((1, 1), (phone.Front.Windows, shop.Papers.Count));
        }

        /// <summary>The second tap comes before the server has answered the first one.</summary>
        [Test]
        public void TwoQuickTaps()
        {
            var shop = new PretendShop(PurchaseStore.Apple);
            var phone = new Phone(shop, _folder);
            var slow = new TaskCompletionSource<bool>();
            shop.Server.Slow = () => slow.Task;
            var (first, second) = (phone.Flow.BuyAsync("crystals_5"), phone.Flow.BuyAsync("crystals_5"));
            Assert.IsTrue(second.IsCompleted, "a second start is on its way");
            Assert.AreEqual(PurchaseEnd.Busy, second.Result.End);
            shop.Server.Slow = () => Task.CompletedTask;
            slow.SetResult(true);
            Assert.AreEqual(PurchaseEnd.Arrived, first.Result.End);
            Assert.AreEqual(1, shop.Starts.Count);
        }

        [Test]
        public void WhatWaitsCannotBeStartedAgain([Values(PurchaseStore.Apple, PurchaseStore.Google)] PurchaseStore store)
        {
            var shop = new PretendShop(store);
            var phone = new Phone(shop, _folder);
            var until = phone.Buy(InTheWindow.Waits).UntilMs;
            var again = phone.Buy();
            Assert.AreEqual((PurchaseEnd.Waits, until), (again.End, again.UntilMs));
            Assert.AreEqual(1, phone.Front.Windows);
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Buy(offer: "crystals_13").End, "the others can");
        }

        /// <summary>Paid and not confirmed, or held: a second tap would take the money twice.</summary>
        [Test]
        public void WhatIsPaidAndNotSettledCannotBeStartedAgain([Values(false, true)] bool held)
        {
            var shop = new PretendShop(PurchaseStore.Apple);
            var phone = new Phone(shop, _folder);
            if (held) shop.Instead = PurchaseOutcome.Held;
            else shop.DeliveryRefused = PurchasesErrorCodes.StoreAway;
            Assert.AreEqual(held ? PurchaseEnd.Held : PurchaseEnd.NotConfirmed, phone.Buy().End);
            Assert.AreEqual(PurchaseEnd.Unsettled, phone.Buy().End);
            Assert.AreEqual(1, shop.Papers.Count);
            (shop.Instead, shop.DeliveryRefused) = (null, null);
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Buy(offer: "crystals_13").End);
            phone.Flow.LookAgain();
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Buy().End);
        }

        /// <summary>Support has settled it with the store, which tells nothing of it any more.</summary>
        [Test]
        public void WhatSupportSettledIsFreeAgain()
        {
            var shop = new PretendShop(PurchaseStore.Apple) { Instead = PurchaseOutcome.Held };
            var phone = new Phone(shop, _folder);
            phone.Buy();
            shop.Instead = null;
            shop.Papers.Single().Finished = 1;
            phone.Flow.LookAgain();
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Buy().End);
        }

        // Criterion 6

        [Test]
        public void OtherAccount([Values(PurchaseStore.Apple, PurchaseStore.Google)] PurchaseStore store)
        {
            var shop = new PretendShop(store);
            var phone = new Phone(shop, _folder);
            phone.Front.StaysOpen = new TaskCompletionSource<bool>();
            var buying = phone.Flow.BuyAsync("crystals_5");
            shop.Server.Offline = true;
            phone.Front.StaysOpen.SetResult(true);
            Assert.AreEqual(PurchaseEnd.NotConfirmed, buying.Result.End);
            var first = shop.Player;
            shop.Server.Offline = false;

            var other = new Phone(shop, _folder, who: "somebody else");
            Assert.AreNotEqual(first, shop.Player);
            var news = other.Flow.News.Single();
            Assert.AreEqual((PurchaseEnd.OtherAccount, 0L), (news.End, news.Crystals));
            Assert.AreEqual("This purchase was started with another account. It went to that account, not to this one.", news.Text(Phone.Words.Value));
            Assert.AreEqual(10, shop.Crystals[first]);
            Assert.IsFalse(shop.Crystals.ContainsKey(shop.Player));
            Assert.AreEqual(1, shop.Papers.Single().Finished);
        }

        /// <summary>Another one signs in while the app runs: nothing of the first one is told to him, and what waits is not his.</summary>
        [Test]
        public void AnotherOneSignsInMeanwhile()
        {
            var shop = new PretendShop(PurchaseStore.Apple);
            var phone = new Phone(shop, _folder);
            var first = shop.Player;
            phone.Buy(InTheWindow.Waits, "crystals_13");
            shop.DeliveryRefused = PurchasesErrorCodes.StoreAway;
            phone.Buy();
            phone.SignOut();
            shop.DeliveryRefused = null;
            phone.Flow.LookAgain();
            Assert.AreEqual(0, shop.Papers.Last().Finished, "nobody is signed in");
            phone.SignIn("somebody else");
            Assert.AreEqual(PurchaseEnd.OtherAccount, phone.Flow.News.Single().End);
            Assert.AreEqual(10, shop.Crystals[first]);
            Assert.IsFalse(phone.Flow.IsWaiting("crystals_13", out _));
            phone.SignIn("me");
            Assert.IsTrue(phone.Flow.IsWaiting("crystals_13", out var until));
            Assert.IsNotNull(until);
        }

        /// <summary>The window is open, and meanwhile the account is another one.</summary>
        [Test]
        public void AnotherOneSignsInUnderTheWindow([Values(PurchaseStore.Apple, PurchaseStore.Google)] PurchaseStore store, [Values(InTheWindow.Pays, InTheWindow.Waits)] InTheWindow act)
        {
            var shop = new PretendShop(store);
            var phone = new Phone(shop, _folder);
            var first = shop.Player;
            phone.Front.Next = act;
            phone.Front.StaysOpen = new TaskCompletionSource<bool>();
            var buying = phone.Flow.BuyAsync("crystals_5");
            phone.SignIn("somebody else");
            phone.Front.StaysOpen.SetResult(true);
            Assert.AreEqual(act == InTheWindow.Pays ? PurchaseEnd.OtherAccount : PurchaseEnd.Waits, buying.Result.End);
            shop.Papers.Single().Money = Money.Taken;
            phone.Flow.LookAgain();
            Assert.AreEqual((PurchaseEnd.OtherAccount, 10L, 1), (phone.Flow.News.Last().End, shop.Crystals.Single(c => c.Key == first).Value, shop.Papers.Single().Finished));
        }

        /// <summary>A page with a fault hears of the news first. The purchase goes on.</summary>
        [Test]
        public void AScreenThatFailsStopsNothing()
        {
            var shop = new PretendShop(PurchaseStore.Apple);
            var phone = new Phone(shop, _folder);
            phone.Flow.Changed += () => throw new InvalidOperationException();
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Buy().End);
            Assert.AreEqual(1, shop.Papers.Single().Finished);
        }

        /// <summary>Boot takes the folder away with a deleted account. Then the running app does not write it again.</summary>
        [Test]
        public void ADeletedAccountLeavesNoNote()
        {
            var shop = new PretendShop(PurchaseStore.Apple);
            var phone = new Phone(shop, _folder);
            phone.Buy(InTheWindow.Waits);
            phone.SignOut();
            Directory.Delete(Path.Combine(_folder, "purchases"), true);
            phone.SignIn("somebody else");
            phone.Buy(InTheWindow.Waits, "crystals_13");
            StringAssert.DoesNotContain("crystals_5", File.ReadAllText(Path.Combine(_folder, "purchases", "waits")));
        }

        /// <summary>The account goes while the window is open, and the window ends in "waits": nothing about it is written any more.</summary>
        [Test]
        public void ADeletedAccountUnderTheWindowLeavesNoNote([Values(PurchaseStore.Apple, PurchaseStore.Google)] PurchaseStore store, [Values(false, true)] bool somebodyIsIn)
        {
            var shop = new PretendShop(store);
            var phone = new Phone(shop, _folder);
            phone.Front.StaysOpen = new TaskCompletionSource<bool>();
            phone.Front.Next = InTheWindow.Waits;
            _ = phone.Flow.BuyAsync("crystals_5");
            // As PhoneNotes.ForgetAccount does. PurchasesFeature says it to AccountPlaces.
            phone.Flow.ForgetAccount();
            if (Directory.Exists(Path.Combine(_folder, "purchases"))) Directory.Delete(Path.Combine(_folder, "purchases"), true);
            if (somebodyIsIn) phone.SignIn("somebody else");
            phone.Front.StaysOpen.SetResult(true);
            Assert.IsFalse(Directory.Exists(Path.Combine(_folder, "purchases")));
            if (!somebodyIsIn) phone.SignIn("somebody else");
            Assert.IsFalse(Directory.Exists(Path.Combine(_folder, "purchases")));
            Assert.IsEmpty(phone.Flow.News);
            StringAssert.Contains("AccountPlaces.AddMemory(\"Purchases\", () => _flow?.ForgetAccount())", File.ReadAllText(Phone.InRepo("client/Assets/Game/Purchases/PurchasesFeature.cs")));
        }

        /// <summary>Signed out while a delivery is on its way: it goes out again after the next sign-in, and the tap has its end.</summary>
        [Test]
        public void ASignOutCutsADeliveryOff()
        {
            var shop = new PretendShop(PurchaseStore.Apple);
            var phone = new Phone(shop, _folder);
            phone.Front.StaysOpen = new TaskCompletionSource<bool>();
            var buying = phone.Flow.BuyAsync("crystals_5");
            var slow = new TaskCompletionSource<bool>();
            shop.Server.Slow = () => slow.Task;
            shop.Server.Accidents.Enqueue(FakeServer.Accident.Fault);
            phone.Front.StaysOpen.SetResult(true);
            phone.SignOut();
            shop.Server.Slow = () => Task.CompletedTask;
            slow.SetResult(true);
            Assert.IsFalse(buying.IsCompleted);
            Assert.IsEmpty(phone.Flow.News);
            phone.Later(TimeSpan.Zero); // in again
            Assert.IsTrue(buying.IsCompleted);
            Assert.AreEqual((PurchaseEnd.Arrived, 1), (buying.Result.End, shop.Papers.Single().Finished));
        }

        /// <summary>It waits for cash and our server has not heard of it yet when another one signs in: the pack does not wait for him.</summary>
        [Test]
        public void WhatWaitsIsNotTheNextOnes()
        {
            var shop = new PretendShop(PurchaseStore.Google);
            var phone = new Phone(shop, _folder);
            phone.Front.StaysOpen = new TaskCompletionSource<bool>();
            phone.Front.Next = InTheWindow.Waits;
            _ = phone.Flow.BuyAsync("crystals_5");
            shop.Server.Offline = true;
            phone.Front.StaysOpen.SetResult(true);
            shop.Server.Offline = false;
            phone.SignIn("somebody else");
            Assert.AreEqual("waits", shop.Starts.Single().Step);
            Assert.IsFalse(phone.Flow.IsWaiting("crystals_5", out _));
            Assert.IsEmpty(phone.Flow.News);
        }

        /// <summary>The receipt of the one before comes when another one is in. He is told what holds for him.</summary>
        [Test]
        public void AReceiptOfTheOneBefore()
        {
            var shop = new PretendShop(PurchaseStore.Apple);
            var phone = new Phone(shop, _folder);
            phone.Front.StaysOpen = new TaskCompletionSource<bool>();
            _ = phone.Flow.BuyAsync("crystals_5");
            var slow = new TaskCompletionSource<bool>();
            shop.Server.Slow = () => slow.Task;
            phone.Front.StaysOpen.SetResult(true);
            var first = shop.Player;
            phone.Flow.Tick(shop.Player = Guid.NewGuid());
            shop.Server.Slow = () => Task.CompletedTask;
            slow.SetResult(true);
            Assert.AreEqual(PurchaseEnd.OtherAccount, phone.Flow.News.Single().End);
            Assert.IsTrue(phone.Heard.All(n => n.End == PurchaseEnd.OtherAccount));
            Assert.AreEqual((10L, 1), (shop.Crystals[first], shop.Papers.Single().Finished));
        }

        /// <summary>Another one is in when the server says yes to the tap of the first: no window opens for him.</summary>
        [Test]
        public void AnotherOneSignsInBeforeTheWindow()
        {
            var shop = new PretendShop(PurchaseStore.Apple);
            var phone = new Phone(shop, _folder);
            phone.Front.StaysOpen = null;
            var slow = new TaskCompletionSource<bool>();
            shop.Server.Slow = () => slow.Task;
            var buying = phone.Flow.BuyAsync("crystals_5");
            phone.Flow.Tick(Guid.NewGuid());
            shop.Server.Slow = () => Task.CompletedTask;
            slow.SetResult(true);
            Assert.AreEqual(PurchaseEnd.NoAnswer, buying.Result.End);
            Assert.AreEqual((0, 0), (phone.Front.Windows, shop.Papers.Count));
            Assert.IsEmpty(phone.Flow.News, "it was not his tap");
        }

        // Criterion 7

        /// <summary>The app comes to the front, or somebody signs in: the account at the store can be another one, and what was bought outside is judged by it.</summary>
        [Test]
        public void SaysTheCountryAgain([Values(false, true)] bool signIn)
        {
            var shop = new PretendShop(PurchaseStore.Google);
            var phone = new Phone(shop, _folder);
            phone.Buy();
            shop.CountryOfTheStore = "ELSEWHERE";
            shop.NewPaper("crystals_13", null, Money.Taken);
            if (signIn)
            {
                phone.SignOut();
                phone.Later(TimeSpan.Zero);
            }
            else phone.Flow.LookAgain();
            Assert.AreEqual("ELSEWHERE", shop.Countries.Last());
            CollectionAssert.AreEqual(new[] { "SayCountry", "DeliverPurchase" }, shop.Server.Calls.Where(c => c == "SayCountry" || c == "DeliverPurchase").Skip(2).Take(2));
        }

        [Test]
        public void SaysTheCountry()
        {
            var shop = new PretendShop(PurchaseStore.Google);
            var phone = new Phone(shop, _folder);
            Assert.IsEmpty(shop.Countries, "whoever buys nothing is not asked");
            shop.Server.Arrived.Clear();
            phone.Buy();
            CollectionAssert.AreEqual(new[] { "SayCountry", "StartPurchase" }, shop.Server.Calls.Take(2));
            CollectionAssert.AreEqual(new[] { "SECRETLAND" }, shop.Countries);
            // The account at the store is another one now.
            shop.CountryOfTheStore = "ELSEWHERE";
            phone.Buy();
            Assert.AreEqual("ELSEWHERE", shop.Countries.Last());
            // One that was bought outside is judged by it too.
            shop.NewPaper("crystals_13", null, Money.Taken);
            shop.Server.Arrived.Clear();
            _ = new Phone(shop, _folder);
            CollectionAssert.AreEqual(new[] { "Login", "SayCountry", "DeliverPurchase" }, shop.Server.Calls.Take(3));
            // The country gets no answer. What was started with us does not need it; the other waits, or Google would pay it back.
            var mine = shop.NewPaper("crystals_5", shop.Starts.Last().Id, Money.Taken);
            var outside = shop.NewPaper("crystals_5", null, Money.Taken);
            shop.CountryRefused = true;
            phone = new Phone(shop, _folder);
            Assert.AreEqual((1, 0), (mine.Finished, outside.Finished));
            shop.CountryRefused = false;
            phone.Later(PurchaseFlow.FirstPause);
            Assert.AreEqual(1, outside.Finished);
            shop.Server.Offline = true;
            Assert.IsTrue(phone.Flow.RefreshAsync().IsCompleted);
            shop.Server.Offline = false;
            Assert.IsTrue(phone.Flow.RefreshAsync().Result);
            Assert.IsFalse(phone.Flow.Offers!.Offers[0].IsDouble);
        }

        // Criterion 8

        /// <summary>Everything that lies on the phone at every moment in which it could be ended, and every line of the log.</summary>
        [Test]
        public void WritesNoSecrets([Values(PurchaseStore.Apple, PurchaseStore.Google)] PurchaseStore store, [Values(InTheWindow.Pays, InTheWindow.Waits, InTheWindow.PaysAndTheStoreFails)] InTheWindow act, [Values(false, true)] bool offline)
        {
            var files = 0;
            for (var step = 1; ; step++)
            {
                var folder = Path.Combine(_folder, step.ToString());
                var shop = new PretendShop(store);
                var phone = new Phone(shop, folder, step);
                if (phone.IsEnded) continue;
                phone.Front.Next = act;
                phone.Front.FinishFault = new IOException("signature-of-a-fault");
                phone.Front.StaysOpen = new TaskCompletionSource<bool>();
                _ = phone.Flow.BuyAsync("crystals_5");
                shop.Server.Offline = offline;
                phone.Front.StaysOpen.SetResult(true);
                foreach (var file in Directory.Exists(folder) ? Directory.GetFiles(folder, "*", SearchOption.AllDirectories) : Array.Empty<string>())
                {
                    files++;
                    HasNoSecret(Path.GetFileName(file) + " " + Encoding.UTF8.GetString(File.ReadAllBytes(file)));
                }
                foreach (var line in phone.Log) HasNoSecret(line);
                if (!phone.IsEnded) break;
            }
            if (act == InTheWindow.Waits && store == PurchaseStore.Apple) Assert.Greater(files, 0, "the note of what waits is there, so this test sees files");
        }

        private static void HasNoSecret(string text)
        {
            foreach (var secret in new[] { "signature", "key-", "SECRETLAND" }) StringAssert.DoesNotContain(secret, text);
        }

        /// <summary>The stand-in is in the tests, and what goes into a build has no store at all until the real one comes.</summary>
        /// <summary>"Deliver again" says what became of each, also of what came by itself and nobody has read.</summary>
        [Test]
        public void DeliverAgainSaysWhatItFound([Values(PurchaseStore.Apple, PurchaseStore.Google)] PurchaseStore store)
        {
            var shop = new PretendShop(store);
            var phone = new Phone(shop, _folder);
            Assert.AreEqual((StoreAnswer.Looked, 0), Look(phone));

            // Paid with the app closed: it hears of it only now.
            shop.NewPaper("crystals_5", null, Money.Taken);
            var bad = shop.NewPaper("crystals_13", null, Money.Taken);
            bad.Refused = PurchasesErrorCodes.NotGood;
            var look = phone.Flow.DeliverAgainAsync().Result;
            CollectionAssert.AreEquivalent(new[] { (PurchaseEnd.Arrived, 10L, "crystals_5"), (PurchaseEnd.NotGood, 0L, "crystals_13") }, look.Found.Select(n => (n.News.End, n.News.Crystals, n.Offer)));
            Assert.AreEqual((1, 0), (shop.Papers[0].Finished, bad.Finished));
            foreach (var one in look.Found) phone.Flow.Read(one.News);
            Assert.IsEmpty(phone.Flow.News);

            // What cannot be settled is said each time.
            Assert.AreEqual(PurchaseEnd.NotGood, phone.Flow.DeliverAgainAsync().Result.Found.Single().News.End);
            bad.Refused = PurchasesErrorCodes.StoreAway;
            Assert.AreEqual((StoreAnswer.Looked, 1), Look(phone));
            bad.Refused = null;
            phone.Later(TimeSpan.FromMinutes(5));
            Assert.AreEqual(1, bad.Finished, "it goes on by itself");
            Assert.AreEqual(PurchaseEnd.Arrived, phone.Flow.DeliverAgainAsync().Result.Found.Single().News.End, "and what nobody has read is told");

            (StoreAnswer, int) Look(Phone on) => on.Flow.DeliverAgainAsync().Result is var it ? (it.Answer, it.Found.Count) : default;
        }

        [Test]
        public void DeliverAgainWithoutAStore()
        {
            var shop = new PretendShop(PurchaseStore.Apple);
            Assert.AreEqual(StoreAnswer.NoStore, new Phone(shop, _folder, hasStore: false).Flow.DeliverAgainAsync().Result.Answer);
            var phone = new Phone(shop, _folder);
            phone.Front.Fault = new InvalidOperationException("signature-in-the-words-of-a-fault");
            Assert.AreEqual(StoreAnswer.Silent, phone.Flow.DeliverAgainAsync().Result.Answer);
            // It is asked again without the player.
            phone.Front.Fault = null;
            shop.NewPaper("crystals_5", null, Money.Taken);
            phone.Later(TimeSpan.FromMinutes(1));
            Assert.AreEqual(1, shop.Papers.Single().Finished);
        }

        [Test]
        public void ThePricesAreThoseOfTheStore()
        {
            var phone = new Phone(new PretendShop(PurchaseStore.Google), _folder);
            phone.Front.Prices["crystals_13"] = " ";
            CollectionAssert.AreEqual(new[] { ("crystals_5", "2,29 \u20ac", 2.29m) }, phone.Flow.PricesAsync().Result.Select(p => (p.Key, p.Value.Text, p.Value.Amount)));
            phone.Front.Fault = new InvalidOperationException("no");
            Assert.IsEmpty(phone.Flow.PricesAsync().Result);
            Assert.IsEmpty(new Phone(phone.Shop, _folder, hasStore: false).Flow.PricesAsync().Result);
        }

        /// <summary>The files go with a deleted account. What memory still knew of it would be written to the phone again with the next note.</summary>
        [Test]
        public void ADeletedAccountLeavesNoNotes()
        {
            var phone = new Phone(new PretendShop(PurchaseStore.Google), _folder);
            var player = phone.Player!.Value;
            var folder = Path.Combine(_folder, "own-notes");
            var notes = new WaitNotes(folder, _ => { });
            var flow = new PurchaseFlow(phone.Connection, phone.Front, () => Task.FromResult(Phone.Config.Value), notes, _ => { }, () => TimeSpan.Zero);
            notes.Add(new WaitNote(player, "crystals_5", Guid.NewGuid(), long.MaxValue));
            notes.Told(player, "key-1", PurchaseEnd.Arrived);
            flow.ForgetAccount();
            Assert.IsEmpty(notes.Of(player));
            Assert.IsFalse(notes.WasTold(player, "key-1", PurchaseEnd.Arrived));
            Directory.Delete(folder, true);
            notes.Save();
            Assert.IsEmpty(new WaitNotes(folder, _ => { }).Of(player));
        }

        [Test]
        public void TheStandInIsInNoBuild()
        {
            var game = Phone.InRepo("client/Assets/Game");
            var stores = Directory.GetFiles(game, "*.cs", SearchOption.AllDirectories).Where(f => File.ReadAllText(f).Contains(": IPhoneStore\n")).Select(f => f.Substring(game.Length + 1).Replace('\\', '/'));
            CollectionAssert.AreEqual(new[] { "Purchases/Tests/Logic/PretendShop.cs", "Purchases/Tests/PurchaseSceneTests.cs" }, stores.OrderBy(f => f, StringComparer.Ordinal).Where(f => !f.StartsWith("UnityStore/", StringComparison.Ordinal)));
            StringAssert.Contains("UNITY_INCLUDE_TESTS", File.ReadAllText(Path.Combine(game, "Purchases/Tests/Game.Purchases.Tests.asmdef")));
        }
    }
}
