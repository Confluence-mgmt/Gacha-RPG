using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.ShopScreens
{
    /// <summary>
    /// The shops below each other, each with one offer that a finger turns. Measures: README.md. Nothing here takes real money: the
    /// large banner and the plus lead to the place that does, and are only there while that is there for this player.
    /// </summary>
    public sealed class ShopPage : MenuPage
    {
        private const string Money = "Crystals", MoneyPlus = "Money/Plus", MoreRoom = "MoreRoom", Before = "Before/", After = "After/";

        /// <summary>What a group needs beside its card: its name above, dots and line below. And by how much a card grows at most while there are few.</summary>
        private const float Beside = 187, Name = 83, MostTaller = 1.5f;

        /// <summary>More offers than these are counted in numbers: nobody reads thirty dots.</summary>
        private const int MostDots = 12;

        private readonly OpenShops _shops = new OpenShops();
        private readonly Dictionary<string, int> _stands = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly SideWay _side = new SideWay();
        private readonly Dictionary<string, int> _ranks = new Dictionary<string, int>(StringComparer.Ordinal);
        private string _turned = "";
        private string? _gone;

        public override bool HasTopBar => false;
        public override float MostStretch => 1; // it uses the room itself
        public override bool HasBack => false;

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part("Head", "art", "roof", 0, 0, 1080, 321, e => (e.Wide, e.Art, e.Tint) = (true, "bar_top", "panel"));
            if (Rooms.Any()) yield return Make.Part(MoreRoom, "second-button", "top", 30, 206, 191, 102, e => (e.Text, e.Role) = (words.Text(TextIds.MoreRoom), "label"));
            yield return Make.Part("Head/Sign", "art", "top", 262, 196, 112, 112, e => e.Art = "icon_shop");
            yield return Make.Text("Head/Title", "top", 390, 210, 230, 84, words.Text(Menu.TextIds.Tab + "shop"), "title");
            var player = Desk.Player;
            foreach (var (id, word, count, y) in new[] { ("Paid", TextIds.Paid, player.CrystalsPaid, 198), ("Free", TextIds.Free, player.CrystalsFree, 253) })
            {
                yield return Make.Text(id, "top", 620, y, 118, 54, words.Text(word), "label");
                yield return Make.Part(id + "/Sign", "art", "top", 740, y + 7, 40, 40, e => (e.Art, e.Tint) = ("icon_crystal", "crystal"));
                yield return Make.Text(id + "/Count", "top", 784, y, 154, 54, player.Loaded ? Written.Number(count) : null, "number", "right");
            }
            if (Sells)
            {
                yield return Make.Part(MoneyPlus, "icon-button", "top", 950, 195, 124, 124, e => e.Icon = "plus");
                yield return Make.Part(Money, "banner-card", "list", 30, 345, 1020, 250, e => (e.Text, e.Art) = (words.Text(TextIds.Money), "place"));
                foreach (var (name, x, y, size) in new[] { ("1", 620, 415, 100), ("2", 880, 405, 110), ("3", 720, 365, 170) })
                    yield return Make.Part(Money + "/" + name, "art", "list", x, y, size, size, e => (e.Art, e.Tint) = ("icon_crystal", "crystal"));
            }
            if (!_shops.Loaded)
            {
                for (var i = 0; i < 3; i++) yield return Make.Part("Coming " + i, "banner-card", "list", 87, First + Name + (Beside + Offer.Height) * i, 906, Offer.Height, e => (e.Text, e.State) = ("", State.Loading));
                yield break;
            }
            var groups = Groups;
            if (groups.Count == 0) yield return Make.Text("None", "list", 80, 860, 920, 60, words.Text(TextIds.None), "body", "center");
            var art = ShopArt.Of(groups.Select(s => s.Shop.Id).ToArray());
            for (var i = 0; i < groups.Count; i++)
                foreach (var e in Group(groups[i], art[i], TopOf(i, groups.Count), Taller(groups.Count))) yield return e;
        }

        /// <summary>Right under the head. While the shop for money is there, its banner stands first.</summary>
        private float First => Sells ? 627 : 345;

        /// <summary>A few groups use the room that is there, so that the page does not end in the dark. From one glass to the next that is not the same.</summary>
        private float Taller(int groups) => Math.Max(1, Math.Min(MostTaller, ((Desk.GlassHigh - 56 - First) / Math.Max(1, groups) - Beside) / Offer.Height));

        private float TopOf(int group, int groups) => First + (Beside + Offer.Height * Taller(groups)) * group;

        private IEnumerable<Element> Group(ShopPageInfo shop, string art, float y, float taller)
        {
            var high = Offer.Height * taller;
            var id = shop.Shop.Id;
            yield return Make.Part("Group/" + id, "name-plate", "list", 208, y, 664, 66, e => (e.Text, e.Role) = (ShopWords.Shop(Desk.Words, id), "section"));
            var at = Standing(shop);
            var turns = _side.Walks && _turned == id;
            if (turns && shop.Lines.FirstOrDefault(l => l.Id == _gone) is { } gone)
                foreach (var e in Offer.Parts(Desk, shop, gone, art, y + Name, taller, _side.Goes)) yield return e;
            foreach (var e in Offer.Parts(Desk, shop, shop.Lines[at], art, y + Name, taller, turns ? _side.Comes : (float?)null)) yield return e;
            var count = shop.Lines.Length;
            if (count > 1)
            {
                yield return Arrow(Before + id, 8, 0, "icon_before", y + Name + high / 2 - 62);
                yield return Arrow(After + id, 1022, 956, "icon_next", y + Name + high / 2 - 62);
                if (count > MostDots) yield return Make.Text("Dots/" + id, "list", 440, y + Name + high + 6, 200, 46, Desk.Words.Text(TextIds.Which, ("at", at + 1), ("count", count)), "label", "center");
                else
                    for (var i = 0; i < count; i++)
                    {
                        var on = i == at;
                        yield return Make.Part("Dot/" + id + "/" + i, "art", "list", 540 + 34 * (i - (count - 1) / 2f) - 11, y + Name + high + 17, 22, 22, e => (e.Art, e.Tint) = on ? ("orb_on", "ready") : ("orb", "edge"));
                    }
            }
            yield return Make.Part("Line/" + id, "art", "list", 20, y + Name + high + 61, 1040, 4, e => (e.Art, e.Tint) = ("line", "edge"));
        }

        private static Element Arrow(string id, float x, float hit, string art, float y) =>
            Make.Part(id, "art", "list", x, y + 32, 50, 60, e => (e.Art, e.Tint, e.HitNumbers) = (art, "ready", new[] { hit, y, 124f, 124f }));

        public override async Task LoadAsync()
        {
            await _shops.LoadAsync(Desk);
            Show();
        }

        public override void Tapped(string id)
        {
            if (id == Money || id == MoneyPlus) Desk.Go(Money);
            else if (id == MoreRoom) Desk.Open(new RoomPopUp(_shops));
            else if (id.StartsWith(Before, StringComparison.Ordinal)) Turn(id.Substring(Before.Length), -1);
            else if (id.StartsWith(After, StringComparison.Ordinal)) Turn(id.Substring(After.Length), 1);
            else if (!_side.Walks && Groups.SelectMany(s => s.Lines.Select(l => (s, l))).FirstOrDefault(o => Offer.Id(o.s.Shop.Id, o.l.Id) == id) is { l: { } line } offer)
                Desk.Open(new BuyPopUp(_shops, offer.s, line));
        }

        public override void Swiped(string name, int way)
        {
            if (name.StartsWith(Offer.Prefix, StringComparison.Ordinal)) Turn(name.Substring(Offer.Prefix.Length), way);
        }

        public override void Tick(float milliseconds)
        {
            if (_shops.Closed(Desk.Now)) Show();
            if (_shops.Due(Desk.Now)) Desk.Load(this);
            if (!_side.Walks) return;
            var there = _side.Tick(milliseconds, Desk.Look);
            var groups = Groups;
            var index = groups.ToList().FindIndex(s => s.Shop.Id == _turned);
            if (there || index < 0)
            {
                Show();
                return;
            }
            var (shop, art) = (groups[index], ShopArt.Of(groups.Select(s => s.Shop.Id).ToArray())[index]);
            var (y, taller) = (TopOf(index, groups.Count) + Name, Taller(groups.Count));
            if (shop.Lines.FirstOrDefault(l => l.Id == _gone) is { } gone)
                foreach (var e in Offer.Parts(Desk, shop, gone, art, y, taller, _side.Goes)) Change(e);
            foreach (var e in Offer.Parts(Desk, shop, shop.Lines[Standing(shop)], art, y, taller, _side.Comes)) Change(e);
        }

        private bool Sells => Desk.Player.Loaded && MenuPlaces.FindThere(Money) != null;

        private void Turn(string shop, int way)
        {
            if (_side.Walks || !(Groups.FirstOrDefault(s => s.Shop.Id == shop) is { } it) || it.Lines.Length < 2) return;
            var at = Standing(it);
            (_turned, _gone) = (shop, it.Lines[at].Id);
            _stands[shop] = (at + way + it.Lines.Length) % it.Lines.Length;
            _side.Start(way);
            Show();
        }

        /// <summary>Which line of it stands there. There may be fewer than before.</summary>
        private int Standing(ShopPageInfo shop) => _stands.TryGetValue(shop.Shop.Id, out var at) ? Math.Min(at, shop.Lines.Length - 1) : 0;

        /// <summary>A shop that sells only room in the box is behind the button at the top instead. The one that somebody was led to stands first.</summary>
        private IReadOnlyList<ShopPageInfo> Groups => _shops.At(Desk.Now).Where(s => !s.Lines.All(ShopWords.OnlyPlaces)).OrderBy(s => s.Shop.Id == With as string ? 0 : 1).ThenBy(Rank).ToArray();

        /// <summary>First what can be paid now, then what can be earned, and at the end what is not open yet. As it was when he came: nothing moves away under a finger that has just bought something.</summary>
        private int Rank(ShopPageInfo shop)
        {
            if (!Desk.Player.Loaded) return 0;
            if (!_ranks.TryGetValue(shop.Shop.Id, out var rank))
                _ranks[shop.Shop.Id] = rank = shop.Lines.All(l => ShopWords.Needs(Desk, l) != null) ? 2 : shop.Lines.Any(l => !ShopWords.SoldOut(l) && l.Price.All(p => Desk.Player.Count(p.Item) >= p.Count)) ? 0 : 1;
            return rank;
        }
        private IEnumerable<ShopPageInfo> Rooms => _shops.At(Desk.Now).Where(s => s.Lines.All(ShopWords.OnlyPlaces));
    }
}
