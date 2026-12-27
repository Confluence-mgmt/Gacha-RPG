using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleOverlay;
using Game.Menu;
using Game.UiKit;

namespace Game.Results
{
    /// <summary>What each unit did, on four tabs, the best first. The sums are those that the overlay of the fight counted.</summary>
    public sealed class DetailsPopUp : MenuPopUp
    {
        public const float RunMs = 900;

        private static readonly (Count What, string Text)[] Tabs =
        {
            (Count.Dealt, TextIds.Dealt), (Count.Taken, TextIds.Taken), (Count.Healed, TextIds.Healed), (Count.Break, TextIds.Break),
        };

        private readonly FightResult _fight;
        private Count _shown;
        private float _ran;

        public DetailsPopUp(FightResult fight) => _fight = fight;

        public override IEnumerable<Element> Parts()
        {
            yield return Make.Part("Panel", "panel", "top", 36, 390, 1010, 1316);
            for (var i = 0; i < Tabs.Length; i++)
            {
                var (what, text) = Tabs[i];
                yield return Make.Part("Tab/" + what, "tab", "top", 104 + 224 * i, 460, 200, 108, e => (e.Text, e.State) = (Desk.Words.Text(text), what == _shown ? State.Selected : State.Normal));
            }
            // Its own picture as the ground of the rows, because it takes the tap that ends the running up.
            yield return Make.Part("Rows", "art", "top", 74, 594, 934, 916, e => (e.Art, e.Tint, e.HitNumbers) = ("ground", "well", new[] { 74f, 594, 934, 916 }));
            var left = 1 - Math.Min(1, _ran / RunMs);
            var share = 1 - left * left * left;
            var units = _fight.Units.OrderByDescending(u => u.Sums[(int)_shown]).ToArray();
            var most = units.Select(u => u.Sums[(int)_shown]).DefaultIfEmpty(0).First();
            for (var i = 0; i < units.Length; i++)
            {
                var (unit, y, id) = (units[i], 622 + 220 * i, "Unit " + (i + 1));
                var sum = unit.Sums[(int)_shown];
                yield return Make.Part(id + "/Face", "art", "top", 130, y, 168, 168, e => e.Art = Things.Face(unit.Unit));
                yield return Make.Part(id + "/Element", "element-badge", "top", 122, y - 8, 56, 56, e => e.Icon = Things.ElementOf(Desk.Config, unit.Unit));
                yield return Make.Text(id + "/Name", "top", 322, y - 4, 550, 58, Things.Name(Desk.Words, unit.Unit));
                yield return Make.Text(id, "top", 322, y + 58, 550, 56, Written.Number(left > 0 ? (long)(sum * (double)share) : sum), "number");
                yield return Make.Part(id + "/Bar", "progress-bar", "top", 322, y + 124, 622, 40, e => (e.Value, e.Tint) = (most == 0 ? 0 : (float)((double)sum / most) * share, "progress"));
                if (i == 0) yield return Make.Part("Best", "art", "top", 884, y + 24, 68, 68, e => (e.Art, e.Tint) = ("icon_star", most > 0 ? "star" : "shade"));
            }
            yield return Make.Part(MenuFrame.Close, "second-button", "top", 376, 1548, 330, 104, e => e.Text = Desk.Words.Text(Menu.TextIds.Close));
        }

        public override void Tick(float milliseconds)
        {
            if (_ran >= RunMs) return;
            _ran += milliseconds;
            Show();
        }

        public override void Tapped(string id)
        {
            if (id == MenuFrame.Close) Desk.Close(this);
            else if (id == "Rows")
            {
                _ran = RunMs;
                Show();
            }
            else if (id.StartsWith("Tab/", StringComparison.Ordinal) && Enum.TryParse<Count>(id.Substring(4), out var what) && what != _shown)
            {
                (_shown, _ran) = (what, 0);
                Show();
            }
        }
    }
}
