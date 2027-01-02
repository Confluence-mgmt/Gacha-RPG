using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Contracts;
using Game.Impact;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using MessagePack;
using NUnit.Framework;

namespace Game.SummonScreens.Tests
{
    /// <summary>The portal (docs/DESIGN_ADDON.md, 8): its order and its times, and that no pull is ever lost or doubled.</summary>
    public sealed class RevealTests
    {
        private string _folder = "";
        private (Action<Sound, float>? Opened, Func<bool>? Still, Func<bool>? Calm) _unity;

        [SetUp]
        public void NewPhone()
        {
            _folder = Path.Combine(Path.GetTempPath(), "pulls-" + Guid.NewGuid().ToString("N"));
            _unity = (RevealPopUp.Opened, RevealPopUp.Still, RevealPopUp.Calm);
        }

        /// <summary>In Unity SummonFeature says these three once for the whole app: as they were, not empty.</summary>
        [TearDown]
        public void ThrowAway()
        {
            (RevealPopUp.Opened, RevealPopUp.Still, RevealPopUp.Calm) = _unity;
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        private static RevealCard Card(SummonTier tier, bool isNew = false, bool featured = false) => new RevealCard("u01", tier, featured, isNew, ReceivedAs.Unit);

        /// <summary>At the end they come one after the other, the best one last with its ring, each a little too large at first. A tap shows all and does nothing else. In their order nothing changes.</summary>
        [Test]
        public void AllOfThemComeOneAfterTheOther([Values("waits", "taps", "still")] string how, [Values(0, 1, 2, 3)] int glass)
        {
            using var menu = new PaperMenu(PaperMenu.Glasses[glass].Glass);
            menu.Start();
            RevealPopUp.Still = () => how == "still";
            var (seen, again) = (0, 0);
            var cards = Enumerable.Range(0, 10).Select(i => Card(i == 9 ? SummonTier.Ascended : SummonTier.Star4)).ToArray();
            menu.Desk.Open(new RevealPopUp(cards, null, () => seen++, () => again++));
            menu.Pass(400);
            menu.Tap("Open");
            while (!menu.Has("Card/1"))
            {
                if (menu.Has("Close")) menu.Tap("Close");
                menu.Pass(16);
            }
            Assert.AreEqual(1, seen, "known from the first moment: nothing is lost when the app goes now");
            bool IsThere(int card) => menu.Place("Card/" + card).X < 2000;
            int Count() => Enumerable.Range(1, 10).Count(IsThere);
            if (how == "still")
            {
                Assert.AreEqual(10, Count(), "with less movement they simply stand there");
                return;
            }
            Assert.That(Count(), Is.LessThan(4));
            Assert.IsTrue(IsThere(10) && !IsThere(1), "the best one is the last");
            if (how == "taps")
            {
                menu.Tap("Again");
                menu.Pass(16);
                Assert.AreEqual((10, 0), (Count(), again), "a finger in a hurry buys nothing");
                Assert.IsTrue(menu.Has("Card/1"));
                menu.Tap("Again");
                menu.Pass(300);
                Assert.AreEqual(1, again);
                return;
            }
            var (last, largest, ring) = (Count(), 0f, 0f);
            for (var t = 0; t < 1400; t += 10)
            {
                menu.Pass(10);
                Assert.That(Count() - last, Is.InRange(0, 1));
                if (Count() < 10) Assert.IsFalse(IsThere(1));
                last = Count();
                if (IsThere(1)) largest = Math.Max(largest, menu.Place("Card/1").Width);
                if (menu.Place("Best/Ring").X < 2000) Assert.AreEqual(menu.Place("Card/1").MiddleX, menu.Place("Best/Ring").MiddleX, 1, "round the best one");
                if (menu.Place("Best/Ring").X < 2000) ring = Math.Max(ring, menu.Place("Best/Ring").Width);
            }
            Assert.AreEqual(10, last);
            Assert.That(largest, Is.InRange(268, 288));
            Assert.AreEqual(250, menu.Place("Card/1").Width, .5f);
            Assert.That(ring, Is.InRange(390, 481));
            Assert.That(menu.Place("Best/Ring").X, Is.GreaterThan(2000), "once");
            menu.Built();
            menu.Pass(1000);
            Assert.AreEqual(0, menu.Built(), "then nothing is built any more");
        }

        /// <summary>One alone stands whole in the middle and not as one small card of three, and who is sure with every pull has no way to the sure one.</summary>
        [Test]
        public void OneAloneHasAllOfTheGlass([Values(1, 90)] int sureAt)
        {
            foreach (var (_, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass);
                menu.Start();
                RevealPopUp.Still = () => true;
                menu.Desk.Open(new RevealPopUp(new[] { new RevealCard("u07", SummonTier.Star5, false, true, ReceivedAs.Unit) }, (0, sureAt), null, null));
                menu.Pass(400);
                while (!menu.Has("Card/1"))
                {
                    if (menu.Has("Open")) menu.Tap("Open");
                    if (menu.Has("Close")) menu.Tap("Close");
                    menu.Pass(16);
                }
                menu.Pass(1500);
                var hero = menu.Place("Card/1");
                Assert.AreEqual(Things.Figure("u07"), menu.Part("Card/1").Art);
                Assert.That(hero.Height, Is.GreaterThan(glass.Height * .33f));
                Assert.AreEqual(glass.Width / 2, hero.MiddleX, 2);
                Assert.That(menu.Place("Stars/1").Y, Is.GreaterThan(hero.Y + hero.Height * 1600 / 1694), "under his feet and not on him");
                Assert.That(menu.Place("Name/1").Bottom, Is.LessThan(menu.Place(sureAt > 1 ? "Guarantee" : "Close").Y));
                Assert.AreEqual(sureAt > 1, menu.Has("Guarantee"));
            }
        }

        /// <summary>Two different things never have one picture (R120): the Storm Glass came out of the portal as a sword.</summary>
        [Test]
        public void AnItemComesAsItself([Values(1, 2)] int count)
        {
            using var menu = new PaperMenu();
            menu.Start();
            RevealPopUp.Still = () => true;
            menu.Desk.Open(new RevealPopUp(Enumerable.Repeat(new RevealCard("eq_storm_glass", SummonTier.Star4, false, true, ReceivedAs.Item), count).ToArray(), null, null, null));
            menu.Pass(400);
            while (!menu.Has("Card/1"))
            {
                if (menu.Has("Open")) menu.Tap("Open");
                if (menu.Has("Close")) menu.Tap("Close");
                menu.Pass(16);
            }
            Assert.AreEqual("item_storm_glass", menu.Part("Card/1").Art);
        }

        /// <summary>One new unit: wait, open, rings, landing, the whole picture, all. In the seconds of the add-on.</summary>
        [Test]
        public void Order()
        {
            var one = new Reveal(new[] { Card(SummonTier.Star4, isNew: true) });
            one.Advance(60_000);
            Assert.AreEqual(Beat.Wait, one.Beat, "the player opens it, nobody else");
            one.Hurry();
            Assert.AreEqual(Beat.Wait, one.Beat);
            one.Open();
            var seen = new List<(Beat, int)>();
            for (var t = 0; t < 4200; t += 100)
            {
                if (seen.Count == 0 || seen[^1].Item1 != one.Beat) seen.Add((one.Beat, t));
                one.Advance(100);
            }
            CollectionAssert.AreEqual(new[] { (Beat.Open, 0), (Beat.Rings, 400), (Beat.Arrive, 1600), (Beat.Art, 2600), (Beat.All, 4100) }, seen);

            // Known: straight on.
            var known = new Reveal(new[] { Card(SummonTier.Ascended) });
            CollectionAssert.AreEqual(new[] { Beat.Wait, Beat.Open, Beat.Rings, Beat.Arrive, Beat.All }, Beats(known).Select(b => b.Beat));

            // Eleven: the many run by in 0.35 s each, a rarer one stops the run, and the best comes last with an opening of its own.
            var cards = RevealCard.Of(Reply(SummonTier.Star5, SummonTier.Star3, SummonTier.Ascended, SummonTier.Star4, SummonTier.Star3), new PlayerStore(null!));
            CollectionAssert.AreEqual(new[] { SummonTier.Star3, SummonTier.Star3, SummonTier.Star4, SummonTier.Star5, SummonTier.Ascended }, cards.Select(c => c.Tier));
            var many = Beats(new Reveal(cards));
            CollectionAssert.AreEqual(new[]
            {
                (Beat.Wait, 0), (Beat.Open, 0), (Beat.Rings, 0), (Beat.Run, 0), (Beat.Run, 1), (Beat.Run, 2),
                (Beat.Meet, 3), (Beat.Open, 4), (Beat.Rings, 4), (Beat.Arrive, 4), (Beat.Art, 4), (Beat.All, 4),
            }, many);
            Assert.AreEqual(350, Reveal.TimeOf(Beat.Run));

            // One picture that took two seconds loses nothing: every step has had its turn.
            var slow = new Reveal(cards);
            slow.Open();
            slow.Advance(1650);
            Assert.AreEqual((Beat.Run, 0, 50f), (slow.Beat, slow.Card, slow.Since));
        }

        /// <summary>Somebody looks at the one who comes, as the player does before he taps again.</summary>
        private static void Seen(Reveal reveal)
        {
            if (reveal.Beat == Beat.All) return;
            var card = reveal.Card;
            while (reveal.Beat == Beat.Open || reveal.Beat == Beat.Rings) reveal.Advance(10);
            reveal.Advance(Reveal.SeenTime);
            Assert.AreEqual(card, reveal.Card);
        }

        /// <summary>
        /// The tap that skips never also closes what comes (T-281): a second one, 50 to 300 ms after it and again and again, neither runs past the new one nor cuts short how he comes. He stands there long
        /// enough to be seen, and then a tap goes on.
        /// </summary>
        [Test]
        public void ASecondTapDoesNotRunPastHim([Values(50, 150, 300)] int apart, [Values(1, 2)] int fingers, [Values(0, 1)] int kind)
        {
            // One of the banner for whom the portal opens alone, and an item for which the run only stops.
            var cards = kind == 0
                ? Enumerable.Range(0, 11).Select(i => Card(SummonTier.Star5, isNew: true, featured: i == 10)).ToArray()
                : new[] { SummonTier.Star3, SummonTier.Star5, SummonTier.Star5 }.Select(t => new RevealCard("eq_storm_glass", t, false, true, ReceivedAs.Item)).ToArray();
            var at = kind == 0 ? 10 : 1;
            var reveal = new Reveal(cards);
            reveal.Skip();
            Assert.AreEqual(at, reveal.Card);
            for (var i = 0; i < fingers; i++)
            {
                reveal.Advance(apart / fingers);
                var beat = reveal.Beat;
                reveal.Skip();
                reveal.Hurry();
                Assert.AreEqual((beat, at), (reveal.Beat, reveal.Card), "not meant for him");
            }
            // A later tap leads to him, and he is seen before the next one counts.
            if (kind == 0)
            {
                reveal.Advance(400);
                Assert.AreEqual(Beat.Rings, reveal.Beat);
            }
            reveal.Skip();
            for (var seen = reveal.Since; seen < Reveal.SeenTime - 20; seen += 20)
            {
                Assert.AreEqual((kind == 0 ? Beat.Arrive : Beat.Meet, at), (reveal.Beat, reveal.Card));
                reveal.Skip();
                reveal.Advance(20);
            }
            reveal.Advance(20);
            reveal.Skip();
            Assert.AreNotEqual((at, false), (reveal.Card, reveal.Beat == Beat.All), "and now it goes on");
        }

        /// <summary>The same with a real finger on the real button, which taps Skip 3 to 10 times a second: he stands there for more than half a second, and "OK" under all of them is never pressed by it.</summary>
        [Test]
        public void AQuickFingerOnSkipSeesHim([Values(100, 200, 320)] int apart, [Values(1, 11)] int count)
        {
            var (menu, popUp) = Shown(Enumerable.Range(0, count).Select(i => Card(SummonTier.Star5, isNew: true, featured: i == count - 1)).ToArray());
            using var _1 = menu;
            menu.Pull("Handle", RevealPopUp.DragWay + 20, letGo: true);
            menu.Pass(50);
            var seen = 0f;
            for (var t = 0f; t < 4000 && popUp.Now.Beat != Beat.All; t += apart)
            {
                menu.Hurry("Close");
                menu.Pass(apart);
                if (popUp.Now.Card == count - 1 && popUp.Now.Beat == Beat.Arrive) seen += apart;
            }
            Assert.AreEqual(Beat.All, popUp.Now.Beat);
            Assert.GreaterOrEqual(seen, 600);
            menu.Hurry("Close");
            Assert.AreEqual(popUp, menu.Desk.PopUp, "what came is not closed by it");
            menu.Pass(2000);
            Assert.IsTrue(menu.Hurry("Close"));
            menu.Pass(300);
            Assert.IsNull(menu.Desk.PopUp);
        }

        /// <summary>Skip is always there and leads to all of them. It stops for every Ascended one, and for a new item of 5 stars, which is the highest an item can be. New heroes of 5 stars do not stop it: all heroes have 5 (R83).</summary>
        [Test]
        public void Skip()
        {
            var cards = new[] { Card(SummonTier.Star4, isNew: true), Card(SummonTier.Star5), Card(SummonTier.Ascended, isNew: true), Card(SummonTier.Ascended) };
            var heroes = new Reveal(Enumerable.Repeat(Card(SummonTier.Star5, isNew: true), 11).ToArray());
            heroes.Skip();
            Assert.AreEqual(Beat.All, heroes.Beat, "one tap, and he sees all eleven");
            // The one of the banner, 1 % and new, is no one to run past, wherever he stands. Whoever has him already may.
            foreach (var at in new[] { 0, 4, 10 })
                foreach (var isNew in new[] { true, false })
                {
                    var limited = new Reveal(Enumerable.Range(0, 11).Select(i => Card(SummonTier.Star5, isNew: i != at || isNew, featured: i == at)).ToArray());
                    limited.Skip();
                    Assert.AreEqual(isNew ? at : 10, limited.Card, "the one of the banner at " + at);
                    Assert.AreEqual(!isNew, limited.Beat == Beat.All);
                    Seen(limited);
                    limited.Skip();
                    Assert.AreEqual(Beat.All, limited.Beat, "and once more leads to all of them");
                }
            // Also one for whom the run only stops a moment is not run past.
            var two = new Reveal(new[] { SummonTier.Star3, SummonTier.Star5, SummonTier.Star5 }.Select(t => new RevealCard("eq_storm_glass", t, false, true, ReceivedAs.Item)).ToArray());
            two.Skip();
            Assert.AreEqual((Beat.Meet, 1), (two.Beat, two.Card));
            Seen(two);
            two.Skip();
            Assert.AreEqual((Beat.Open, 2), (two.Beat, two.Card));
            var items = new Reveal(new[] { SummonTier.Star3, SummonTier.Star5 }.Select(t => new RevealCard("eq_storm_glass", t, false, true, ReceivedAs.Item)).ToArray());
            items.Skip();
            Assert.AreEqual((Beat.Open, 1), (items.Beat, items.Card));
            var reveal = new Reveal(cards);
            reveal.Skip(); // before it is open too
            Assert.AreEqual((Beat.Open, 2), (reveal.Beat, reveal.Card));
            Seen(reveal);
            reveal.Skip();
            Assert.AreEqual((Beat.Open, 3, 0f), (reveal.Beat, reveal.Card, reveal.Since));
            Seen(reveal);
            reveal.Skip();
            Assert.AreEqual(Beat.All, reveal.Beat);
            reveal.Skip();
            Assert.AreEqual(Beat.All, reveal.Beat);
        }

        /// <summary>
        /// Eleven heroes, all of them new and of 5 stars as every hero is since R83, took 45 s. Now no eleven take longer than Longest, and only each further Ascended one adds his own time.
        /// The best one still has all of the show, for everybody new there is time to read, and nobody is left out.
        /// </summary>
        [Test]
        public void ElevenTakeNoLongerThanTheyMay()
        {
            float Lasts(params RevealCard[] cards) => new Reveal(cards).Lasts;
            RevealCard[] All(SummonTier tier, int news) => Enumerable.Range(0, 11).Select(i => Card(tier, isNew: i >= 11 - news)).ToArray();
            Assert.AreEqual(13_700, Lasts(All(SummonTier.Star5, 11)));
            Assert.That(Lasts(All(SummonTier.Star5, 5)), Is.LessThan(12_000), "a usual one of a new player");
            Assert.That(Lasts(All(SummonTier.Star5, 0)), Is.LessThan(8_000));
            Assert.AreEqual(9_200, Lasts(All(SummonTier.Star3, 10).Take(10).Append(Card(SummonTier.Star5, isNew: true)).ToArray()), "one rare one among ten: the table of the add-on");

            var dice = new Random(271);
            var tiers = new[] { SummonTier.Star3, SummonTier.Star4, SummonTier.Star5, SummonTier.Star5, SummonTier.Star5, SummonTier.Ascended };
            for (var i = 0; i < 10_000; i++)
            {
                var lowest = dice.Next(4);
                var cards = Enumerable.Range(0, 11).Select(k => new RevealCard("u" + k, tiers[dice.Next(lowest, tiers.Length)], false, dice.Next(2) == 0, ReceivedAs.Unit)).OrderBy(c => c.Tier).ToArray();
                var reveal = new Reveal(cards);
                var others = Math.Max(0, cards.Count(c => c.Tier == SummonTier.Ascended) - 1);
                Assert.That(reveal.Lasts, Is.LessThanOrEqualTo(Reveal.Longest + others * (Reveal.OpenTime + Reveal.RingsTime + Reveal.ArriveTime + Reveal.ArtTime)), string.Join(" ", cards.Select(c => c.Tier)));
                var beats = Beats(reveal);
                foreach (var (beat, card) in beats.Where(b => b.Beat == Beat.Run)) Assert.IsFalse(cards[card].IsBig && cards[card].IsNew, "who is new does not run by");
                if (cards[^1].IsBig) CollectionAssert.Contains(beats, (Beat.Arrive, 10), "the best one steps out");
            }
        }

        /// <summary>The clock of the glass says the same: eleven new heroes, one tap to open it and no other.</summary>
        [Test]
        public void ElevenOnTheGlass()
        {
            var (menu, popUp) = Shown(Enumerable.Range(0, 11).Select(_ => Card(SummonTier.Star5, isNew: true)).ToArray());
            using var _1 = menu;
            menu.Pull("Handle", RevealPopUp.DragWay + 20, letGo: true);
            var (time, read) = (0f, new Dictionary<int, float>());
            for (; popUp.Now.Beat != Beat.All; time += PaperMenu.Picture)
            {
                Assert.Less(time, 20_000);
                menu.Pass(PaperMenu.Picture);
                var word = menu.Part("New/Word");
                if (word.Text == "New" && menu.Place("New").X < 1080) read[popUp.Now.Card] = read.GetValueOrDefault(popUp.Now.Card) + PaperMenu.Picture;
            }
            Assert.That(time, Is.LessThanOrEqualTo(Reveal.Longest + 100));
            Assert.AreEqual(11, read.Count, "each of them says that he is new");
            Assert.That(read.Values.Min(), Is.GreaterThan(700), "long enough to read it");
        }

        /// <summary>Who is new can be told, on the hero and among all of them, on every glass: in large letters, on the glass, and never over his face.</summary>
        [Test]
        public void OneSeesWhoIsNew([Values(0, 1, 2, 3)] int glass, [Values(1, 11)] int count)
        {
            using var menu = new PaperMenu(PaperMenu.Glasses[glass].Glass);
            menu.Start();
            var cards = Enumerable.Range(0, count).Select(i => Card(SummonTier.Star5, isNew: i % 2 == 0 || i > count - 4)).ToArray(); // all three under the headline are new
            var popUp = new RevealPopUp(cards, null, null, null);
            menu.Desk.Open(popUp);
            menu.Pass(500);
            menu.Tap("Open");
            Until(menu, popUp, count == 1 ? Beat.Arrive : Beat.Run, 300);
            Until(menu, popUp, count == 1 ? Beat.Arrive : Beat.Meet, 300);
            Game.UiKit.Piece Word(string id) => menu.Pieces.First(p => p.Id == id && p.Kind == PieceKind.Word);
            float Size(Game.UiKit.Piece word) => menu.Desk.Look.Role(word.Role).Size;
            Assert.That(Size(Word("New/Word")), Is.GreaterThanOrEqualTo(50));
            Box sign = menu.Place("New"), hero = menu.Place("Figure");
            Assert.That(sign.Y, Is.GreaterThan(hero.Y + hero.Height * .6f), "at his feet");
            while (popUp.Now.Beat != Beat.All) menu.Pass(50);
            menu.Pass(1500);
            if (count > 1)
            {
                // The sign of the first row does not run into the headline, and eleven fill the page down to what stands under them.
                foreach (var flag in menu.Pieces.Where(p => p.Id.EndsWith("/Flag", StringComparison.Ordinal))) Assert.That(flag.Box.Y, Is.GreaterThan(menu.Place("Head").Bottom), flag.Id);
                Assert.That(menu.Place("Left").Y - menu.Place("Name/11").Bottom, Is.InRange(0, 90));
                Assert.That(menu.Desk.GlassHigh - menu.Place("Close").Bottom, Is.LessThan(180));
            }
            for (var i = 0; i < count; i++)
            {
                var card = "Card/" + (i + 1);
                var label = menu.Pieces.FirstOrDefault(p => p.Kind == PieceKind.Word && p.Text == "New" && (count == 1 ? p.Id.StartsWith("New/1", StringComparison.Ordinal) : p.Id == card + "/Flag/Word"));
                Assert.AreEqual(cards[count - 1 - i].IsNew, label != null, card);
                if (label == null) continue;
                Assert.That(Size(label), Is.GreaterThanOrEqualTo(40), card);
                Assert.IsTrue(Letters.Fit(label, menu.Desk.Look));
                if (count > 1) Assert.That(label.Box.Bottom, Is.LessThan(menu.Place(card).Y + 30), "on the edge, and not on the face");
            }
        }

        /// <summary>The order in which they come, whatever order the server drew them in: by stars, then those of the banner, and of two alike the new one later. Who comes twice and is new says so the first time he is shown, and his other one comes right behind him (T-276). So the hero of the banner is the last one, and has the whole show.</summary>
        [Test]
        public void TheOneOfTheBannerComesLast()
        {
            PulledOne Pull(string id, SummonTier tier, bool featured = false) => new PulledOne { Id = id, Tier = tier, Featured = featured };
            var drawn = new[] { Pull("u01", SummonTier.Star5, true), Pull("u02", SummonTier.Star5), Pull("u04", SummonTier.Star4), Pull("u02", SummonTier.Star5), Pull("u05", SummonTier.Star5) };
            foreach (var turn in Enumerable.Range(0, drawn.Length))
            {
                var pulls = drawn.Skip(turn).Concat(drawn.Take(turn)).ToArray();
                var cards = RevealCard.Of(new PullReply { Pulls = pulls, Received = new Received { Lines = Array.Empty<ReceivedLine>() } }, new PlayerStore(null!));
                Assert.AreEqual(("u01", true), (cards[^1].Id, cards[^1].Featured), "turn " + turn);
                Assert.AreEqual("u04", cards[0].Id);
                CollectionAssert.AreEqual(new[] { ("u02", true), ("u02", false), ("u05", true) }, cards.Skip(1).Take(3).Select(c => (c.Id, c.IsNew)));
                CollectionAssert.Contains(Beats(new Reveal(cards)), (Beat.Arrive, 4));
            }
            // An Ascended one is rarer still.
            var best = RevealCard.Of(new PullReply { Pulls = drawn.Append(Pull("u07", SummonTier.Ascended)).ToArray(), Received = new Received { Lines = Array.Empty<ReceivedLine>() } }, new PlayerStore(null!));
            Assert.AreEqual("u07", best[^1].Id);
        }

        /// <summary>As in the picture of the fourth build: Sable and Garrick came twice as if the player had them, and only then as new ones. Whoever comes first of each is new, in any order of the server.</summary>
        [Test]
        public void WhoIsNewIsNewTheFirstTime()
        {
            var (dice, last) = (new Random(276), 0);
            for (var turn = 0; turn < 500; turn++)
            {
                var pulls = Enumerable.Range(0, 11).Select(_ => new PulledOne { Id = "u0" + dice.Next(1, 8), Tier = SummonTier.Star5 }).ToArray();
                foreach (var pull in pulls) pull.Tier = pull.Id == "u07" ? SummonTier.Ascended : pull.Id == "u06" ? SummonTier.Star4 : SummonTier.Star5;
                var cards = RevealCard.Of(new PullReply { Pulls = pulls, Received = new Received { Lines = Array.Empty<ReceivedLine>() } }, new PlayerStore(null!));
                Assert.AreEqual(11, cards.Length);
                var seen = new HashSet<string>();
                foreach (var card in cards) Assert.AreEqual(seen.Add(card.Id), card.IsNew, "{0}", string.Join(" ", cards.Select(c => c.Id + (c.IsNew ? "!" : ""))));
                // The show is for somebody new, also when one more of him is the last.
                if (cards.Any(c => c.Tier == SummonTier.Ascended)) continue;
                var best = Enumerable.Range(0, 11).Last(i => cards[i].IsNew);
                Assert.AreEqual(SummonTier.Star5, cards[best].Tier);
                CollectionAssert.Contains(Beats(new Reveal(cards)), (Beat.Arrive, best));
                if (best < 10) last++;
            }
            Assert.Greater(last, 5, "the case was there");
        }

        /// <summary>One tap is enough for each: to the one who comes, and from him to the next. Eleven are through with one for each and three more for the best.</summary>
        [Test]
        public void OneTapGoesOnAtOnce()
        {
            var reveal = new Reveal(Enumerable.Range(0, 11).Select(i => Card(SummonTier.Star5, isNew: i > 4)).ToArray());
            reveal.Open();
            reveal.Hurry();
            Assert.AreEqual((Beat.Run, 0), (reveal.Beat, reveal.Card), "no second tap for the rings");
            var taps = 1;
            for (var card = reveal.Card; reveal.Beat != Beat.All; taps++)
            {
                if (card == 10 && reveal.Beat != Beat.Rings) reveal.Advance(Reveal.SeenTime); // the new one is looked at first
                reveal.Hurry();
                Assert.That(reveal.Card - card, Is.InRange(0, 1), "nobody is jumped over");
                card = reveal.Card;
            }
            Assert.AreEqual(1 + 10 + 3, taps);
        }

        /// <summary>Ten thousand pulls: rings and color always say what comes right after them, and the best is last.</summary>
        [Test]
        public void TheLightTellsTheTruth()
        {
            var dice = new Random(20261226);
            var tiers = new[] { SummonTier.Star3, SummonTier.Star4, SummonTier.Star5, SummonTier.Ascended };
            for (var i = 0; i < 10_000; i++)
            {
                var pulled = Enumerable.Range(0, i % 2 == 0 ? 1 : 11).Select(_ => tiers[dice.Next(4)]).ToArray();
                var cards = RevealCard.Of(Reply(pulled), new PlayerStore(null!));
                CollectionAssert.AreEquivalent(pulled, cards.Select(c => c.Tier));
                Assert.AreEqual(pulled.Max(), cards[^1].Tier);
                var steps = Beats(new Reveal(cards));
                for (var s = 0; s < steps.Count; s++)
                    if (steps[s].Beat == Beat.Rings)
                    {
                        Assert.IsTrue(steps[s + 1].Beat == Beat.Run || steps[s + 1].Beat == Beat.Meet || steps[s + 1].Beat == Beat.Arrive);
                        Assert.AreEqual(steps[s].Card, steps[s + 1].Card);
                    }
                CollectionAssert.AreEqual(Enumerable.Range(0, cards.Length), steps.Where(s => s.Beat == Beat.Run || s.Beat == Beat.Meet || s.Beat == Beat.Arrive).Select(s => s.Card), "everything that was pulled lands once");
            }
            CollectionAssert.AreEqual(new[] { 3, 4, 5, 5 }, tiers.Select(Reveal.RingsOf));
            Assert.AreEqual(4, tiers.Select(Reveal.TintOf).Distinct().Count());
        }

        /// <summary>No word, no picture and no sound of these pages is one of a bell. What items and stages are called is another ticket's (T-140).</summary>
        [Test]
        public void NoBells()
        {
            // A word of its own, also inside a name: great_bell, BellTower, TheBell. Not belly, not European.
            var bell = new Regex(@"(?:(?<![A-Za-z])|(?<=[a-z])(?=[A-Z]))(?i:bells?|ropes?|clappers?)(?![a-z])");
            foreach (var one in new[] { "great_bell", "BellTower", "TheBell", "bells", "BELL", "stage-rope" }) Assert.IsTrue(bell.IsMatch(one), one);
            foreach (var one in new[] { "belly", "European", "label" }) Assert.IsFalse(bell.IsMatch(one), one);
            var folder = Path.Combine(KitFiles.Assets, "Game/SummonScreens");
            foreach (var line in File.ReadAllLines(Path.Combine(KitFiles.Repo, "strings/text/summon.en.json"))) Assert.IsFalse(bell.IsMatch(line), line);
            foreach (var path in Directory.GetFiles(folder + "/Resources", "*", SearchOption.AllDirectories)) Assert.IsFalse(bell.IsMatch(Path.GetFileNameWithoutExtension(path)), path);
            foreach (var path in Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories).Where(p => !p.Replace('\\', '/').Contains("/Tests/")))
                foreach (var line in File.ReadAllLines(path)) Assert.IsFalse(bell.IsMatch(line), path + ": " + line);
        }

        /// <summary>Under the finger the ring turns and its eight jewels light up one by one. Let go, and it turns back. Who wants less movement sees no turning.</summary>
        [Test]
        public void TheRingTurnsUnderTheFinger()
        {
            var (menu, _) = SummonScreenTests.Open(_folder);
            using var _1 = menu;
            var opened = 0;
            RevealPopUp.Opened = (_, _2) => opened++;
            try
            {
                menu.Start();
                SummonScreenTests.ToBanner(menu, "ba_lim");
                menu.Tap("Single");
                menu.Pass(300);
                menu.Tap("Yes");
                menu.Pass(500);
                int Lit() => Enumerable.Range(1, 8).Count(i => menu.Place("Rune/" + i).X < 1080);
                Assert.AreEqual((0f, 0), (menu.Part("Portal").Turn, Lit()));
                var light = menu.Part("Portal/Light").Turn;
                menu.Pull("Handle", 200);
                Assert.AreEqual(60, menu.Part("Portal").Turn, .1);
                Assert.AreEqual(4, Lit());
                menu.Pull("Handle", 200, letGo: true);
                menu.Pass(60);
                Assert.That(menu.Part("Portal").Turn, Is.InRange(1, 59), "it turns back and does not jump");
                menu.Pass(1000);
                Assert.AreEqual((0f, 0), (menu.Part("Portal").Turn, Lit()));
                Assert.Greater(menu.Part("Portal/Light").Turn, light, "the light in it turns, slowly");
                Assert.AreEqual(0, opened);

                RevealPopUp.Still = () => true;
                menu.Pull("Handle", 200);
                Assert.AreEqual((0f, 0f, 4), (menu.Part("Portal").Turn, menu.Part("Portal/Light").Turn, Lit()), "the jewels still tell how far it is");
                menu.Pull("Handle", RevealPopUp.DragWay + 20, letGo: true);
                Assert.AreEqual((1, 8), (opened, Lit()));
                menu.Pass(1000);
                Assert.AreEqual(1, opened, "once");
                Assert.AreEqual((0f, 0f), (menu.Part("Portal").Turn, menu.Part("Portal/Light").Turn));
            }
            finally { (RevealPopUp.Opened, RevealPopUp.Still) = (null, null); }
        }

        /// <summary>
        /// What Unity tells the portal once, at the start of the app, is still there after these tests: the scene tests come after them in the
        /// same app, and without it their portal is silent (T-169).
        /// </summary>
        [Test]
        public void WhatUnityToldThePortalStays()
        {
            Action<Sound, float> opened = (_, _2) => { };
            Func<bool> still = () => false, calm = () => false;
            (RevealPopUp.Opened, RevealPopUp.Still, RevealPopUp.Calm) = (opened, still, calm);
            foreach (var test in new Action<RevealTests>[] { t => t.TheRingTurnsUnderTheFinger(), t => t.EachTierAtEachStep(true), t => t.TheBurstIsSmallAndShort(true), t => t.EachPortalIsHeard(false), t => t.ALongFrameSwallowsNoSound(450) })
            {
                var other = new RevealTests();
                other.NewPhone();
                try { test(other); }
                finally { other.ThrowAway(); }
                Assert.AreEqual((opened, still, calm), (RevealPopUp.Opened, RevealPopUp.Still, RevealPopUp.Calm));
            }
        }

        /// <summary>Opens a reveal of these alone, on a list without anything else in front.</summary>
        private (PaperMenu Menu, RevealPopUp PopUp) Shown(params RevealCard[] cards)
        {
            var (menu, _) = SummonScreenTests.Open(_folder);
            menu.Start();
            var popUp = new RevealPopUp(cards, null, null, null);
            Assert.IsTrue(menu.Desk.Open(popUp));
            menu.Pass(500);
            return (menu, popUp);
        }

        private static void Until(PaperMenu menu, RevealPopUp popUp, Beat beat, float since)
        {
            for (var i = 0; popUp.Now.Beat != beat || popUp.Now.Since < since; i++)
            {
                Assert.Less(i, 2000, beat + " never came");
                menu.Pass(10);
            }
        }

        /// <summary>
        /// What each tier looks like at each step. Before the rings nothing on the glass differs between the tiers. With them come the color inside
        /// the portal and, for an Ascended one alone, the tear, and both stay when he has stepped out. The name comes with him.
        /// </summary>
        [Test]
        public void EachTierAtEachStep([Values] bool calm)
        {
            RevealPopUp.Calm = () => calm;
            try { TiersAtSteps(); }
            finally { RevealPopUp.Calm = null; }
        }

        private void TiersAtSteps()
        {
            var before = new Dictionary<Beat, string>();
            foreach (var tier in new[] { SummonTier.Star3, SummonTier.Star4, SummonTier.Star5, SummonTier.Ascended })
            {
                var (menu, popUp) = Shown(Card(tier));
                using var _1 = menu;
                bool There(string part) => menu.Place(part) is var at && at.X < 1080 && at.Width > 20;
                string Seen() => string.Join("\n", menu.Opened.Last().Elements.Select(e => menu.Part(e.Id)).Where(e => e.Part == "text" ? e.Text != null : e.Numbers[0] < 1080)
                    .Select(e => e.Id + " " + e.Art + " " + e.Tint + " " + e.Text + " " + string.Join(",", e.Numbers.Select(n => n.ToString("0")))));
                var tint = Reveal.TintOf(tier);
                foreach (var beat in new[] { Beat.Wait, Beat.Open, Beat.Rings, Beat.Arrive })
                {
                    if (beat == Beat.Open) menu.Pull("Handle", RevealPopUp.DragWay + 20, letGo: true);
                    Until(menu, popUp, beat, beat switch { Beat.Wait => 0, Beat.Open => 100, Beat.Rings => 1000, _ => 500 });
                    var where = tier + " at " + beat;
                    var (told, came) = (beat == Beat.Rings || beat == Beat.Arrive, beat == Beat.Arrive);
                    Assert.AreEqual(told, There("Portal/Shine"), "the color inside, " + where);
                    Assert.AreEqual(told && tier == SummonTier.Ascended, There("Tear"), "the tear, " + where);
                    Assert.AreEqual(came, There("Name/Plate"), "the plate, " + where);
                    Assert.AreEqual((came ? "Kaeda Voss" : null, came), (menu.Part("Name").Text, menu.Part("Tier").Text != null), "the name, " + where);
                    if (told) Assert.AreEqual(tint, menu.Part("Portal/Shine").Tint, "the color inside, " + where);
                    if (told) Assert.AreEqual(528, menu.Place("Portal/Shine").Width, 5, "all of the portal has it, " + where);
                    if (told && tier == SummonTier.Ascended) Assert.AreEqual((tint, true), (menu.Part("Tear").Tint, menu.Place("Tear").Width > 1200), where);
                    if (told) continue;
                    var seen = Seen();
                    if (!before.TryGetValue(beat, out var first)) before[beat] = first = seen;
                    Assert.AreEqual(first, seen, "nothing tells the tier yet, " + where);
                }
            }
        }

        /// <summary>R87: one burst for each opening, small, over in 160 ms, and only ever smaller. With fewer flashes there is none: a soft light comes and goes.</summary>
        [Test]
        public void TheBurstIsSmallAndShort([Values] bool calm)
        {
            RevealPopUp.Calm = () => calm;
            try
            {
                var (menu, popUp) = Shown(Card(SummonTier.Star4), Card(SummonTier.Ascended), Card(SummonTier.Ascended, isNew: true));
                using var _1 = menu;
                menu.Pull("Handle", RevealPopUp.DragWay + 20, letGo: true);
                var (lasts, most, turns, before, up, opened, card) = (0, 0f, 0, 0f, true, 0, -1);
                for (var i = 0; popUp.Now.Beat != Beat.All; i++)
                {
                    Assert.Less(i, 3000);
                    if (popUp.Now.Beat == Beat.Open && popUp.Now.Card != card)
                    {
                        (lasts, turns, up, before, card) = (0, 0, true, calm ? 0 : 640, popUp.Now.Card);
                        opened++;
                    }
                    var at = menu.Place("Burst");
                    var size = at.X < 1080 && at.Width > 10 ? at.Width : 0;
                    Assert.AreEqual(size, size > 0 ? at.Height : 0, 1);
                    if (size > 0) lasts += 10;
                    most = Math.Max(most, size);
                    if (calm)
                    {
                        Assert.AreEqual("rune", menu.Part("Burst").Art, "the soft one");
                        Assert.Less(Math.Abs(size - before), 60, "no jump");
                        if (size != before && size > before != up) (up, turns) = (!up, turns + 1);
                        Assert.LessOrEqual(turns, 1, "it comes and goes, once");
                        Assert.LessOrEqual(lasts, 1100);
                    }
                    else
                    {
                        Assert.LessOrEqual(size, before + 1, "it only gets smaller");
                        Assert.LessOrEqual(lasts, 160);
                    }
                    before = size;
                    menu.Pass(10);
                }
                Assert.AreEqual(3, opened);
                Assert.That(most, Is.InRange(calm ? 200 : 500, calm ? 450 : 640));
            }
            finally { RevealPopUp.Calm = null; }
        }

        /// <summary>Each portal that opens is heard once: the first by his own hand whole, one he skipped to short, and each later one short and quieter.</summary>
        [Test]
        public void EachPortalIsHeard([Values] bool skips)
        {
            var heard = new List<(Sound Sound, float Loud)>();
            RevealPopUp.Opened = (sound, loud) => heard.Add((sound, loud));
            try
            {
                var (menu, popUp) = Shown(Card(SummonTier.Star4), Card(SummonTier.Ascended, isNew: true), Card(SummonTier.Ascended));
                using var _1 = menu;
                Assert.IsEmpty(heard);
                if (skips) menu.Tap("Close");
                else menu.Pull("Handle", RevealPopUp.DragWay + 20, letGo: true);
                Assert.AreEqual((skips ? Sound.PortalShort : Sound.Portal, 1f), heard.Single());
                while (popUp.Now.Beat != Beat.All) menu.Pass(10);
                Assert.AreEqual(skips ? 2 : 3, heard.Count);
                foreach (var (sound, loud) in heard.Skip(1)) Assert.IsTrue(sound == Sound.PortalShort && loud > .3f && loud < .8f);
            }
            finally { RevealPopUp.Opened = null; }
        }

        /// <summary>The phone stands still for a moment while a later portal opens: its sound comes with the next picture. One that was skipped stays silent.</summary>
        [Test]
        public void ALongFrameSwallowsNoSound([Values(450, 900, 1700)] int frame)
        {
            var heard = new List<Sound>();
            RevealPopUp.Opened = (sound, _) => heard.Add(sound);
            try
            {
                var (menu, popUp) = Shown(Card(SummonTier.Star4), Card(SummonTier.Ascended), Card(SummonTier.Ascended), Card(SummonTier.Star3));
                using var _1 = menu;
                menu.Pull("Handle", RevealPopUp.DragWay + 20, letGo: true);
                Until(menu, popUp, Beat.Run, 340);
                Assert.AreEqual(1, heard.Count);
                popUp.Tick(frame);
                Assert.AreEqual((1, true), (popUp.Now.Card, popUp.Now.Beat != Beat.Open), "one frame, and it is past the opening");
                CollectionAssert.AreEqual(new[] { Sound.Portal, Sound.PortalShort }, heard);
                Skip(menu, () => popUp.Now.Beat == Beat.All);
                Assert.AreEqual((Beat.All, SummonTier.Star3), (popUp.Now.Beat, popUp.Now.Cards[^1].Tier), "the last one comes without a portal");
                Assert.AreEqual(3, heard.Count, "Skip stops at the Ascended one, and all others stay silent");
            }
            finally { RevealPopUp.Opened = null; }
        }

        /// <summary>He lets go and taps at once, while the crystal is on its way up: it goes down from where it is.</summary>
        [Test]
        public void ATapAfterLettingGoDoesNotJump()
        {
            var (menu, popUp) = Shown(Card(SummonTier.Star4));
            using var _1 = menu;
            menu.Pull("Handle", 340, letGo: true);
            menu.Pass(20);
            var at = menu.Place("Handle").Y;
            Assert.IsTrue(menu.Tap("Open"));
            Assert.AreEqual(at, menu.Place("Handle").Y, 30);
            menu.Pass(20);
            Assert.AreEqual(at, menu.Place("Handle").Y, 60);
            menu.Pass(RevealPopUp.DragTime);
            Assert.AreEqual(Beat.Open, popUp.Now.Beat);
        }

        /// <summary>The same on the glass: what stands there while the portal is open.</summary>
        [Test]
        public void OnTheGlass()
        {
            var (menu, summon) = SummonScreenTests.Open(_folder);
            using var _1 = menu;
            foreach (var (tier, id) in new[] { (SummonTier.Star4, "u02"), (SummonTier.Star3, "u01"), (SummonTier.Ascended, "u08"), (SummonTier.Star4, "u02") }) summon.Next.Enqueue(FakeSummon.One(id, tier));
            summon.Banners[0].Info.MultiCount = 4;
            summon.How["u01"] = ReceivedAs.UnitInMail;
            menu.Start();
            SummonScreenTests.ToBanner(menu, "ba_lim");
            menu.Tap("Multi");
            menu.Pass(300);
            menu.Tap("Yes");
            menu.Pass(300);
            var built = menu.Opened.Count;
            bool There(string part) => menu.Place(part).X < 1080;
            var portal = (RevealPopUp)menu.Desk.PopUp!;
            Assert.IsTrue(menu.Tap("Close"), "Skip is there from the first moment");
            Assert.AreEqual((Beat.Open, 3), (portal.Now.Beat, portal.Now.Card), "a new Ascended one is not skipped");
            Assert.AreEqual(built, menu.Opened.Count);

            Skip(menu, () => portal.Now.Beat == Beat.All);
            menu.Pass(1000); // they come one after the other, and until the last one stands a tap only shows all
            Assert.AreEqual("What came", menu.Part("Head").Text);
            Assert.AreEqual(4, menu.Ids.Count(i => i.StartsWith("Card/", StringComparison.Ordinal)));
            Assert.AreEqual("Pell Quickwick", menu.Part("Name/1").Text, "the best one first");
            Assert.AreEqual(("New", (string?)null), (menu.Part("Card/1").Flag, menu.Part("Card/2").Flag));
            Assert.AreEqual("1 did not fit in your box and wait in your gifts", menu.Part("Left").Text);
            Assert.AreEqual("16/73", menu.Part("Guarantee").Text2, "as the server counts now");

            // Again leads to the same question, with the count that holds now, and pays nothing by itself.
            menu.Tap("Again");
            menu.Pass(300);
            Assert.AreEqual(1, summon.Done.Count);
            Assert.AreEqual("64", menu.Part("Price").Text);
            summon.Next.Enqueue(FakeSummon.One("u02", SummonTier.Star3));
            summon.Next.Enqueue(FakeSummon.One("u05", SummonTier.Ascended));
            summon.Next.Enqueue(FakeSummon.One("u02", SummonTier.Star3));
            summon.Next.Enqueue(FakeSummon.One("u02", SummonTier.Star4));
            menu.Tap("Yes");
            menu.Pass(300);
            Assert.AreEqual(2, summon.Done.Count);
            Assert.AreEqual(35, summon.Done[1].SeenPulls);

            // Let go too early: the ring turns back. All the way down: it opens.
            portal = (RevealPopUp)menu.Desk.PopUp!;
            var handle = menu.Place("Handle").Y;
            menu.Pull("Handle", 200);
            Assert.AreEqual(handle + 200, menu.Place("Handle").Y, 1, "it follows the finger");
            menu.Pull("Handle", 200, letGo: true);
            menu.Pass(1000);
            Assert.AreEqual(Beat.Wait, portal.Now.Beat);
            Assert.AreEqual(handle, menu.Place("Handle").Y, 1);
            menu.Pull("Handle", RevealPopUp.DragWay + 20, letGo: true);
            Assert.AreEqual(Beat.Open, portal.Now.Beat);
            built = menu.Opened.Count;
            menu.Pass(1590); // the end of the rings
            Assert.AreEqual(Beat.Rings, portal.Now.Beat);
            CollectionAssert.AreEqual(new[] { true, true, true, false, false }, Enumerable.Range(1, 5).Select(i => There("Light/" + i)), "three rings for 3 stars");
            Assert.AreEqual(Reveal.TintOf(SummonTier.Star3), menu.Part("Light/1").Tint);
            Assert.IsFalse(There("Tear"));
            Assert.IsFalse(There("Figure"), "nobody is to be seen before");
            menu.Pass(300);
            Assert.IsTrue(There("Figure"));
            Assert.AreEqual("1/4", menu.Part("Count").Text);
            menu.Pass(800 + 1490);
            Assert.AreEqual((Beat.Rings, 3), (portal.Now.Beat, portal.Now.Card));
            Assert.AreEqual(5, Enumerable.Range(1, 5).Count(i => There("Light/" + i)));
            Assert.IsTrue(There("Tear"), "the air tears for an Ascended one");
            menu.Pass(3000);
            Assert.AreEqual(Beat.All, portal.Now.Beat, "u05 is known: no whole picture");
            Assert.AreEqual(built + 1, menu.Opened.Count, "one screen for all that moves, and one for the end");
            Assert.IsFalse(menu.Has("Close") && menu.Desk.PopUp == null);
        }

        /// <summary>A tap is enough for a hand that cannot pull, and it goes down by itself.</summary>
        [Test]
        public void ATapOpensItToo()
        {
            var (menu, summon) = SummonScreenTests.Open(_folder);
            using var _1 = menu;
            menu.Start();
            foreach (var part in new[] { "Open", "Handle" })
            {
                SummonScreenTests.ToBanner(menu, "ba_lim");
                menu.Tap("Single");
                menu.Pass(300);
                menu.Tap("Yes");
                menu.Pass(5000);
                var portal = (RevealPopUp)menu.Desk.PopUp!;
                Assert.AreEqual(Beat.Wait, portal.Now.Beat, "it waits as long as the player likes");
                menu.Built();
                menu.Pass(2000);
                Assert.AreEqual(0, menu.Built());
                Assert.IsTrue(menu.Tap(part), part);
                menu.Pass(RevealPopUp.DragTime + 20);
                Assert.AreEqual(Beat.Open, portal.Now.Beat, part);
                menu.Desk.BackPressed(); // the back gesture skips, and then closes
                menu.Desk.BackPressed();
                menu.Pass(300);
                if (menu.Desk.PopUp != null) menu.Desk.BackPressed();
                menu.Pass(300);
                Assert.IsNull(menu.Desk.PopUp, part);
                menu.Tap("Tabs/Home");
                menu.Pass(700);
            }
        }

        /// <summary>The answer is lost on its way, and the player asks again: the very same pull, once for the crystals.</summary>
        [Test]
        public void LostAnswer()
        {
            // In the same evening: nobody notices, or the player taps Retry.
            var (menu, summon) = SummonScreenTests.Open(_folder);
            using (menu)
            {
                summon.Next.Enqueue(FakeSummon.One("u08", SummonTier.Ascended));
                menu.Start();
                SummonScreenTests.ToBanner(menu, "ba_lim");
                menu.Tap("Single");
                menu.Pass(300);
                for (var i = 0; i < 40; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
                menu.Tap("Yes");
                menu.Pass(1000);
                Assert.IsInstanceOf<MessagePopUp>(menu.Desk.PopUp);
                Assert.IsFalse(menu.Has("Close"), "nobody knows whether it happened, so there is only one way on");
                Assert.AreEqual(1, summon.Done.Count, "it happened");

                // The app is closed here. Everything it knew is gone, but for the file.
            }
            Assert.AreEqual(1, Directory.GetFiles(_folder).Length);

            // Another day at the same phone. The player is told at the tab, and at the portal the same one comes.
            var (again, two) = SummonScreenTests.Open(_folder);
            using (again)
            {
                var kept = summon.Done.Single();
                CopyOf(again, two, kept, FakeSummon.One("u08", SummonTier.Ascended));
                again.Start();
                Assert.AreEqual("!", again.Part("Tabs/Summon").Mark);
                var crystals = again.Player.Wallet["crystals"];
                again.Tap("Tabs/Summon");
                again.Pass(700);
                var portal = (RevealPopUp)again.Desk.PopUp!;
                Assert.AreEqual("u08", portal.Now.Cards.Single().Id);
                Assert.IsTrue(portal.Now.Cards.Single().IsNew, "it lies in the box already, and is new all the same");
                Assert.AreEqual(crystals, again.Player.Wallet["crystals"], "nothing is paid a second time");
                Assert.AreEqual(1, two.Done.Count);
                Assert.AreEqual(1, Directory.GetFiles(_folder).Length, "not seen to the end yet");
                Skip(again, () => portal.Now.Beat == Beat.All);
                again.Pass(300);
                Assert.IsEmpty(Directory.GetFiles(_folder));
                again.Tap("Close");
                again.Pass(1000);
                Assert.IsNull(again.Desk.PopUp);
                Assert.IsNull(again.Part("Tabs/Summon").Mark);
            }
        }

        /// <summary>
        /// The clock of the phone moves between the lost answer and Retry, back a little, back a lot, or over a day. The pull was paid, so
        /// whatever the phone thinks of it, the player sees it.
        /// </summary>
        [TestCase(-2_000L)]
        [TestCase(-7_200_000L)]
        [TestCase(90_000_000L)]
        public void LostAnswerAndTheClockMoves(long by)
        {
            var (menu, summon) = SummonScreenTests.Open(_folder);
            using var _1 = menu;
            Lose(menu, summon, "u08");
            Assert.AreEqual(1, summon.Done.Count);
            menu.Server.TimeMs += by;
            menu.Tap("Yes"); // Retry
            menu.Pass(300);
            if (menu.Desk.PopUp is MessagePopUp lost)
            {
                StringAssert.StartsWith("We cannot tell whether that went through.", lost.Says);
                Assert.AreEqual(1, Directory.GetFiles(_folder).Length);
                menu.Tap("Close");
                menu.Pass(300);
            }
            Assert.AreEqual("u08", ((RevealPopUp)menu.Desk.PopUp!).Now.Cards.Single().Id);
            Assert.AreEqual(1, summon.Done.Count);
            Assert.AreEqual(1453, menu.Player.Wallet["crystals"], "paid once");
        }

        /// <summary>Only what the server decided about this very request makes the phone forget it.</summary>
        [Test]
        public void WhatProvesThatItNeverHappened()
        {
            foreach (var (code, left) in new[]
            {
                (SummonErrorCodes.CountersMoved, 0), (SummonErrorCodes.BannerChanged, 0), (SummonErrorCodes.BannerClosed, 0), (ErrorCodes.NotFound, 0), (WalletErrorCodes.NotEnough, 0),
                (PrivacyErrorCodes.Closed, 0), (PrivacyErrorCodes.NotForThisAccount, 0), (PrivacyErrorCodes.CountryClosed, 0), (PrivacyErrorCodes.AccountLeaves, 0),
                (ErrorCodes.RequestIdReused, 1), (ErrorCodes.Internal, 1), (SwitchesErrorCodes.Off, 1), ("a_new_code", 1),
            })
            {
                var (menu, summon) = SummonScreenTests.Open(Kept(new PullRequest { RequestId = Guid.NewGuid(), BannerId = "ba_lim", Version = "ba_lim-v3", SeenPulls = 20 }, .5));
                using var _1 = menu;
                summon.Refuses = FakeServer.Refused(code);
                menu.Start();
                menu.Tap("Tabs/Summon");
                menu.Pass(1000);
                Assert.AreEqual(left, Directory.GetFiles(_folder).Length, code);
            }
        }

        /// <summary>The banner is over and gone, and what was paid for there still comes.</summary>
        [Test]
        public void TheBannerOfALostAnswerIsGone()
        {
            var request = new PullRequest { RequestId = Guid.NewGuid(), BannerId = "ba_lim", Version = "ba_lim-v3", SeenPulls = 31 };
            var (menu, summon) = SummonScreenTests.Open(Kept(request, 5.9));
            using var _1 = menu;
            CopyOf(menu, summon, request, FakeSummon.One("u08", SummonTier.Ascended));
            summon.Banners.RemoveAt(0);
            menu.Tap("Tabs/Summon");
            menu.Pass(1000);
            Assert.AreEqual("u08", ((RevealPopUp)menu.Desk.PopUp!).Now.Cards.Single().Id);
        }

        /// <summary>After six days a repeat might count as a new pull, so it is not sent any more, whatever the server would say.</summary>
        [Test]
        public void AfterSixDaysNothingIsSent()
        {
            Assert.AreEqual(6, PullMemory.Longest.TotalDays, "the server knows an id for 7 days (server/README.md)");
            var request = new PullRequest { RequestId = Guid.NewGuid(), BannerId = "ba_lim", Version = "ba_lim-v3", SeenPulls = 20 };
            var (menu, summon) = SummonScreenTests.Open(Kept(request, 6.1));
            using var _1 = menu;
            menu.Start();
            menu.Tap("Tabs/Summon");
            menu.Pass(1000);
            CollectionAssert.DoesNotContain(menu.Server.Calls, "Pull");
            CollectionAssert.DoesNotContain(menu.Server.Calls, "GetBanner");
            Assert.IsEmpty(Directory.GetFiles(_folder));
        }

        /// <summary>
        /// The look back for an old pull is slow, and the player pulls again meanwhile. What he sees is the new one, and the old one comes
        /// when that is closed.
        /// </summary>
        [Test]
        public void AnOldOneNeverHidesTheNewOne()
        {
            var (menu, summon) = SummonScreenTests.Open(_folder);
            using var _1 = menu;
            summon.Next.Enqueue(FakeSummon.One("u08", SummonTier.Ascended));
            summon.Next.Enqueue(FakeSummon.One("u02", SummonTier.Star4));
            Lose(menu, summon);
            menu.Desk.Close(menu.Desk.PopUp!); // as if the app had been closed
            menu.Pass(300);
            menu.Hold = true;
            menu.Desk.Load(menu.Desk.Page!);
            menu.LetOneCome(); // the banner
            menu.LetOneCome(); // the doors
            menu.Pass(50);
            Assert.IsTrue(menu.Tap("Single"));
            menu.Pass(300);
            menu.LetOneCome(); // the banner, for the look back
            menu.Pass(300);
            Assert.IsInstanceOf<AskPopUp>(menu.Desk.PopUp, "nothing opens over a question");
            menu.Tap("Yes");
            menu.Hold = false;
            menu.Pass(300);
            Assert.AreEqual(2, summon.Done.Count);
            Assert.AreEqual("u02", ((RevealPopUp)menu.Desk.PopUp!).Now.Cards.Single().Id);
            ToTheEnd(menu);
            Assert.AreEqual("u08", ((RevealPopUp)menu.Desk.PopUp!).Now.Cards.Single().Id);
            ToTheEnd(menu);
            Assert.IsNull(menu.Desk.PopUp);
            Assert.IsEmpty(Directory.GetFiles(_folder));
        }

        /// <summary>The look back is on its way while the player goes Home. There no portal opens by itself, and the tab has the sign.</summary>
        [Test]
        public void NothingOpensOnAnotherPage()
        {
            var (menu, summon) = SummonScreenTests.Open(_folder);
            using var _1 = menu;
            Lose(menu, summon, "u08");
            menu.Desk.Close(menu.Desk.PopUp!);
            menu.Pass(300);
            menu.Hold = true;
            menu.Tap("Back");
            menu.Pass(700);
            menu.LetOneCome(); // the list: now it looks back
            menu.Tap("Tabs/Home");
            menu.Pass(700);
            menu.Hold = false;
            menu.Pass(1000);
            Assert.IsNull(menu.Desk.PopUp);
            Assert.AreEqual("!", menu.Part("Tabs/Summon").Mark);
            menu.Tap("Tabs/Summon");
            menu.Pass(700);
            Assert.AreEqual("u08", ((RevealPopUp)menu.Desk.PopUp!).Now.Cards.Single().Id);
        }

        /// <summary>T-101: he has gone on before the answer to his pull is there. The portal waits for him at the tab, and opens when he is back.</summary>
        [Test]
        public void ThePortalWaitsForWhoHasGoneOn([Values("forward", "home")] string way)
        {
            var (menu, summon) = SummonScreenTests.Open(_folder, null, new MenuPlace("Units", () => new Elsewhere()));
            using var _1 = menu;
            summon.Next.Enqueue(FakeSummon.One("u08", SummonTier.Ascended));
            menu.Start();
            SummonScreenTests.ToBanner(menu, "ba_lim");
            var had = menu.Desk.Player.Crystals;
            menu.Tap("Single");
            menu.Pass(300);
            menu.Hold = true;
            menu.Tap("Yes");
            menu.Pass(100);
            Assert.IsTrue(menu.Desk.Go(way == "home" ? MenuFrame.Home : "Units"));
            menu.Hold = false;
            menu.Pass(1500);
            Assert.IsNull(menu.Desk.PopUp);
            Assert.Less(menu.Desk.Player.Crystals, had, "it is paid");
            Assert.AreEqual("!", menu.Part("Tabs/Summon").Mark);
            var units = menu.Player.Units.Count;
            if (way == "home") menu.Tap("Tabs/Summon");
            else menu.Desk.Back();
            menu.Pass(1500);
            Assert.AreEqual("u08", ((RevealPopUp)menu.Desk.PopUp!).Now.Cards.Single().Id);
            Assert.AreEqual(units, menu.Player.Units.Count, "the same one");
            ToTheEnd(menu);
            Assert.IsEmpty(Directory.GetFiles(_folder));
        }

        private sealed class Elsewhere : MenuPage
        {
            public override string? Title => "Elsewhere";
            public override IEnumerable<Element> Parts() => Array.Empty<Element>();
        }

        /// <summary>Two from before come one after the other, the oldest first.</summary>
        [Test]
        public void TwoFromBefore()
        {
            PullRequest One(int seen) => new PullRequest { RequestId = Guid.NewGuid(), BannerId = "ba_lim", Version = "ba_lim-v3", SeenPulls = seen };
            var (one, two) = (One(31), One(32));
            Kept(one, 2);
            var disk = new PullMemory(_folder, Assert.Fail);
            disk.Keep(new KeptPull(Guid.Empty, new FakeServer().TimeMs - 86_400_000, two));
            var (menu, summon) = SummonScreenTests.Open(_folder);
            using var _1 = menu;
            CopyOf(menu, summon, one, FakeSummon.One("u08", SummonTier.Ascended));
            summon.Next.Enqueue(FakeSummon.One("u05", SummonTier.Star5));
            menu.Desk.Server.Service<ISummonService>().Pull(two).ResponseAsync.GetAwaiter().GetResult();
            menu.Tap("Tabs/Summon");
            menu.Pass(700);
            Assert.AreEqual("u08", ((RevealPopUp)menu.Desk.PopUp!).Now.Cards.Single().Id);
            ToTheEnd(menu);
            Assert.AreEqual("u05", ((RevealPopUp)menu.Desk.PopUp!).Now.Cards.Single().Id);
            ToTheEnd(menu);
            Assert.IsNull(menu.Desk.PopUp);
            Assert.AreEqual(2, summon.Done.Count);
        }

        /// <summary>The sign at the tab is for something that may have happened, and not for a pull that was refused without a word.</summary>
        [Test]
        public void NoSignForWhatNeverHappened()
        {
            var (menu, summon) = SummonScreenTests.Open(_folder);
            using (menu)
            {
                menu.Start();
                SummonScreenTests.ToBanner(menu, "ba_lim");
                summon.Refuses = FakeServer.Refused("switched_off", SwitchedOff.Trailer, new SwitchedOff { Kind = SwitchKinds.Banner, Name = "ba_lim", Text = "Off." });
                menu.Tap("Single");
                menu.Pass(300);
                menu.Tap("Yes");
                menu.Pass(300);
                menu.Tap("Close");
                menu.Pass(600);
                Assert.IsNull(menu.Part("Tabs/Summon").Mark);
                Assert.AreEqual(1, Directory.GetFiles(_folder).Length, "it is kept all the same");
            }
            Assert.IsFalse(new PullMemory(_folder, Assert.Fail).Any(Guid.Empty), "and the phone remembers that");
        }

        /// <summary>What became tokens is nothing new, and of two that are as good the one of the banner is the last.</summary>
        [Test]
        public void NewAndFeatured()
        {
            var reply = new PullReply
            {
                Pulls = new[] { FakeSummon.One("u01", SummonTier.Star5, true), FakeSummon.One("u05", SummonTier.Star5), FakeSummon.One("u04", SummonTier.Star3) },
                Received = new Received { Lines = new[] { new ReceivedLine { As = ReceivedAs.Unit, Id = "u01" }, new ReceivedLine { As = ReceivedAs.UnitAsTokens, Id = "u05" }, new ReceivedLine { As = ReceivedAs.UnitInMail, Id = "u04" } } },
            };
            var cards = RevealCard.Of(reply, new PlayerStore(null!));
            CollectionAssert.AreEqual(new[] { "u04", "u05", "u01" }, cards.Select(c => c.Id));
            CollectionAssert.AreEqual(new[] { true, false, true }, cards.Select(c => c.IsNew));
        }

        /// <summary>One file that says nonsense, and one that cannot be opened, hide nothing.</summary>
        [Test]
        public void OneBadFileHidesNoOther()
        {
            var good = new PullRequest { RequestId = Guid.NewGuid(), BannerId = "ba_lim", Version = "v", SeenPulls = 1 };
            Kept(good, 1);
            File.WriteAllBytes(Path.Combine(_folder, "00000000000000000000000000000000.pull"), new byte[] { 255, 255, 255, 255, 15, 1, 1 });
            var held = Path.Combine(_folder, "00000000000000000000000000000001.pull");
            var told = new List<string>();
            using (new FileStream(held, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
                Assert.AreEqual(good.RequestId, new PullMemory(_folder, told.Add).Of(Guid.Empty).Single().Request.RequestId);
            Assert.AreEqual(1, told.Count);
            Assert.IsTrue(File.Exists(held), "it may be a good one, only not now");
            Assert.AreEqual(2, Directory.GetFiles(_folder).Length);
        }

        /// <summary>A pull that is paid, and every answer to it is lost. The question for Retry stands there.</summary>
        private static void Lose(PaperMenu menu, FakeSummon summon, string? brings = null)
        {
            if (brings != null) summon.Next.Enqueue(FakeSummon.One(brings, SummonTier.Ascended));
            menu.Start();
            SummonScreenTests.ToBanner(menu, "ba_lim");
            menu.Tap("Single");
            menu.Pass(300);
            for (var i = 0; i < 4; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            menu.Tap("Yes");
            menu.Pass(300);
            Assert.IsInstanceOf<MessagePopUp>(menu.Desk.PopUp);
        }

        /// <summary>Skip again and again, as somebody who looks at each one that it stops for.</summary>
        internal static void Skip(PaperMenu menu, Func<bool> there)
        {
            for (var i = 0; !there(); i++)
            {
                Assert.Less(i, 12, "Skip leads nowhere");
                Assert.IsTrue(menu.Tap("Close"));
                if (!there()) menu.Pass(Reveal.SeenTime + 20);
            }
        }

        private static void ToTheEnd(PaperMenu menu)
        {
            var portal = (RevealPopUp)menu.Desk.PopUp!;
            Skip(menu, () => menu.Desk.PopUp != portal);
            menu.Pass(300);
        }

        /// <summary>A request that never arrived is never sent by us on another day: no crystals go without the player.</summary>
        [Test]
        public void NothingIsPulledByItself()
        {
            var request = new PullRequest { RequestId = Guid.NewGuid(), BannerId = "ba_lim", Version = "ba_lim-v3", SeenPulls = 31 };
            foreach (var (days, left) in new[] { (1.02, 1), (1.1, 0), (8.0, 0) })
            {
                var (menu, summon) = SummonScreenTests.Open(Kept(request, days));
                using var _1 = menu;
                menu.Start();
                menu.Tap("Tabs/Summon");
                menu.Pass(1000);
                Assert.AreEqual(0, summon.Done.Count);
                Assert.IsNull(menu.Desk.PopUp);
                Assert.AreEqual(left, Directory.GetFiles(_folder).Length, days + " days");
            }

            // Somebody pulled on another phone, and this one never happened: the server says so, and it is forgotten.
            var (other, two) = SummonScreenTests.Open(Kept(new PullRequest { RequestId = Guid.NewGuid(), BannerId = "ba_lim", Version = "ba_lim-v3", SeenPulls = 20 }, .5));
            using (other)
            {
                other.Start();
                other.Tap("Tabs/Summon");
                other.Pass(1000);
                Assert.AreEqual(0, two.Done.Count);
                Assert.IsNull(other.Desk.PopUp);
                Assert.IsEmpty(Directory.GetFiles(_folder));
            }

            // Without a line, while the portal is switched off, or when the server broke: it is kept for the next time.
            var moved = new PullRequest { RequestId = Guid.NewGuid(), BannerId = "ba_lim", Version = "ba_lim-v3", SeenPulls = 20 };
            var off = FakeServer.Refused("switched_off", SwitchedOff.Trailer, new SwitchedOff { Kind = SwitchKinds.Feature, Name = "Summon" });
            foreach (var refuses in new[] { null, off, FakeServer.Refused(ErrorCodes.Internal) })
            {
                var (menu, summon) = SummonScreenTests.Open(Kept(moved, .5));
                using var _1 = menu;
                summon.Refuses = refuses;
                menu.Start();
                menu.Server.Offline = refuses == null;
                menu.Tap("Tabs/Summon");
                menu.Pass(5000);
                Assert.AreEqual(1, Directory.GetFiles(_folder).Length, refuses?.Status.Detail ?? "no line");
            }
        }

        [Test]
        public void TheFileSaysWhatWasSent()
        {
            var request = new PullRequest { RequestId = Guid.NewGuid(), BannerId = "ba_lim", Version = "v9", Multi = true, SeenPulls = 17 };
            var player = Guid.NewGuid();
            new PullMemory(_folder, Assert.Fail).Keep(new KeptPull(player, 5, request));
            var memory = new PullMemory(_folder, Assert.Fail);
            var kept = memory.Of(player).Single();
            Assert.AreEqual(MessagePackSerializer.Serialize(request), MessagePackSerializer.Serialize(kept.Request), "the server knows it by its very bytes");
            Assert.AreEqual(5, kept.AtMs);
            Assert.IsEmpty(memory.Of(Guid.NewGuid()), "another account on this phone sees nothing of it");
            Assert.IsFalse(memory.Any(Guid.NewGuid()));

            File.WriteAllBytes(Directory.GetFiles(_folder).Single(), new byte[] { 6, 112, 117 }); // the battery was empty in the middle
            Assert.IsEmpty(new PullMemory(_folder, Assert.Fail).Of(player));
            Assert.IsEmpty(Directory.GetFiles(_folder));
        }

        private string Kept(PullRequest request, double days)
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
            new PullMemory(_folder, Assert.Fail).Keep(new KeptPull(Guid.Empty, new FakeServer().TimeMs - (long)(days * 86_400_000), request));
            return _folder;
        }

        /// <summary>The server lives on while the app is gone: it did this request already and knows its answer.</summary>
        private static void CopyOf(PaperMenu menu, FakeSummon summon, PullRequest request, PulledOne brought)
        {
            summon.Next.Enqueue(brought);
            menu.Start();
            menu.Desk.Server.Service<ISummonService>().Pull(request).ResponseAsync.GetAwaiter().GetResult();
        }

        private static List<(Beat Beat, int Card)> Beats(Reveal reveal)
        {
            var beats = new List<(Beat, int)> { (reveal.Beat, reveal.Card) };
            reveal.Open();
            for (; reveal.Beat != Beat.All; reveal.Advance(Reveal.TimeOf(reveal.Beat) - reveal.Since)) beats.Add((reveal.Beat, reveal.Card));
            beats.Add((reveal.Beat, reveal.Card));
            return beats;
        }

        private static PullReply Reply(params SummonTier[] tiers) => new PullReply
        {
            Pulls = tiers.Select((t, i) => new PulledOne { Id = "u" + i, Tier = t }).ToArray(),
            Received = new Received { Lines = tiers.Select((t, i) => new ReceivedLine { As = ReceivedAs.Unit, Id = "u" + i }).ToArray() },
        };
    }
}
