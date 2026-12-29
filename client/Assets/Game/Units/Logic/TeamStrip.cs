using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.Units
{
    /// <summary>
    /// The team as every page shows it that has the four beside each other: one picture from side to side in the color of its leader, the sign of his element in it, and the figures on lit
    /// platforms before it. Every picture is a file of its own that can be drawn anew: pictures.json.
    /// </summary>
    public static class TeamStrip
    {
        /// <summary>From one member of the team to the next, as in the recording, and how high the strip is.</summary>
        public const float First = 5, Step = 271, Wide = 257, High = 560;

        /// <summary>The strip is wider than any phone, so that it goes on beside the page on a tablet.</summary>
        private const float Whole = 1560, Sign = 440;

        /// <summary>From the top of the strip to that of a member. With it the feet stand on the floor of the picture.</summary>
        private const float Down = 34;

        private const int Ascended = 4;

        /// <summary>What lies behind the figures. It stays while the teams change, and only its color becomes another one.</summary>
        public static IEnumerable<Element> Ground(MenuDesk desk, IReadOnlyList<UnitInfo?> team, float y)
        {
            var leader = team.FirstOrDefault(u => u != null);
            var element = leader == null ? null : Things.ElementOf(desk.Config, leader.Unit);
            yield return Make.Part("Strip", "art", "top", (1080 - Whole) / 2, y, Whole, High, e => e.Art = "strip_" + (leader == null || element == "neutral" ? "empty" : leader.Tier >= Ascended ? "ascended" : element));
            if (element != null && element != "neutral") yield return Make.Part("StripSign", "art", "top", (1080 - Sign) / 2, y + 28, Sign, Sign, e => e.Art = "strip_sign_" + element);
        }

        /// <summary>One of the four, or the free place. The last part of its id is the place, from 0.</summary>
        public static Element Member(MenuDesk desk, string id, UnitInfo? unit, bool leads, float y, string? swipe)
        {
            var at = int.Parse(id.Substring(id.LastIndexOf('/') + 1));
            return Make.Part(id, "unit-card", "top", First + Step * at, y + Down, Wide, 440, e =>
            {
                (e.Form, e.Swipe) = ("stand", swipe);
                if (!desk.Player.Loaded) e.State = State.Loading;
                if (unit == null)
                {
                    (e.Icon, e.Text) = ("plus", desk.Words.Text(TextIds.Free));
                    return;
                }
                (e.Art, e.Icon) = (Figure(unit.Unit), Things.ElementOf(desk.Config, unit.Unit));
                (e.Text, e.Text2) = (desk.Words.Text(TextIds.Level, ("level", unit.Level)), desk.Words.Text(TextIds.LuckOf, ("luck", unit.Luck)));
                if (leads) (e.Flag, e.FlagTint) = (desk.Words.Text(TextIds.Leader), "support");
            });
        }

        /// <summary>As he stands in a fight, pixel for pixel. Tamsin has a shadow of her own, and who has no figure yet is nobody's.</summary>
        public static string Figure(string unit) => "stand_" + (unit == "u06" || HeroArt.Painted.Contains(unit) ? unit : HeroArt.Nobody);
    }
}
