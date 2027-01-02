using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.ShopScreens
{
    /// <summary>More room in the box, for units and for equipment, from the shop that sells it.</summary>
    internal sealed class RoomPopUp : MenuPopUp
    {
        private const string Row = "Room/";
        private readonly OpenShops _shops;

        public RoomPopUp(OpenShops shops) => _shops = shops;

        private IEnumerable<(ShopPageInfo Shop, ShopLineInfo Line)> Offers => _shops.At(Desk.Now).SelectMany(s => s.Lines.Where(ShopWords.OnlyPlaces).Select(l => (s, l)));

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part("Box", "pop-up", "middle", 60, 640, 960, 960, e => e.Text = words.Text(TextIds.MoreRoom));
            var y = 800f;
            foreach (var (_, line) in Offers.Take(3))
            {
                var units = line.Gives[0].Item == ShopsItems.UnitPlaces;
                yield return Make.Part(Row + line.Id, "list-row", "middle", 100, y, 880, 184, e =>
                {
                    e.Means = line.Id + " " + ShopWords.All(words, line.Price);
                    (e.Icon, e.Text, e.Text2) = (ShopWords.Icon(line.Gives[0].Item), ShopWords.All(words, line.Gives), "");
                    if (line.Refused != null) e.Tint = "off";
                });
                foreach (var e in ShopArt.Line(Desk, Row + line.Id + "/Costs", "middle", new Box(288, y + 98, 270, 54), TextIds.Costs, "body", line.Price, p => Desk.Player.Count(p.Item) < p.Count, 96, false)) yield return e;
                yield return Make.Text(Row + line.Id + "/Now", "middle", 560, y + 100, 330, 54, words.Text(TextIds.Room, ("count", Written.Number(units ? Desk.Player.Box.UnitPlaces : Desk.Player.Box.ItemPlaces))), "label", "right");
                y += 200;
            }
            yield return Make.Part("Close", "second-button", "middle", 330, 1430, 420, 130, e => e.Text = words.Text(Menu.TextIds.Close));
        }

        public override void Tapped(string id)
        {
            if (id == "Close") Desk.Close(this);
            else if (Offers.FirstOrDefault(o => Row + o.Line.Id == id) is { Line: { } line } offer) Desk.Open(new BuyPopUp(_shops, offer.Shop, line));
        }
    }
}
