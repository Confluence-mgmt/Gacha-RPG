using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Config;
using Game.Menu;
using Game.UiKit;
using CombatElement = Game.Config.Element;

namespace Game.MenuPages
{
    /// <summary>
    /// Short answers for somebody new, one box for each question. Every number in it comes out of the config that the fight and the server use, so a
    /// sentence stays true when a number changes. What a sentence says about fingers and rules is held by HelpTests.
    /// </summary>
    public sealed class HelpPage : MenuPage
    {
        /// <summary>From the first question to the last, with the sign of each: "" where the answer has pictures of its own. The words: menu_pages.help.[id].</summary>
        public static readonly (string Id, string Icon)[] Questions =
        {
            ("fight", "blade"), ("elements", ""), ("arts", "up"), ("break", "shield"), ("grow", "book"), ("rooms", "friend"), ("energy", "energy"),
        };

        private const float Top = 563, Between = 20, Head = 112, Under = 28, RowHigh = 104;

        public override string? Title => Desk.Words.Text(TextIds.Help);

        public override Task LoadAsync()
        {
            Show();
            return Task.CompletedTask;
        }

        public override IEnumerable<UiKit.Element> Parts()
        {
            var y = Top;
            foreach (var (id, icon) in Questions)
            {
                var about = Words(Desk.Words, Desk.Config, id);
                var beats = id == "elements" ? Desk.Config.Combat.Elements.Beats : Array.Empty<ElementPair>(); // as the fight has them
                var words = WordRoom.High(about, 896, Desk.Look.Role("body").Size);
                var high = Head + RowHigh * beats.Count + words + Under;
                yield return Make.Part("Help/" + id, "panel", "list", 60, y, 960, high, e => e.Text = Desk.Words.Text(TextIds.HelpTitle + id));
                if (icon != "") yield return Make.Part("Sign/" + id, "art", "list", 932, y + 24, 60, 60, e => (e.Art, e.Tint) = ("icon_" + icon, "sign"));
                for (var i = 0; i < beats.Count; i++)
                    foreach (var part in Row(beats[i], y + Head + RowHigh * i)) yield return part;
                yield return Make.Text("Words/" + id, "list", 92, y + Head + RowHigh * beats.Count, 896, words, about, "body", "left", true);
                y += high + Between;
            }
        }

        /// <summary>The badge and the name of one element, a word, and those of the other.</summary>
        private IEnumerable<UiKit.Element> Row(ElementPair beats, float y)
        {
            var row = "Beats/" + Id(beats.Attacker);
            yield return Make.Part(row + "/A", "element-badge", "list", 100, y + 8, 80, 80, e => e.Icon = Id(beats.Attacker));
            yield return Make.Text(row + "/NameA", "list", 196, y + 18, 180, 60, Desk.Words.Name("element." + Id(beats.Attacker)), "number");
            yield return Make.Text(row + "/Word", "list", 384, y + 18, 290, 60, Desk.Words.Text(TextIds.HelpBeats), "quiet", "center");
            yield return Make.Part(row + "/B", "element-badge", "list", 690, y + 8, 80, 80, e => e.Icon = Id(beats.Target));
            yield return Make.Text(row + "/NameB", "list", 786, y + 18, 180, 60, Desk.Words.Name("element." + Id(beats.Target)), "number");
        }

        private static string Id(CombatElement element) => element.ToString().ToLowerInvariant();

        /// <summary>The answer to one question, with the numbers of this config.</summary>
        public static string Words(Strings.StringTable words, GameConfig config, string id)
        {
            const int Whole = 10_000;
            var (combat, bosses, growth) = (config.Combat, config.Bosses, config.Growth!);
            var rooms = config.Story!.Unlocks.Single(u => u.Feature == UnlockFeature.Coop).Stage!;
            return words.Text(TextIds.Help + "." + id, id switch
            {
                "elements" => new (string, object?)[] { ("more", (combat.Elements.AdvantageBp - Whole) / 100), ("less", (Whole - combat.Elements.DisadvantageBp) / 100) },
                "break" => new (string, object?)[] { ("seconds", bosses.BrokenMs / 1000), ("more", (combat.Damage.BrokenBp - Whole) / 100), ("orbs", bosses.OrbsToCast) },
                "grow" => new (string, object?)[] { ("more", (growth.Xp.SameElementBp - Whole) / 100), ("stone", words.Name("item." + growth.BreakStone)) },
                "rooms" => new (string, object?)[] { ("units", combat.Battle.UnitsPerParty), ("stage", words.Name("stage." + rooms)) },
                "energy" => new (string, object?)[] { ("minutes", config.Energy.RegenMs / 60_000), ("days", config.Energy.FreeStoryDays) },
                _ => Array.Empty<(string, object?)>(),
            });
        }
    }
}
