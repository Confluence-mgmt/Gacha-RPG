using System;
using System.Collections.Generic;
using Game.Menu;
using Game.UiKit;

namespace Game.SummonScreens
{
    /// <summary>
    /// Before crystals go: what it costs, and what is there of each kind, the free ones and the bought ones apart. Nothing is spent
    /// without the orange button of this box.
    /// </summary>
    public sealed class AskPopUp : MenuPopUp
    {
        private readonly string _title;
        private readonly long _price;
        private readonly Action _go;

        public AskPopUp(string title, long price, Action go) => (_title, _price, _go) = (title, price, go);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var player = Desk.Player;
            // The server takes the free ones first (GetPrivacy, "Spending"). So many bought ones it would need.
            var bought = Math.Max(0, _price - player.CrystalsFree);
            yield return Make.Part("Box", "pop-up", "middle", 60, 760, 960, 800, e => e.Text = _title);
            foreach (var (id, word, count, y) in new[]
            {
                ("FreeCount", TextIds.AskFree, player.CrystalsFree, 910),
                ("PaidCount", TextIds.AskPaid, player.CrystalsPaid, 990),
                ("Price", TextIds.AskPrice, _price, 1090),
            })
            {
                yield return Make.Text(id + "/Word", "middle", 130, y, 440, 64, words.Text(word), id == "Price" ? "section" : "body");
                yield return Make.Part(id, "currency-chip", "middle", 590, y - 4, 350, 72, e => (e.Icon, e.Text) = ("crystal", Written.Number(count)));
            }
            yield return Make.Text("How", "middle", 130, 1190, 820, 130, bought > 0 ? words.Text(TextIds.AskUsesPaid, ("count", Written.Number(bought))) : words.Text(TextIds.AskFreeFirst), "quiet", "center", true);
            yield return Make.Part("Close", "second-button", "middle", 110, 1380, 410, 130, e => e.Text = words.Text(Menu.TextIds.Close));
            yield return Make.Part("Yes", "main-button", "middle", 560, 1380, 410, 130, e => (e.Text, e.Text2, e.Icon) = (_title, Written.Number(_price), "crystal"));
        }

        public override void Tapped(string id)
        {
            if (id != "Close" && id != "Yes") return;
            Desk.Close(this);
            if (id == "Yes") _go();
        }
    }
}
