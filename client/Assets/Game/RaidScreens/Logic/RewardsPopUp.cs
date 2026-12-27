using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Quests;
using Game.UiKit;

namespace Game.RaidScreens
{
    /// <summary>What a win gives at each level, what only the first ones of a week give, and how much of that is left.</summary>
    public sealed class RewardsPopUp : MenuPopUp
    {
        private const float Side = 48, Width = 984;
        private readonly WeeklyRaidInfo _info;

        public RewardsPopUp(WeeklyRaidInfo info) => _info = info;

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part("Panel", "panel", "tall", 28, 492, 1024, 1537);
            yield return Make.Part("Name", "name-plate", "top", 50, 394, 980, 88, e => (e.Text, e.Role) = (words.Text(TextIds.Rewards), "title"));
            yield return Make.Room("Foot", "bottom", 1880);
            yield return Make.Part("Close", "main-button", "bottom", 405, 1893, 270, 112, e => e.Text = words.Text(Menu.TextIds.Close));
            var y = 520f;
            yield return Row("Wins", "raid", words.Text(TextIds.FullLeft, ("left", _info.FullWinsLeft), ("most", _info.FullWinsPerWeek)), words.Text(TextIds.FullAbout), ref y);
            yield return Row("Crystals", "crystal", words.Text(TextIds.Crystals, ("count", _info.Crystals), ("most", _info.CrystalsPerWeek)), words.Text(TextIds.CrystalsAbout), ref y);
            for (var i = _info.Levels.Length - 1; i >= 0; i--)
            {
                var level = _info.Levels[i];
                yield return Make.Text("Level/" + i, "list", Side, y + 12, Width, 52, words.Text(TextIds.Level, ("level", i + 1)), "section");
                y += 76;
                yield return Row("Always/" + i, "check", words.Text(TextIds.Always), Things(level.Always), ref y);
                var full = Things(level.Full);
                if (level.Crystals > 0) full += ", " + Stages.Thing(Desk, "crystals", level.Crystals);
                yield return Row("Full/" + i, "star", words.Text(TextIds.Full), full, ref y);
                if (level.Frame is { } frame)
                    yield return Row("Frame/" + i, "gift", words.Text(TextIds.Frame, ("frame", words.Name("frame." + frame))), words.Text(_info.Frames.Contains(frame) ? TextIds.FrameHas : TextIds.FrameOpen), ref y);
            }
            yield return Make.Room("End", "list", y, 40);
        }

        public override void Tapped(string id)
        {
            if (id == "Close") Desk.Close(this);
        }

        private string Things(ItemCount[] things) => string.Join(", ", things.Select(t => Stages.Thing(Desk, t.Item, t.Count)));

        private static Element Row(string id, string icon, string text, string text2, ref float y)
        {
            y += 128;
            return Make.Part(id, "list-row", "list", Side, y - 128, Width, 116, e => (e.Form, e.Icon, e.Text, e.Text2) = ("button", icon, text, text2));
        }
    }
}
