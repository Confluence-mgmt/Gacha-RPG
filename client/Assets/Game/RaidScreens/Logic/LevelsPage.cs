using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Quests;
using Game.RoomScreens;
using Game.UiKit;

namespace Game.RaidScreens
{
    /// <summary>Which of the five levels, the hardest at the top, and above them what is different about the fight this week.</summary>
    public sealed class LevelsPage : MenuPage
    {
        private const string Level = "Level/";
        private readonly WeekEnd _week = new WeekEnd();
        private WeeklyRaidInfo _info;

        /// <param name="info">What the page before knows, so that something stands here at once.</param>
        public LevelsPage(WeeklyRaidInfo info) => _info = info;

        public override string? Title => Desk.Words.Text(TextIds.Levels);
        public override string? TitleCount => Desk.Words.Text(TextIds.FullWins, ("left", _info.FullWinsLeft), ("most", _info.FullWinsPerWeek));

        /// <summary>Also on the way back from a room: a fight since has taken a full win, and another boss may be there.</summary>
        public override async Task LoadAsync()
        {
            _info = await Desk.Server.Service<IWeeklyRaidService>().GetWeeklyRaid();
            _week.Heard(_info, Desk.Now);
            Show();
        }

        public override void Tick(float milliseconds)
        {
            if (_info.Levels.Length == 0) Desk.Back(); // no raid any more. The page before says so
            else if (_week.IsDue(Desk.Now)) Desk.Load(this);
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var y = 500f;
            if (_info.Boss != "")
            {
                if (_info.Levels.Length > 0) yield return Make.Part("Boss/Picture", "art", "top", -180, 336, 1440, 600, e => (e.Art, e.Form) = (RaidPlaces.Picture(Desk, _info.Levels[0].Raid), "cover")); // cover: it is a ground, and the list begins where it wants
                yield return Make.Text("Boss", "list", 47, y, 800, 84, words.Name("raid." + _info.Boss), "title");
            }
            y += 190; // below his eyes
            yield return Make.Part("Rules", "panel", "list", 20, y, 1040, 104 + 62 * _info.Rules.Length, e => e.Text = words.Text(TextIds.Rules));
            y += 92;
            foreach (var rule in _info.Rules)
            {
                // One that this app has no words for is still a rule: then its name stands there.
                yield return Make.Text("Rule/" + rule, "list", 56, y, 968, 56, words.HasText(TextIds.Rule + rule) ? words.Text(TextIds.Rule + rule) : rule, "label");
                y += 62;
            }
            y += 34;
            for (var i = _info.Levels.Length - 1; i >= 0; i--, y += 276)
            {
                var (level, number) = (_info.Levels[i], i + 1);
                yield return Make.Part(Level + i, "stage-row", "list", 20, y, 1040, 246, e =>
                {
                    var stage = Stages.Row(Desk, RoomPlaces.StageOf(Desk, level.Raid));
                    (e.Form, e.Text, e.Tag, e.Max) = ("no-goals", words.Text(TextIds.Level, ("level", number)), words.Text(TextIds.Title), number);
                    e.Text2 = string.Join(", ", level.Always.Concat(level.Full).Select(g => Stages.Thing(Desk, g.Item, g.Count)));
                    e.Text3 = stage == null ? "" : words.Text(TextIds.Energy, ("energy", Stages.Cost(Desk, stage)));
                    if (number == _info.Levels.Length) e.Tint = "danger";
                    if (stage == null) e.Tint = "off";
                });
            }
            yield return Make.Room("End", "list", y, 180); // the last one clears Back
        }

        public override void Tapped(string id)
        {
            if (!id.StartsWith(Level, StringComparison.Ordinal)) return;
            if (_info.Refused is { } why)
            {
                RaidPlaces.Refuse(Desk, why);
                return;
            }
            var stage = RoomPlaces.StageOf(Desk, _info.Levels[int.Parse(id.Substring(Level.Length))].Raid);
            // A level that this app does not know: the server has a newer game.
            if (Stages.Row(Desk, stage) == null) RaidPlaces.Refuse(Desk, RoomsErrorCodes.WrongVersion);
            else Desk.Go(RoomPlaces.Room, stage);
        }
    }
}
