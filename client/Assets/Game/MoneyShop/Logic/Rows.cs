using System;
using System.Collections.Generic;
using System.Linq;
using Game.Menu;
using Game.UiKit;

namespace Game.MoneyShop
{
    /// <summary>What a window says about money: short rows, the words at the left, the number at the right.</summary>
    internal sealed class Rows
    {
        public const float High = 56, Wide = 840;
        private const float Line = 14;

        private readonly List<(string Label, string Value, bool Warns)?> _all = new List<(string, string, bool)?>();

        /// <param name="value">Null: nobody can say it, so there is no row.</param>
        /// <param name="warns">In the color of what is missing.</param>
        public void Add(string label, string? value, bool warns = false)
        {
            if (value != null) _all.Add((label, value, warns));
        }

        /// <summary>A thin line between two matters.</summary>
        public void Cut()
        {
            if (_all.Count > 0 && _all[_all.Count - 1] != null) _all.Add(null);
        }

        public bool Any => _all.Count > 0;

        public float Height => Trimmed().Sum(r => r == null ? Line : High);

        public IEnumerable<Element> Parts(MenuDesk desk, string id, float y)
        {
            var i = 0;
            foreach (var row in Trimmed())
            {
                var name = id + "/" + i++;
                if (!(row is { } it))
                {
                    yield return Make.Part(name, "art", "middle", 120, y + Line / 2 - 2, Wide, 4, e => (e.Art, e.Tint) = ("line", "edge"));
                    y += Line;
                    continue;
                }
                var value = PlayerNames.Role(desk.Look, it.Value, 440, "number", "label", "small");
                var wide = Math.Min(460, PlayerNames.Wide(it.Value) * desk.Look.Role(value).Size + 6);
                yield return Make.Text(name, "middle", 120, y, Wide - wide - 10, High - 4, it.Label, PlayerNames.Role(desk.Look, it.Label, Wide - wide - 10, "body", "quiet", "smallQuiet"));
                yield return Make.Text(name + "/Value", "middle", 960 - wide, y, wide, High - 4, it.Value, it.Warns && value == "number" ? "low" : value, "right");
                y += High;
            }
        }

        private IEnumerable<(string Label, string Value, bool Warns)?> Trimmed() => _all.Count > 0 && _all[_all.Count - 1] == null ? _all.Take(_all.Count - 1) : _all;
    }
}
