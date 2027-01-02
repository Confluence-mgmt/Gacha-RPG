using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.MenuPages
{
    /// <summary>Which equipment is sold as soon as it drops. A switch turns only when the server says so.</summary>
    public sealed class AutoSellPage : MenuPage
    {
        private GetSellingReply? _selling;

        public override string? Title => Desk.Words.Text(TextIds.AutoSell);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part("About", "panel", "list", 60, 563, 960, 420, e => (e.Text, e.Text2) = (words.Text(TextIds.AutoSell), words.Text(TextIds.AutoSellAbout)));
            for (var i = 0; i < 2; i++)
            {
                var stars = 3 + i;
                var y = 1003 + 176 * i;
                var gold = _selling?.Prices.FirstOrDefault(p => p.Stars == stars)?.Gold;
                yield return Make.Part("Row/" + stars, "panel", "list", 60, y, 960, 160, e => e.State = _selling == null ? State.Loading : State.Normal);
                if (_selling == null) continue;
                yield return Make.Part("Stars/" + stars, "star-row", "list", 92, y + 24, stars * 46, 46, e => e.Count = e.Max = stars);
                yield return Make.Text("Gold/" + stars, "list", 92, y + 82, 640, 54, gold == null ? null : words.Text(TextIds.AutoSellGold, ("gold", Written.Number(gold.Value))), "quiet");
                yield return Make.Part("Sell/" + stars, "switch", "list", 800, y + 40, 180, 80, e => (e.Means, e.On) = (stars.ToString(), IsOn(_selling.Auto, stars)));
            }
        }

        public override async Task LoadAsync()
        {
            _selling = await Desk.Server.Service<ISellingService>().GetSelling();
            Show();
        }

        public override void Tapped(string id)
        {
            if (_selling == null || !id.StartsWith("Sell/", StringComparison.Ordinal)) return;
            var stars = id[id.Length - 1] - '0';
            var now = _selling.Auto;
            var next = new AutoSell { ThreeStars = now.ThreeStars ^ stars == 3, FourStars = now.FourStars ^ stars == 4 };
            if (IsOn(next, stars))
                Desk.Open(new SurePopUp(Desk.Words.Text(TextIds.AutoSell), Desk.Words.Text(TextIds.AutoSellAsk, ("stars", stars)), Desk.Words.Text(TextIds.AutoSellYes), () => Send(next)));
            else Send(next);
        }

        private void Send(AutoSell next) => _ = Desk.ChangeAsync(new ChooseAutoSellRequest { RequestId = Guid.NewGuid(), Auto = next }, (s, r) => s.Service<ISellingService>().ChooseAutoSell(r), now =>
        {
            if (_selling != null) _selling.Auto = now;
            Show();
        });

        private static bool IsOn(AutoSell auto, int stars) => stars == 3 ? auto.ThreeStars : auto.FourStars;
    }
}
