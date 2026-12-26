using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;
using Grpc.Core;

namespace Game.ShopScreens
{
    /// <summary>
    /// Asks before anything is paid: what comes, what it costs, how many. What was shown goes back to the server with the purchase, so
    /// nobody pays another price than he saw. When something changed it is drawn again and the player taps again, never the app.
    /// </summary>
    public sealed class BuyPopUp : MenuPopUp
    {
        private readonly OpenShops _shops;
        private readonly string _shop;
        private readonly int _mostAtOnce;
        private readonly long _closes;
        private ShopLineInfo _line;
        private long _count = 1;
        private int _version;
        private bool _over;

        public BuyPopUp(OpenShops shops, ShopPageInfo shop, ShopLineInfo line) =>
            (_shops, _shop, _mostAtOnce, _closes, _line, _version) = (shops, shop.Shop.Id, shop.MostAtOnce, shop.Shop.ClosesAtMs, line, shops.Version);

        /// <summary>The server has the last word. This only keeps the finger from asking for what it would refuse anyway.</summary>
        private long Most => Math.Max(1, _line.Stock == 0 ? _mostAtOnce : Math.Min(_mostAtOnce, _line.Left));

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part("Box", "pop-up", "middle", 60, 560, 960, 1120, e => e.Text = _line.Gives.Length > 0 ? ShopWords.Name(words, _line.Gives[0].Item) : null);
            var gives = _line.Gives;
            var step = Math.Min(92, 276f / Math.Max(1, gives.Length));
            for (var i = 0; i < gives.Length; i++)
            {
                var (row, thing) = (i, gives[i]);
                yield return Make.Part("Gives/" + row, "art", "middle", 130, 704 + step * row, step - 12, step - 12, e =>
                {
                    if (Things.IsUnit(thing.Item)) e.Art = Things.Face(thing.Item);
                    else (e.Art, e.Tint) = ("icon_" + ShopWords.Icon(thing.Item), Things.Tint(thing.Item));
                });
                yield return Make.Text("Gives/" + row + "/Name", "middle", 130 + step + 12, 704 + step * row + (step - 12) / 2 - 30, 740, 60, ShopWords.Amount(words, thing, _count));
            }
            var notes = new List<string>();
            if (ShopWords.Stock(words, _line) is { } stock) notes.Add(stock);
            if (_line.Stock > 0 && _line.NewStockAtMs > 0) notes.Add(words.Text(TextIds.NewIn, ("time", Desk.Left(_line.NewStockAtMs))));
            if (_closes > 0) notes.Add(words.Text(TextIds.Ends, ("time", Desk.Left(_closes))));
            notes.AddRange(_line.Becomes.Select(b => words.Text(TextIds.Becomes, ("unit", ShopWords.Name(words, b.Unit)), ("things", ShopWords.Amount(words, b.Gives)))));
            if (_line.Refused != null) notes.Add(ShopWords.Why(words, _line.Refused) + (_line.Missing.Length > 0 ? "\n" + words.Text(TextIds.Missing, ("things", ShopWords.All(words, _line.Missing))) : ""));
            yield return Make.Text("Notes", "middle", 110, 984, 860, 220, string.Join("\n", notes), "quiet", "center", true);

            var most = Most;
            if (most > 1)
            {
                yield return Make.Part("Fewer", "icon-button", "middle", 200, 1212, 124, 124, e => Dull(e, "minus", _count <= 1));
                yield return Make.Part("Count", "name-plate", "middle", 344, 1234, 256, 80, e => (e.Text, e.Role) = (Written.Number(_count), "numberBig"));
                yield return Make.Part("MorePieces", "icon-button", "middle", 620, 1212, 124, 124, e => Dull(e, "plus", _count >= most));
                yield return Make.Part("Most", "second-button", "middle", 764, 1212, 176, 124, e => e.Text = words.Text(TextIds.Most));
            }
            yield return Make.Text("Price", "middle", 110, 1356, 860, 64, words.Text(TextIds.Pay, ("things", ShopWords.All(words, _line.Price, _count))), "section", "center");
            yield return Make.Text("Held", "middle", 110, 1424, 860, 56, words.Text(TextIds.Held, ("things", string.Join(", ", _line.Price.Select(p => Written.Number(Desk.Player.Count(p.Item)) + " " + ShopWords.Name(words, p.Item))))), "quiet", "center");
            yield return Make.Part("Close", "second-button", "middle", 110, 1510, 410, 130, e => e.Text = words.Text(Menu.TextIds.Close));
            yield return Make.Part("Buy", "main-button", "middle", 560, 1510, 410, 130, e =>
            {
                e.Text = words.Text(TextIds.Buy);
                if (_line.Refused != null) e.Tint = "off"; // it still answers: a tap says why
            });
        }

        private static void Dull(Element e, string icon, bool dull)
        {
            e.Icon = icon;
            if (dull) e.Tint = "off";
        }

        public override void Tapped(string id)
        {
            if (id == "Close") Desk.Close(this);
            else if (id == "Fewer") Choose(_count - 1);
            else if (id == "MorePieces") Choose(_count + 1);
            else if (id == "Most") Choose(Most);
            else if (id == "Buy" && _line.Refused != null) Desk.Say(_line.Refused);
            else if (id == "Buy") Buy();
        }

        /// <summary>The page below asks again when something ends or is new, and what the player reads here must be the same.</summary>
        public override void Tick(float milliseconds)
        {
            var ends = !_over && _closes > 0 && Desk.Now.ToUnixTimeMilliseconds() >= _closes;
            if (!ends && _version == _shops.Version) return;
            (_over, _version) = (_over || ends, _shops.Version);
            var now = _shops.Line(_shop, _line.Id, Desk.Now);
            if (now == null) (_line.Refused, _line.Missing) = (_over ? ShopsErrorCodes.Closed : ShopsErrorCodes.LineGone, Array.Empty<ItemCount>());
            else
            {
                var same = Same(now.Price, _line.Price) && Same(now.Gives, _line.Gives);
                _line = now;
                if (!same) Desk.Say(ShopsErrorCodes.Changed);
            }
            Choose(_count);
        }

        private static bool Same(ItemCount[] a, ItemCount[] b) => a.Length == b.Length && a.Zip(b, (x, y) => x.Item == y.Item && x.Count == y.Count).All(same => same);

        private void Choose(long count)
        {
            _count = Math.Min(Most, Math.Max(1, count));
            Show();
        }

        private void Buy()
        {
            var line = _line.Id;
            _ = Desk.ChangeAsync(new BuyRequest { RequestId = Guid.NewGuid(), Shop = _shop, Line = line, Count = (int)_count, Seen = _line.Seen }, (s, r) => s.Service<IShopsService>().Buy(r), reply =>
            {
                Desk.Fly(reply.Received, _line.Gives.Select((_, i) => "Gives/" + i).ToArray());
                _shops.Take(reply.Shop, Desk.Now);
                Desk.Close(this);
                (Desk.Player.Box.UnitPlaces, Desk.Player.Box.ItemPlaces) = (reply.UnitPlaces, reply.ItemPlaces);
                Desk.Player.Take(reply.Received); // draws the page below again too
            }, refusal => Refused(refusal, line));
        }

        /// <summary>The line as it is now comes with the refusal. Always false: the frame says why.</summary>
        private bool Refused(RpcException refusal, string line)
        {
            var now = ShopsRefused.Of(refusal);
            if (now == null) return false;
            _shops.Take(_shop, line, now.Line);
            _version = _shops.Version;
            if (now.Line == null) Desk.Close(this);
            else
            {
                _line = now.Line;
                Choose(_count);
            }
            if (Desk.Page is { } page) Desk.Load(page);
            return false;
        }
    }
}
