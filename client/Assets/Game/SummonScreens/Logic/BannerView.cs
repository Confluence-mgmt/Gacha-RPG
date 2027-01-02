using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Game.UiKit;
using Grpc.Core;

namespace Game.SummonScreens
{
    /// <summary>What another feature puts at the free place above the two buttons for crystals: the same pulls for money.</summary>
    public interface IBesideThePulls
    {
        /// <summary>At the bottom, from 30 to 530 and from 1600 to 1724. Nothing, when there is nothing for this player.</summary>
        IEnumerable<Element> Parts(MenuDesk desk, BannerPage page);

        /// <summary>The page was asked for anew. It draws itself again when this knows more.</summary>
        void Loaded(MenuDesk desk, BannerPage page);

        void Tapped(MenuDesk desk, BannerPage page, string id);
    }

    /// <summary>
    /// One banner: a stage that shows by itself what is new, and below it the crystals, the counter and the prices. Measures:
    /// docs/REFERENCE_TOUR.md, "Summon"; README.md has the seconds of the recording. The try-out, the pull for bought crystals only and
    /// the tickets of the reference do not exist here: their places are free.
    /// </summary>
    public sealed class BannerView : MenuPage
    {
        // Milliseconds, measured (README.md). A page of the stage slides in the time in which any page opens.
        public const float PosterStays = 4400, ArrowBlinks = 600;

        /// <summary>The stage: wider than a phone, so that a tablet has no edge either.</summary>
        private const float Wide = 1440, Top = 523, Bottom = 1506;

        /// <summary>How high the stage is on the glass the pages are drawn for. A taller one shows more ground.</summary>
        public const float StageHigh = Bottom - Top;

        private const string New = "Stage/", Old = "Before/", Swipe = "Stage";

        /// <summary>Set by the feature that brings it, by a test in the test. Null: the place stays free.</summary>
        public static IBesideThePulls? Beside { get; set; }

        private readonly PullMemory _memory;
        private readonly SummonMoves _moves = new SummonMoves();
        private BannerInfo _info;
        private BannerPage? _page;

        /// <summary>A pull from before waits until nothing is in front.</summary>
        private bool _later;
        private DoorInfo? _paid;
        private List<StagePage> _pages = new List<StagePage> { new PosterPage() };
        private int _at, _before, _way = 1;
        private float _stands, _arrows;
        private float? _walks;
        private bool _gone, _bright;

        /// <summary>The end that the server was asked about when it came.</summary>
        private long _asked;

        /// <param name="info">From the list: the page says what it knows at once, and asks for the rest.</param>
        public BannerView(PullMemory memory, BannerInfo info) => (_memory, _info) = (memory, info);

        public override string? Title => Say.Kind(Desk, _info.Kind);

        /// <summary>Everything that has to be known before crystals go.</summary>
        private bool Ready => _page != null && _paid != null && !Over && Off == null;

        /// <summary>Our switch is off for it, and the server would refuse a pull. The player's store knows it before.</summary>
        private SwitchedOff? Off => Desk.Player.Switches.Maintenance ?? Desk.Player.Switches.Off.FirstOrDefault(o => o.Kind == SwitchKinds.Banner && o.Name == _info.Id || o.Kind == SwitchKinds.Feature && o.Name == "Summon");

        private bool Over => _gone || Say.IsOver(Desk, _info);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            foreach (var e in Stage()) yield return e;
            if (_pages.Count > 1)
            {
                yield return Arrow("Previous", "arrow_before", 4);
                yield return Arrow("Next", "arrow_next", 1002);
                yield return Make.Part("Dots", "star-row", "bottom", 540 - 17 * _pages.Count, 1509, 34 * _pages.Count, 30, e => (e.Form, e.Count, e.Max) = ("orbs", 0, _pages.Count));
                yield return Dot();
            }

            var player = Desk.Player;
            var things = _info.Kind == SummonKind.Equipment;
            yield return Make.Text("Room", "bottom", 30, 1514, 390, 54, words.Text(things ? TextIds.Items : TextIds.Units,
                ("count", Written.Number(things ? player.Items.Count : player.Units.Count)), ("places", Written.Number(things ? player.Box.ItemPlaces : player.Box.UnitPlaces))), "label");
            yield return Make.Text("Held", "bottom", 650, 1514, 400, 54, words.Text(TextIds.Held, ("count", Written.Number(player.Crystals))), "label", "right");

            // One tray for all that is counted here. At its left the same pulls for money have their place. Without any the way to the sure one is there, as a bar.
            var offers = Ready && Beside is { } beside ? beside.Parts(Desk, _page!).ToArray() : Array.Empty<Element>();
            yield return Make.Part("Tray", "art", "bottom", 16, 1578, 1048, 168, e => (e.Art, e.Form, e.Tint) = ("pill", "plate", "well"));
            // The counter to the sure one, at the place of the counter for the exchange. With a free choice it is that one.
            var choice = _info.Choice;
            var (now, end, sign) = choice.After > 0 && !choice.Taken ? (choice.Ready ? choice.After : Math.Min(choice.After, _info.Counters.Pulls), (long)choice.After, "gift") : (_info.Counters.SinceBest, _info.SureAt, "summon");
            if (end == 1 && sign == "summon") end = 0; // always sure: nothing to count
            if (end > 0)
                yield return Make.Part("Counter", "second-button", "bottom", 543, 1600, 244, 124, e =>
                {
                    (e.Icon, e.Text, e.Text2, e.Role) = (sign, now + "/" + end, words.Text(sign == "gift" ? TextIds.Choice : TextIds.Counter, ("count", end)), "number");
                    if (choice.Ready) (e.Tint, e.Mark) = ("heal", "!");
                });
            if (end > 1 && offers.Length == 0) yield return Make.Part("Counter/Bar", "progress-bar", "bottom", 48, 1644, 472, 36, e => (e.Value, e.Tint) = (Math.Min(1, (float)now / end), choice.Ready ? "heal" : "gold"));
            yield return Make.Text("Paid", "bottom", 800, 1606, 250, 50, words.Text(TextIds.Paid, ("count", Written.Number(player.CrystalsPaid))), "label", "right");
            yield return Make.Text("Free", "bottom", 800, 1662, 250, 50, words.Text(TextIds.Free, ("count", Written.Number(player.CrystalsFree))), "label", "right");

            foreach (var e in offers) yield return e;
            yield return Buy("Single", 30, words.Text(TextIds.PullOne), _info.PriceSingle);
            yield return Buy("Multi", 575, words.Text(TextIds.PullMany, ("count", _info.MultiCount)), _info.PriceMulti);

            yield return Make.Part("End", "art", "bottom", 250, 1928, 790, 74, e => (e.Art, e.Tint) = ("band", "well"));
            yield return Make.Text("End/Words", "bottom", 280, 1934, 560, 62, Over ? words.Text(TextIds.OverTitle) : Say.Ends(Desk, _info), "label");
            yield return Make.Part("Details", "second-button", "bottom", 850, 1903, 200, 124, e =>
            {
                e.Text = words.Text(TextIds.Details);
                if (_page == null) e.State = State.Loading;
            });
        }

        public override async Task LoadAsync()
        {
            var server = Desk.Server;
            var page = server.Service<ISummonService>().GetBanner(new GetBannerRequest { BannerId = _info.Id }).ResponseAsync;
            var privacy = server.Service<IPrivacyService>().GetPrivacy().ResponseAsync;
            try { await Task.WhenAll(page, privacy); }
            catch (RpcException e) when (page.IsFaulted && PullsBefore.NeverHappened(e))
            {
                _gone = true; // it stands there and says so, and asks no more
                Show();
                throw;
            }
            _page = page.Result;
            _info = _page.Info;
            _paid = privacy.Result.Doors.FirstOrDefault(d => d.Door == PrivacyDoor.PaidPull) ?? new DoorInfo { Door = PrivacyDoor.PaidPull, Why = DoorReason.Closed };
            var pages = StagePage.Of(Desk.Config, _page);
            // After a pull it is the same banner: the stage goes on where it was.
            if (pages.Count != _pages.Count) (_at, _walks, _stands) = (0, null, 0);
            _pages = pages;
            Show();
            if (!Stands) return; // what is open now came out of another one
            // What was opened out of this page says the same as the page.
            if (Desk.PopUp is DetailsPopUp details) details.Renew(_page);
            if (Desk.PopUp is ChoosePopUp choose) choose.Renew(_page);
            Beside?.Loaded(Desk, _page);
            if (await PullsBefore.ShowAsync(this, Desk, _memory)) _later = true;
        }

        public override void Tapped(string id)
        {
            switch (id)
            {
                case "Previous":
                    Turn(-1);
                    break;
                case "Next":
                    Turn(1);
                    break;
                case "Details" when _page != null:
                    Desk.Open(new DetailsPopUp(_page));
                    break;
                case "Counter" when _page != null:
                    if (_info.Choice.After > 0 && !_info.Choice.Taken) Desk.Open(new ChoosePopUp(_page, () => Desk.Load(this)));
                    else Desk.Open(new DetailsPopUp(_page));
                    break;
                case var one when one.StartsWith(New + "All/", StringComparison.Ordinal):
                    if (_walks != null || !(_pages[_at] is MovesPage moves)) break;
                    _moves.Pick(moves, one[^1] - '0');
                    foreach (var e in Slot(New, moves, 0)) Change(e);
                    break;
                case "Single":
                    Ask(false);
                    break;
                case "Multi":
                    Ask(true);
                    break;
                default:
                    if (Ready) Beside?.Tapped(Desk, _page!, id);
                    break;
            }
        }

        public override void Swiped(string name, int way) => Turn(way);

        public override void Tick(float milliseconds)
        {
            if (_later && Desk.PopUp == null && !Desk.Busy && Stands)
            {
                _later = false;
                Desk.Load(this);
            }
            Clock();
            if (Desk.PopUp != null) return; // nobody sees it
            if (_pages.Count < 2) return;
            _arrows += milliseconds;
            if (_arrows >= ArrowBlinks)
            {
                (_arrows, _bright) = (0, !_bright);
                Change(Arrow("Previous", "arrow_before", 4));
                Change(Arrow("Next", "arrow_next", 1002));
            }
            if (_walks != null)
            {
                _walks += milliseconds;
                // Who comes is drawn from the first picture of the slide on, and who leaves stays on his page until it is gone.
                if (_pages[_at] is MovesPage comes) _moves.Tick(comes, milliseconds);
                if (_walks >= Desk.Look.Time("open"))
                {
                    _walks = null;
                    if (_pages[_before % _pages.Count] is MovesPage && _pages[_at] is not MovesPage) _moves.Drop();
                }
                foreach (var e in Stage()) Change(e);
                return;
            }
            if (_pages[_at] is PosterPage)
            {
                _stands += milliseconds;
                if (_pages.Count > 1 && _pages[1] is MovesPage next) _moves.Expect(next);
                if (_stands >= PosterStays) Turn(1);
            }
            else if (_pages[_at] is MovesPage moves && _moves.Tick(moves, milliseconds))
                foreach (var e in Slot(New, moves, 0)) Change(e);
        }

        public override void Left()
        {
            _moves.Drop();
            StageFigures.Free();
        }

        /// <summary>Its end can come while the player looks at it. What is left till then the frame writes anew (Desk.Left).</summary>
        private void Clock()
        {
            if (_gone || _asked == _info.EndsAtMs || !Over) return;
            _asked = _info.EndsAtMs; // the server has the last word, once: its end can have moved
            Show(); // the buttons are dull at once
            Desk.Load(this);
        }

        /// <summary>price in crystals, right on the button. Dull while something is missing, and a tap says what.</summary>
        private Element Buy(string id, float x, string words, int price)
        {
            var coming = _page == null && !Over;
            var dull = !coming && (!Ready || price > Desk.Player.Crystals || Shut(price));
            return Make.Part(id, dull ? "second-button" : "main-button", "bottom", x, 1760, 485, 129, e =>
            {
                (e.Text, e.Text2, e.Icon) = (words, Written.Number(price), "crystal");
                if (coming) e.State = State.Loading;
                if (dull) e.Tint = "off";
            });
        }

        /// <summary>It would need bought crystals, and those buy no pull here.</summary>
        private bool Shut(int price) => _paid is { IsOpen: false } && price > Desk.Player.CrystalsFree;

        private void Ask(bool multi)
        {
            var words = Desk.Words;
            var close = words.Text(Menu.TextIds.Close);
            if (Over)
            {
                Desk.Open(new MessagePopUp(words.Text(TextIds.OverTitle), words.Text(TextIds.Over), close));
                return;
            }
            if (Off is { } off)
            {
                var until = off.UntilMs is { } ms && ms > Desk.Now.ToUnixTimeMilliseconds() ? "\n" + words.Text(Menu.TextIds.OffUntil, ("time", Desk.Left(ms))) : "";
                Desk.Open(new MessagePopUp(words.Text(Menu.TextIds.OffTitle), off.Text + until, close));
                return;
            }
            if (!Ready) return;
            // One and the same from the question to the server: the page may learn of another price or count while the box stands there, and
            // what the player did not see he does not buy. The server compares the version and the count, and refuses.
            var info = _info;
            var price = multi ? info.PriceMulti : info.PriceSingle;
            if (price > Desk.Player.Crystals)
            {
                var text = words.Text(TextIds.NotEnough, ("price", Written.Number(price)), ("count", Written.Number(Desk.Player.Crystals)));
                var place = MenuPlaces.FindThere("Crystals")?.Id ?? "Shop";
                var shop = MenuPlaces.Find(place) != null && _paid!.IsOpen;
                Desk.Open(shop ? new MessagePopUp(words.Text(TextIds.NotEnoughTitle), text, close, words.Text(TextIds.Shop), () => Desk.Go(place)) : new MessagePopUp(words.Text(TextIds.NotEnoughTitle), text, close));
                return;
            }
            if (Shut(price))
            {
                Desk.Open(new MessagePopUp(words.Text(TextIds.ClosedTitle), Say.Closed(Desk, _paid!.Why), close));
                return;
            }
            Desk.Open(new AskPopUp(multi ? words.Text(TextIds.PullMany, ("count", info.MultiCount)) : words.Text(TextIds.PullOne), price, () => Pull(info, multi)));
        }

        private void Pull(BannerInfo info, bool multi)
        {
            if (Desk.Busy) return;
            var kept = new KeptPull(PullsBefore.Player, Desk.Now.ToUnixTimeMilliseconds(), new PullRequest { RequestId = Guid.NewGuid(), BannerId = info.Id, Version = info.Version, Multi = multi, SeenPulls = info.Counters.Pulls });
            _memory.Keep(kept);
            _ = Desk.ChangeAsync(kept.Request, (s, r) => s.Service<ISummonService>().Pull(r), reply =>
            {
                // Else it stays in the memory, and the page looks there each time it loads.
                if (Stands) PullsBefore.Open(Desk, _memory, kept, reply, info, () => Ask(multi));
                Desk.Player.Take(reply.Received);
                Desk.Load(this); // the counts are others now
            }, refused =>
            {
                if (PullsBefore.NeverHappened(refused)) _memory.Forget(kept.Request.RequestId);
                Desk.Load(this);
                return false;
            }); // when nobody knows what became of it the frame says so and loads the page again, which looks back then
        }

        private void Turn(int way)
        {
            if (_walks != null || _pages.Count < 2) return;
            (_before, _way, _walks, _stands) = (_at, way, 0, 0);
            _at = (_at + way + _pages.Count) % _pages.Count;
            if (_pages[_before] is MovesPage) _moves.Leave(Old + "Ground");
            // No Show here: moved words would count as another page and be built anew in the middle of the slide.
            foreach (var e in Stage()) Change(e);
            Change(Dot());
        }

        private Element Dot() => Make.Part("Dots/Now", "art", "bottom", 540 - 17 * _pages.Count + 34 * _at + 2, 1509, 30, 30, e => (e.Art, e.Tint) = ("orb_on", "ready"));

        private Element Arrow(string id, string art, float x) => Make.Part(id, "art", "middle", x, 935, 74, 96, e =>
            (e.Art, e.Tint, e.HitNumbers) = (art, _bright ? "gold" : "sign", new[] { x - 26, 900f, 126, 166 }));

        // ---- the stage

        /// <summary>The buttons of the abilities: a name may take two lines.</summary>
        private const float AllHigh = 150;

        /// <summary>A long name stands on two lines, broken at the gap nearest to its middle. Letters cannot be smaller than they are here. A test measures the names of every hero.</summary>
        private static string Broken(string name)
        {
            if (name.Length <= OneLine || !name.Contains(' ')) return name;
            var gap = Enumerable.Range(0, name.Length).Where(i => name[i] == ' ').OrderBy(i => Math.Abs(i - name.Length / 2f)).First();
            return name.Substring(0, gap) + "\n" + name.Substring(gap + 1);
        }

        private const int OneLine = 16;

        /// <summary>There is a page with the abilities of a hero.</summary>
        private bool Plays => _pages.Any(p => p is MovesPage);

        private IEnumerable<Element> Stage()
        {
            var way = _walks is { } since ? Desk.Look.Ease("arrive").At(since / Desk.Look.Time("open")) : 1;
            foreach (var e in Slot(Old, _pages[_before % _pages.Count], _walks == null ? 2 * Wide : -Wide * _way * way)) yield return e;
            foreach (var e in Slot(New, _pages[_at % _pages.Count], Wide * _way * (1 - way))) yield return e;
        }

        /// <summary>Every page of the stage has the same parts, so that it slides and moves without being built anew. aside: how far it is to the right.</summary>
        private IEnumerable<Element> Slot(string slot, StagePage page, float aside)
        {
            var words = Desk.Words;
            var there = Math.Abs(aside) < Wide; // beside the glass it has no words
            var (moves, values) = (page as MovesPage, page as ValuesPage);
            var about = moves?.Unit.Id ?? values?.Id ?? _info.Featured;
            var unit = moves?.Unit ?? values?.Unit;
            var move = moves == null ? null : _moves.Now(moves);

            yield return Make.Part(slot + "Ground", "art", "tall", aside - (Wide - 1080) / 2, Top, Wide, Bottom - Top, e =>
            {
                e.Art = moves != null ? "stage_floor" : "stage_poster";
                if (slot == New) (e.Swipe, e.HitNumbers) = (Swipe, new[] { 130f, Top, 820, (Plays ? 1276 : Bottom) - Top }); // it ends over the four buttons, on a small phone too. They take the page along themselves
            });

            yield return Make.Part(slot + "Edge", "art", "top", (moves == null ? -(Wide - 1080) / 2 : 3000) + aside, Top, Wide, 64, e => (e.Art, e.Tint, e.Turn) = ("stage_fade", "night", 180));

            // The words stand at the very foot of the poster, so that all the rest is for the portal: it is the heart of this page.
            var poster = page is PosterPage;
            var promises = poster ? Say.Promises(Desk, _info).ToArray() : Array.Empty<string>();
            var wordsAt = Bottom - 12 - 98 - 48 * Math.Max(1, promises.Length);
            // The portal behind the figure, beside the values at the right. It is round on every glass, and as large as there is room over the words: painted into the ground it was pressed flat on a tablet.
            var largest = wordsAt - Top - 12;
            var (middleX, middleY, ring) = values != null ? (893f, 1010f, 560f) : (540f, Top + 8 + largest / 2, largest);
            yield return Make.Part(slot + "Portal", "art", "between", (moves == null ? middleX - ring / 2 : 3000) + aside, middleY - ring / 2, ring, ring, e => e.Art = "portal_lit");

            // Poster and values: the whole figure, as high as the stage. On the poster the words lie over his boots.
            var large = moves == null && about != null;
            var known = about != null && Things.IsUnit(about);
            var (left, top, wide, high) = known ? HeroArt.Stand(about!, values != null ? 490 : 228, 520, 624, 1006) : (values != null ? 540 : 330, 700, 420, 420);
            yield return Make.Part(slot + "Whole", "art", "between", (large ? left : 3000) + aside, top, wide, high, e => e.Art = about == null ? "icon_summon" : known ? Things.Figure(about) : "icon_" + Things.Icon(about));
            foreach (var e in _moves.Parts(slot, moves, aside, slot == New && _walks == null)) yield return e;

            var head = moves != null || values != null;
            yield return Make.Part(slot + "Element", "art", "top", (unit != null ? 30 : 3000) + aside, 540, 64, 64, e =>
            {
                var element = unit == null ? "neutral" : Things.ElementOf(Desk.Config, unit.Id);
                (e.Art, e.Tint) = element == "neutral" ? ("icon_units", "sign") : ("element_" + element, "element_" + element);
            });
            yield return Make.Text(slot + "Name", "top", (moves != null ? 108 : 40) + aside, moves != null ? 538 : 626, 900, 68, head && there ? Things.Name(words, about!) : null, "section");
            yield return Make.Part(slot + "Move/Plate", "art", "top", (move != null ? 0 : 3000) + aside, 612, 640, 64, e => (e.Art, e.Tint) = ("title", "title"));
            yield return Make.Text(slot + "Move", "top", 40 + aside, 614, 560, 60, move != null && there ? Called(move) : null, "body");
            // All four at the foot, with the one that is on now lit: what he can do is there at a glance, and a tap plays it.
            for (var i = 0; i < 4; i++)
            {
                var one = moves != null && i < moves.Moves.Length ? moves.Moves[i] : null;
                var isNow = one != null && _moves.IsNow(moves!, i);
                var x = 14 + 264 * i;
                yield return Make.Part(slot + "All/" + i, one != null && there ? "second-button" : "art", "bottom", x + (slot == Old || one != null ? aside : 0), Bottom - AllHigh, 260, AllHigh, e =>
                {
                    // The glass lays out once where a finger can go down, when the page is built: so on every page of the stage it is where the buttons of his page will stand. The page that goes takes no taps.
                    if (slot == New && Plays) (e.Swipe, e.HitNumbers) = (Swipe, new[] { x, Bottom - AllHigh, 260, AllHigh });
                    e.Means = one == null ? "none" : about + " " + i; // whose move it is
                    if (one == null || !there)
                    {
                        e.Art = "clear";
                        return;
                    }
                    (e.Tint, e.State) = (isNow ? "physical" : "button", isNow ? State.Selected : State.Normal);
                    (e.Text, e.Text2) = (Kind(one), words.HasName("skill." + one.Skill) ? Broken(words.Name("skill." + one.Skill)) : null);
                });
            }

            string Kind(StageMove what) => what.Words == TextIds.Skill ? words.Text(what.Words) : words.Name(what.Words);
            string Called(StageMove what) => words.HasName("skill." + what.Skill) ? Kind(what) + "  " + words.Name("skill." + what.Skill) : Kind(what);

            var stats = values?.Unit?.Stats90 ?? values?.Item?.Stats;
            var stars = values?.Unit?.Stars ?? values?.Item?.Stars ?? 0;
            for (var i = 0; i < 6; i++) // a row of the kit would have a star beside the glass, and nothing may leave it but pictures
            {
                var x = i < stars ? (unit != null ? 108 : 34) + 54 * i : 3000;
                yield return Make.Part(slot + "Star/" + (i + 1), "art", "top", x + aside, 545, 54, 54, e => (e.Art, e.Tint) = ("icon_star", "star"));
            }
            yield return Make.Text(slot + "Level", "top", 40 + aside, 692, 440, 50, there && values?.Unit != null ? words.Text(TextIds.Level90) : null, "body");
            // Right of the arrow, which stands at their height on a small glass.
            var rows = new[] { (TextIds.Hp, "heal", stats?.Hp), (TextIds.Atk, "physical", stats?.Atk), (TextIds.Def, "defense", stats?.Def) };
            for (var i = 0; i < rows.Length; i++)
            {
                var (word, tint, value) = rows[i];
                yield return Make.Part(slot + "Value/" + i, "art", "top", (stats != null ? 110 : 3000) + aside, 746 + 58 * i, 110, 52, e => (e.Art, e.Tint) = ("pill", tint));
                yield return Make.Text(slot + "Value/" + i + "/Word", "top", 110 + aside, 746 + 58 * i, 110, 52, there && stats != null ? words.Text(word) : null, "label", "center");
                yield return Make.Text(slot + "Value/" + i + "/Number", "top", 242 + aside, 746 + 58 * i, 240, 52, !there || value == null ? null : Written.Number((long)value), "number");
            }

            // The words at the foot of the poster, as the reference has them: what is sure, and when.
            var lines = there ? promises : Array.Empty<string>();
            // It rises softly out of the dark of the page, so nothing cuts him, and the words stand where it is dark. The values have only the end of the picture to hide.
            var fades = (poster ? 1.7f : .6f) * (Bottom - wordsAt);
            yield return Make.Part(slot + "Band", "art", "bottom", (moves == null ? -(Wide - 1080) / 2 : 3000) + aside, Bottom - fades, Wide, fades, e => (e.Art, e.Tint) = ("stage_fade", "night"));
            yield return Make.Text(slot + "Title", "bottom", 40 + aside, wordsAt + 10, 1000, 72, poster && there ? Say.Banner(Desk, _info) : null, "title", "center");
            for (var i = 0; i < 4; i++)
                yield return Make.Text(slot + "Line/" + i, "bottom", 40 + aside, wordsAt + 84 + 48 * i, 1000, 46, i < lines.Length ? lines[i] : null, "label", "center");
            // Who plays is as in the fight, so nothing has to be said. A painting says what it is.
            yield return Make.Text(slot + "Note", "top", 40 + aside, 680, 620, 44, moves != null && there && !StageFigures.Has(moves.Unit.Id) ? words.Text(TextIds.Note) : null, "small");
        }
    }
}
