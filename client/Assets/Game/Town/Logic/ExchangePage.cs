using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.ShopScreens;
using Game.UiKit;

namespace Game.Town
{
    /// <summary>
    /// A house where things are taken for others: at the alchemist what is always there, at the shrine what ends, as that of an event.
    /// The shops of the server that ask for crystals are none of these, they are in the shop.
    /// </summary>
    public sealed class ExchangePage : MenuPage
    {
        private const string Tab = "Shops/";
        private const float First = 846;
        private readonly OpenShops _shops = new OpenShops();
        private readonly LongList _list = new LongList("Line", 1, new Box(60, First, 960, 150), 0, 166);

        /// <summary>In the second line of each row: the word "Costs", and behind it the picture and the number of one thing or two. They walk with the rows, as the columns of a ranking do.</summary>
        private readonly LongList _word = Column("Costs", 214, 96), _sign = Column("Costs/First", 312, 48), _number = Column("Costs/First/Number", 368, 130), _sign2 = Column("Costs/Second", 506, 48), _number2 = Column("Costs/Second/Number", 562, 130);

        private const int Most = 2;

        private static LongList Column(string name, float x, float wide) => new LongList(name, 1, new Box(x, First + 80, wide, 48), 0, 166);
        private readonly string _title;
        private readonly bool _ends;
        private string? _open;

        public ExchangePage(string title, bool ends) => (_title, _ends) = (title, ends);

        public override string? Title => Desk.Words.Text(_title);
        public override string? LeadsTo => "Missions";

        private ShopPageInfo[] Shops => _shops.At(Desk.Now).Where(s => s.Shop.ClosesAtMs > 0 == _ends && !s.Lines.All(ShopWords.OnlyPlaces) && !s.Lines.Any(l => l.Price.Any(p => p.Item == "crystals"))).ToArray();

        private ShopPageInfo? Open => Shops is { Length: > 0 } shops ? shops.FirstOrDefault(s => s.Shop.Id == _open) ?? shops[0] : null;

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var open = Open;
            if (open == null)
            {
                if (_shops.Loaded) yield return Make.Part("None", "empty-state", "list", 160, First, 760, 460, e => (e.Icon, e.Text2) = ("chest", words.Text(TextIds.None)));
                else
                    for (var i = 0; i < 4; i++) yield return Make.Part("Coming " + i, "list-row", "list", 60, First + 166 * i, 960, 150, e => (e.Text, e.State) = ("", State.Loading));
                yield break;
            }
            var shops = Shops;
            if (shops.Length > 1)
            {
                var wide = 960f / shops.Length;
                for (var i = 0; i < shops.Length; i++)
                {
                    var shop = shops[i];
                    yield return Make.Part(Tab + shop.Shop.Id, "tab", "top", 60 + wide * i, 564, wide - 8, 126, e =>
                    {
                        e.Text = ShopWords.Shop(words, shop.Shop.Id);
                        if (shop == open) e.State = State.Selected;
                    });
                }
            }
            else yield return Make.Part("Name", "name-plate", "top", 208, 590, 664, 76, e => (e.Text, e.Role) = (ShopWords.Shop(words, open.Shop.Id), "section"));
            // What the player has of all that is asked for here.
            var pays = open.Lines.SelectMany(l => l.Price.Select(p => p.Item)).Distinct().ToArray();
            foreach (var e in ShopArt.Line(Desk, "Held", "top", new Box(80, 702, 920, 62), Game.ShopScreens.TextIds.Have, "body", pays.Select(p => new ItemCount { Item = p, Count = Desk.Player.Count(p) }).ToArray(), _ => false)) yield return e;
            yield return Make.Text("Ends", "top", 80, 766, 920, 56, open.Shop.ClosesAtMs == 0 ? null : words.Text(Game.ShopScreens.TextIds.Ends, ("time", Desk.Left(open.Shop.ClosesAtMs))), "label", "center");
            foreach (var e in _list.Parts(open.Lines.Length, Row, Pushed)) yield return e;
            foreach (var (list, fill) in Columns)
                foreach (var e in list.Parts(open.Lines.Length, fill, Pushed)) yield return e;
            if (MenuFrame.LeadPlace(Desk, LeadsTo!) == null && Houses.Under(this, Desk, _ends ? "town_shrine" : "town_alchemist", _list.Bottom(open.Lines.Length), 822) is { } house) yield return house;
        }

        private (LongList List, Func<int, Element> Fill)[] Columns => new (LongList, Func<int, Element>)[]
        {
            (_word, i => new Element { Part = "text", Text = Costs(i, 0) == null ? null : Desk.Words.Text(Game.ShopScreens.TextIds.Costs), Role = "label", Align = "left" }),
            (_sign, i => Sign(Costs(i, 0))), (_number, i => Number(Costs(i, 0))), (_sign2, i => Sign(Costs(i, 1))), (_number2, i => Number(Costs(i, 1))),
        };

        /// <summary>Null: this row has no such price, or more of them than there is room for, and then it says them in words.</summary>
        private ItemCount? Costs(int row, int at) => Open!.Lines[row].Price is var price && price.Length <= Most && at < price.Length ? price[at] : null;

        private static Element Sign(ItemCount? price) => price == null ? new Element { Part = "art", Art = "clear" } : new Element { Part = "art", Art = "icon_" + ShopWords.Icon(price.Item), Tint = ShopArt.Tint(price.Item) };

        private Element Number(ItemCount? price) => new Element { Part = "text", Text = price == null ? null : Written.Number(price.Count, 1_000_000), Role = price != null && Desk.Player.Count(price.Item) < price.Count ? ShopArt.TooLittle : "body", Align = "left" };

        private Element Row(int index)
        {
            var words = Desk.Words;
            var line = Open!.Lines[index];
            var first = line.Gives.Length > 0 ? line.Gives[0].Item : "";
            var e = new Element { Part = "list-row", Means = line.Id + " " + ShopWords.All(words, line.Price), Form = "words", Text2 = line.Price.Length > Most ? words.Text(Game.ShopScreens.TextIds.Pay, ("things", ShopWords.All(words, line.Price))) : "", Text3 = ShopWords.SoldOut(line) ? words.Text(Game.ShopScreens.TextIds.SoldOut) : ShopWords.Stock(words, line) };
            if (line.Gives.Length > 0) e.Text = ShopWords.Amount(words, line.Gives[0]);
            if (line.Gives.Length > 1) e.Text = words.Text(TextIds.AndMore, ("things", e.Text), ("count", line.Gives.Length - 1));
            if (Things.IsUnit(first)) e.Art = Things.Face(first);
            else (e.Art, e.Icon) = (Things.OwnPicture(first), ShopWords.Icon(first));
            if (line.Refused != null) e.Tint = "off"; // it still answers: a tap says why
            return e;
        }

        public override async Task LoadAsync()
        {
            await _shops.LoadAsync(Desk);
            Show();
        }

        public override void Tapped(string id)
        {
            if (id.StartsWith(Tab, StringComparison.Ordinal))
            {
                _open = id.Substring(Tab.Length);
                Desk.ToTop(this);
                Show();
            }
            else if (_list.IndexOf(id) is { } index && Open is { } shop && index < shop.Lines.Length) Desk.Open(new BuyPopUp(_shops, shop, shop.Lines[index]));
        }

        public override void Tick(float milliseconds)
        {
            if (_shops.Closed(Desk.Now)) Show();
            if (_shops.Due(Desk.Now)) Desk.Load(this);
            if (Open == null) return;
            foreach (var e in _list.Walked(Pushed)) Change(e);
            foreach (var (list, _) in Columns)
                foreach (var e in list.Walked(Pushed)) Change(e);
        }
    }
}
