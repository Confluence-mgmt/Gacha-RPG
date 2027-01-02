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
                    (e.Means, e.Form, e.Text, e.Tag, e.Max) = (level.Raid, "no-goals", words.Text(TextIds.Level, ("level", number)), "", number);
                    e.Text3 = stage == null || Stages.Cost(Desk, stage) > Desk.Player.EnergyAt(Desk.Now).Points ? "" : words.Text(TextIds.Energy, ("energy", Stages.Cost(Desk, stage)));
                    if (number == _info.Levels.Length) (e.Tint, e.Flag, e.FlagTint) = ("danger", words.Text(TextIds.Hardest), "danger");
                    if (stage == null) e.Tint = "off";
                });
                // What a win gives, each with its sign and how many, and at the right the way in: the whole row leads there too.
                var things = level.Always.Concat(level.Full).ToArray();
                for (var k = 0; k < Math.Min(4, things.Length); k++)
                {
                    var thing = things[k];
                    yield return Make.Part(Level + i + "/Gives/" + k, "art", "list", 48 + 176 * k, y + 156, 68, 68, e => (e.Art, e.Tint) = Things.Picture(thing.Item));
                    yield return Make.Text(Level + i + "/Count/" + k, "list", 122 + 176 * k, y + 164, 104, 52, Written.Number(thing.Count), "number");
                }
                var row = Stages.Row(Desk, RoomPlaces.StageOf(Desk, level.Raid));
                var dear = row != null && Stages.Cost(Desk, row) > Desk.Player.EnergyAt(Desk.Now).Points;
                yield return Make.Part("Go/" + i, "icon-button", "list", 912, y + 22, 126, 124, e =>
                {
                    (e.Means, e.Icon, e.Text, e.Tint) = (level.Raid, "blade", words.Text(TextIds.Go), row == null || dear ? "off" : number == _info.Levels.Length ? "danger" : "support");
                });
                if (dear) yield return Make.Text(Level + i + "/Dear", "list", 650, y + 168, 386, 48, words.Text(TextIds.Dear, ("energy", Desk.Player.EnergyAt(Desk.Now).Points), ("cost", Stages.Cost(Desk, row!))), "low", "right");
            }
            // Whoever has too little for the easiest one is not at an end: to join somebody costs nothing.
            if (_info.Levels.Select(l => Stages.Row(Desk, RoomPlaces.StageOf(Desk, l.Raid))).Any(s => s != null && Stages.Cost(Desk, s) > Desk.Player.EnergyAt(Desk.Now).Points))
                yield return Make.Part("Join", "second-button", "over", 553, 1878, 482, 149, e => (e.Icon, e.Text, e.Text2) = ("friend", words.Text(TextIds.Join), words.Text(TextIds.JoinAbout)));
            yield return Make.Room("End", "list", y, 180); // the last one clears Back
        }

        public override void Tapped(string id)
        {
            if (id == "Join" && _info.Refused == null)
            {
                Desk.Go(RoomPlaces.Join);
                return;
            }
            if (id == "Join") id = Level + "0"; // the same no as for a level
            if (!id.StartsWith(Level, StringComparison.Ordinal) && !id.StartsWith("Go/", StringComparison.Ordinal)) return;
            if (_info.Refused is { } why)
            {
                RaidPlaces.Refuse(Desk, why);
                return;
            }
            var stage = RoomPlaces.StageOf(Desk, _info.Levels[int.Parse(id.Substring(id.IndexOf('/') + 1))].Raid);
            // A level that this app does not know: the server has a newer game.
            if (Stages.Row(Desk, stage) == null) RaidPlaces.Refuse(Desk, RoomsErrorCodes.WrongVersion);
            else Desk.Go(RoomPlaces.Room, stage);
        }
    }
}
