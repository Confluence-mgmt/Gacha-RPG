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
        private ItemCount[]? _missing;
        private int _version;
        private bool _over;

        /// <summary>How high the notes are, and whether a number can be chosen: both only grow while the window stands.</summary>
        private float _about;
        private bool _several;

        private const float MostAbout = 220;
        private const int RefusalRows = 2;

        /// <summary>So many things of a price stand beside each other, or their numbers are cut (T-145: the shrine asks for four). And how high they are with what one has of them.</summary>
        private const int InARow = 2;
        private const float PayRow = 136;

        public BuyPopUp(OpenShops shops, ShopPageInfo shop, ShopLineInfo line) =>
            (_shops, _shop, _mostAtOnce, _closes, _line, _version) = (shops, shop.Shop.Id, shop.MostAtOnce, shop.Shop.ClosesAtMs, line, shops.Version);

        /// <summary>The server has the last word. This only keeps the finger from asking for what it would refuse anyway.</summary>
        private long Most => Math.Max(1, _line.Stock == 0 ? _mostAtOnce : Math.Min(_mostAtOnce, _line.Left));

        /// <summary>As many as the player can pay by what the app knows. More can be chosen: then it says how much is missing.</summary>
        private long Payable => _line.Price.Where(p => p.Count > 0).Select(p => Desk.Player.Count(p.Item) / p.Count).DefaultIfEmpty(Most).Min();

        /// <summary>For all pieces that are chosen. What the server said last counts, until another number is chosen.</summary>
        private ItemCount[] Missing => _missing ?? _line.Price.Select(p => new ItemCount { Item = p.Item, Count = p.Count * _count - Desk.Player.Count(p.Item) }).Where(m => m.Count > 0).ToArray();

        public override string? Target => _count.ToString();

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var gives = _line.Gives;
            var step = Math.Min(92, 276f / Math.Max(1, gives.Length));
            var missing = Missing;
            var notes = Notes(missing);
            var most = Most;
            // The window is as high as what is in it. Room for what would be missing at most, and for a refusal in its place, is there from the beginning, or the buttons would jump under the finger.
            // It never gives back what it has: after a refusal there can be fewer pieces, or only one.
            var atMost = _line.Price.Select(p => new ItemCount { Item = p.Item, Count = p.Count * most - Desk.Player.Count(p.Item) }).Where(m => m.Count > 0).ToArray();
            _about = Math.Max(_about, Math.Min(MostAbout, 12 + 48 * Math.Max(Rows(notes), Math.Max(Rows(Notes(atMost)), Rows(About()) + RefusalRows))));
            _several |= most > 1;
            var about = _about;
            var payRows = Math.Max(1, (_line.Price.Length + InARow - 1) / InARow);
            float list = 144 + step * gives.Length, pieces = list + 8 + about, price = pieces + (_several ? 156 : 8), foot = price + 148 + PayRow * (payRows - 1), high = foot + 130 + 48, top = 1120 - high / 2;
            yield return Make.Part("Box", "pop-up", "middle", 60, top, 960, high, e => e.Text = gives.Length > 0 ? ShopWords.Name(words, gives[0].Item) : null);
            for (var i = 0; i < gives.Length; i++)
            {
                var (row, thing) = (i, gives[i]);
                foreach (var e in ShopArt.Parts("Gives/" + row, "middle", 130, top + 144 + step * row, step - 12, thing.Item)) yield return e;
                yield return Make.Text("Gives/" + row + "/Name", "middle", 130 + step + 12, top + 144 + step * row + (step - 12) / 2 - 30, 740, 60, ShopWords.Amount(words, thing, _count));
            }
            yield return Make.Text("Notes", "middle", 130, top + list + 8, 820, about, string.Join("\n", notes), "quiet", "left", true);

            if (_several)
            {
                yield return Make.Part("Fewer", "icon-button", "middle", 170, top + pieces + 8, 124, 124, e => Dull(e, "minus", _count <= 1));
                yield return Make.Part("Count", "name-plate", "middle", 314, top + pieces + 30, 256, 80, e => (e.Text, e.Role) = (Written.Number(_count), "numberBig"));
                yield return Make.Part("MorePieces", "icon-button", "middle", 590, top + pieces + 8, 124, 124, e => Dull(e, "plus", _count >= most));
                yield return Make.Part("Most", "second-button", "middle", 734, top + pieces + 8, 176, 124, e => (e.Text, e.Tint) = (words.Text(TextIds.Most), most > 1 ? null : "off"));
            }
            var pays = _line.Price.Select(p => new ItemCount { Item = p.Item, Count = p.Count * _count }).ToArray();
            var has = pays.Select(p => new ItemCount { Item = p.Item, Count = Desk.Player.Count(p.Item) }).ToArray();
            for (var row = 0; row < payRows; row++)
            {
                var (more, y) = (row == 0 ? "" : "/More " + row, top + price + PayRow * row);
                ItemCount[] Here(ItemCount[] all) => all.Skip(row * InARow).Take(InARow).ToArray();
                foreach (var e in ShopArt.Line(Desk, "Price" + more, "middle", new Box(130, y, 820, 64), TextIds.Costs, "section", Here(pays), _ => false, isNamed: pays.Length == 1)) yield return e;
                foreach (var e in ShopArt.Line(Desk, "Held" + more, "middle", new Box(130, y + 68, 820, 60), TextIds.Have, "body", Here(has), h => h.Count < pays.First(p => p.Item == h.Item).Count, isNamed: pays.Length == 1)) yield return e;
            }
            yield return Make.Part("Close", "second-button", "middle", 110, top + foot, 410, 130, e => e.Text = words.Text(Menu.TextIds.Close));
            yield return Make.Part("Buy", "main-button", "middle", 560, top + foot, 410, 130, e =>
            {
                e.Text = words.Text(TextIds.Buy);
                if (_line.Refused != null || missing.Length > 0) e.Tint = "off"; // it still answers: a tap says why
            });
        }

        /// <summary>What is known about it, and then the one thing that stops it: what the server says, or how much is missing.</summary>
        private List<string> Notes(ItemCount[] missing)
        {
            var notes = About();
            // That it costs too much says what is missing better, for it says how much.
            if (_line.Refused != null && (_line.Refused != WalletErrorCodes.NotEnough || missing.Length == 0)) notes.Add(ShopWords.Why(Desk.Words, _line.Refused));
            else if (missing.Length > 0) notes.Add(Desk.Words.Text(TextIds.Missing, ("things", ShopWords.All(Desk.Words, missing))));
            return notes;
        }

        private List<string> About()
        {
            var words = Desk.Words;
            var notes = new List<string>();
            if (ShopWords.About(words, _line.Gives) is { } about) notes.Add(about);
            if (ShopWords.Stock(words, _line) is { } stock) notes.Add(stock);
            if (_line.Stock > 0 && _line.NewStockAtMs > 0) notes.Add(words.Text(TextIds.NewIn, ("time", Desk.Left(_line.NewStockAtMs))));
            if (_closes > 0) notes.Add(words.Text(TextIds.Ends, ("time", Desk.Left(_closes))));
            notes.AddRange(_line.Becomes.Select(b => words.Text(TextIds.Becomes, ("unit", ShopWords.Name(words, b.Unit)), ("things", ShopWords.Amount(words, b.Gives)))));
            if (ShopWords.Needs(Desk, _line) is { } needs) notes.Add(needs);
            return notes;
        }

        /// <summary>About so many lines: a long one breaks after some fifty letters.</summary>
        private static int Rows(List<string> notes) => notes.Sum(n => 1 + n.Length / 50);

        private static void Dull(Element e, string icon, bool dull)
        {
            e.Icon = icon;
            if (dull) e.Tint = "off";
        }

        public override void Tapped(string id)
        {
            if (Desk.Busy) return; // it is being paid: what comes of it is said here
            if (id == "Close") Desk.Close(this);
            else if (id == "Fewer") Choose(_count - 1);
            else if (id == "MorePieces") Choose(_count + 1);
            else if (id == "Most") Choose(Math.Min(Most, Payable));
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
                var same = Same(now.Price, _line.Price) && Same(now.Gives, _line.Gives) && Same(now.Becomes, _line.Becomes);
                (_line, _missing) = (now, null);
                if (!same) Desk.Say(ShopsErrorCodes.Changed);
            }
            Choose(_count);
        }

        private static bool Same(ItemCount[] a, ItemCount[] b) => a.Length == b.Length && a.Zip(b, (x, y) => x.Item == y.Item && x.Count == y.Count).All(same => same);

        private static bool Same(BecomesInfo[] a, BecomesInfo[] b) => a.Length == b.Length && a.Zip(b, (x, y) => x.Unit == y.Unit && x.Gives.Item == y.Gives.Item && x.Gives.Count == y.Gives.Count).All(same => same);

        private void Choose(long count)
        {
            count = Math.Min(Most, Math.Max(1, count));
            if (count != _count) _missing = null;
            _count = count;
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
                var mail = reply.Received.Lines.Where(l => l.As == ReceivedAs.UnitInMail || l.As == ReceivedAs.ItemInMail || l.As == ReceivedAs.GoodsInMail).Select(l => new ItemCount { Item = l.Id, Count = l.Count }).ToArray();
                if (mail.Length > 0) Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.Mail), Desk.Words.Text(TextIds.MailAbout, ("things", ShopWords.All(Desk.Words, mail))), Desk.Words.Text(Menu.TextIds.Close)));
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
                (_line, _missing) = (now.Line, now.Missing.Length > 0 ? now.Missing : null);
                Choose(_count);
            }
            if (Desk.Page is { } page) Desk.Load(page);
            return false;
        }
    }
}
