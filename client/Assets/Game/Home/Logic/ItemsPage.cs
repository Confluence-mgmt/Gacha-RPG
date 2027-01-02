using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.Home
{
    /// <summary>Everything that is counted, on four tabs. Gold and crystals stand in the top bar, equipment has a tab of its own at the foot.</summary>
    public sealed class ItemsPage : MenuPage
    {
        private const string TabPrefix = "Kinds/", Row = "Item/", Use = "Use/", Refill = "refill";

        /// <summary>The first part of their ids. The last tab has whatever is on no other one, so nothing is ever missing.</summary>
        private static readonly (string Tab, string[] Kinds)[] Tabs =
        {
            ("growth", new[] { "xp", "boost", "break" }),
            ("waking", new[] { "small", "medium", "large", "soul", "giant", "raid" }),
            ("smith", new[] { "enhance", "stone" }),
            ("special", Array.Empty<string>()),
        };

        /// <summary>Where a thing is used, by the first part of its id: its row has a button that leads there. What is in no line has no use yet, and its words say so.</summary>
        public static readonly IReadOnlyDictionary<string, string> UsedAt = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["xp"] = "Units_enhance",
            ["boost"] = "Units_enhance",
            ["break"] = "Units_break",
            ["soul"] = "Units_evolve",
            ["giant"] = "Units_evolve",
            ["enhance"] = "Equip_enhance",
            ["stone"] = "Equip_break",
            ["arena"] = "Shop",
            ["guild"] = "Shop",
            ["dupe"] = "Shop",
            ["small"] = "Shop",
            ["medium"] = "Shop",
            ["large"] = "Shop",
            ["raid"] = "Shop",
        };

        /// <summary>What is paid in one shop only: its button leads to that one, which then stands first.</summary>
        private static readonly IReadOnlyDictionary<string, string> Shops = new Dictionary<string, string>(StringComparer.Ordinal) { ["arena"] = "sh_arena", ["guild"] = "sh_guild", ["dupe"] = "sh_tokens", ["small"] = "sh_shrine", ["medium"] = "sh_shrine", ["large"] = "sh_shrine", ["raid"] = "sh_weekly_raid" };

        /// <summary>Where this thing is used, and for a coin in which shop. Null: nowhere yet.</summary>
        public static (string Place, string? Shop)? UseOf(Game.Config.GameConfig config, string id)
        {
            if (Things.EventOf(config, id) is { } coin) return ("Shop", coin.Shop);
            var kind = id.Split('_')[0];
            return UsedAt.TryGetValue(kind, out var place) ? (place, Shops.TryGetValue(kind, out var shop) ? shop : null) : ((string, string?)?)null;
        }

        private string _tab = Tabs[0].Tab;

        public override string? Title => Desk.Words.Text(TextIds.Items);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            for (var i = 0; i < Tabs.Length; i++)
            {
                var tab = Tabs[i].Tab;
                yield return Make.Part(TabPrefix + tab, "tab", "top", 40 + 256 * i, 564, 234, 110, e =>
                {
                    e.Text = words.Text(TextIds.Items + "." + tab);
                    if (tab == _tab) e.State = State.Selected;
                });
            }
            yield return Make.Room("Head", "top", 700);
            if (!Desk.Player.Loaded)
            {
                for (var i = 0; i < 4; i++) yield return Make.Part("Coming " + i, "list-row", "list", 52, 754 + 256 * i, 958, 240, e => (e.Text, e.State) = ("", State.Loading));
                yield break;
            }
            var y = 754f;
            var energy = Desk.Player.Daily.Energy;
            if (_tab == Tabs[0].Tab && energy.RefillPrice.Length > 0)
            {
                foreach (var e in Thing(Refill, y, "energy", words.Text(TextIds.Refill), words.Text(TextIds.RefillAbout, ("points", energy.RefillPoints), ("price", Price(energy)), ("left", energy.RefillsLeft)), null, 480)) yield return e;
                yield return Make.Part(Use + Refill, "second-button", "list", 780, y + 96, 210, 124, e =>
                {
                    e.Text = words.Text(TextIds.Use);
                    if (energy.RefillsLeft == 0) (e.Tint, e.State) = ("off", State.Disabled);
                });
                y += 256;
            }
            foreach (var (id, count) in Desk.Player.Goods.Where(g => TabOf(g.Key) == _tab).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => (g.Key, g.Value)))
            {
                var place = UseOf(Desk.Config, id) is { } use ? MenuPlaces.FindThere(use.Place) : null;
                foreach (var e in Thing(id, y, Things.Icon(id), Things.Name(words, id), Things.About(words, Desk.Config, id) ?? words.Text(TextIds.About), words.Text(TextIds.Held, ("count", Written.Number(count))), place == null ? 690 : 480)) yield return e;
                if (place != null)
                    yield return Make.Part(Use + id, "second-button", "list", 780, y + 96, 210, 124, e =>
                    {
                        e.Text = words.Text(TextIds.Use);
                        Desk.Sign(e, place); // not open yet: it is dull, and a tap says why
                        (e.Mark, e.Flag) = (null, null);
                    });
                y += 256;
            }
            if (y == 754f) yield return Make.Text("None", "list", 80, 860, 920, 60, words.Text(TextIds.ItemsNone), "body", "center");
        }

        public override void Tapped(string id)
        {
            if (id.StartsWith(TabPrefix, StringComparison.Ordinal))
            {
                if (_tab == id.Substring(TabPrefix.Length)) return;
                _tab = id.Substring(TabPrefix.Length);
                Desk.ToTop(this);
                Show();
            }
            else if (id == Use + Refill) AskForEnergy();
            else if (id.StartsWith(Use, StringComparison.Ordinal) && UseOf(Desk.Config, id.Substring(Use.Length)) is { } use) Desk.Go(use.Place, use.Shop);
        }

        /// <summary>Name and count in one line, below them what it is for, in as many lines as it needs.</summary>
        private static IEnumerable<Element> Thing(string id, float y, string icon, string name, string about, string? held, float wide)
        {
            yield return Make.Part(Row + id, "list-row", "list", 52, y, 958, 240, e => (e.Form, e.Icon, e.Text3) = ("button", icon, held));
            yield return Make.Text("Name/" + id, "list", 296, y + 12, 440, 54, name);
            yield return Make.Text("About/" + id, "list", 296, y + 76, wide, 150, about, "quiet", "left", true);
        }

        /// <summary>It costs crystals, so one tap is not enough. The offer goes back as it was shown: another price is refused.</summary>
        private void AskForEnergy()
        {
            var energy = Desk.Player.Daily.Energy;
            Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.Refill), Desk.Words.Text(TextIds.RefillAsk, ("price", Price(energy)), ("points", energy.RefillPoints)),
                Desk.Words.Text(Menu.TextIds.Close), Desk.Words.Text(TextIds.Use), () =>
                    _ = Desk.ChangeAsync(new BuyEnergyRequest { RequestId = Guid.NewGuid(), Offer = energy.Offer }, (s, r) => s.Service<IDailyService>().BuyEnergy(r), Desk.Player.Take)));
        }

        private string Price(EnergyInfo energy) => string.Join(", ", energy.RefillPrice.Select(p => Written.Number(p.Count) + " " + Things.Name(Desk.Words, p.Item)));

        private static string TabOf(string id)
        {
            if (id == PlayerStore.Gold) return "";
            var kind = id.Split('_')[0];
            foreach (var (tab, kinds) in Tabs)
                if (Array.IndexOf(kinds, kind) >= 0) return tab;
            return Tabs[Tabs.Length - 1].Tab;
        }
    }
}
