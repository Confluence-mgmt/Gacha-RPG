using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;
using Element = Game.UiKit.Element;
using Stage = Game.Config.Stage;

namespace Game.Quests
{
    /// <summary>Behind the magnifier: what a stage asks for, who waits there, and what it gives, with the chances that the server rolls.</summary>
    public sealed class StagePopUp : MenuPopUp
    {
        private const float Side = 60, Width = 960;

        private readonly string _stage;
        private StageDropsPage? _drops;

        public StagePopUp(string stage) => _stage = stage;

        public override async Task LoadAsync()
        {
            _drops = await Desk.Server.Service<IDropService>().GetStageDrops(new GetStageDropsRequest { StageId = _stage });
            Show();
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var all = new List<Element>
            {
                Make.Part("Panel", "panel", "tall", 28, 492, 1024, 1537),
                Make.Part("Name", "name-plate", "top", 50, 394, 980, 88, e => (e.Text, e.Role) = (Stages.Name(Desk, _stage), "title")),
                Make.Room("Foot", "bottom", 1880),
                Make.Part("Close", "main-button", "bottom", 405, 1893, 270, 112, e => e.Text = words.Text(Menu.TextIds.Close)),
            };
            var stage = Stages.Row(Desk, _stage);
            if (stage == null) return all;
            var y = 512f;
            all.Add(Make.Part("Stars", "star-row", "list", Side + 10, y + 6, 40 * Stages.Stars(stage), 40, e => e.Count = e.Max = Stages.Stars(stage)));
            all.Add(Make.Text("Level", "list", 480, y, 540, 50, words.Text(TextIds.Level, ("level", stage.Level ?? 1)), "label", "right"));
            y += 70;
            if (stage.Story?.Goals.Count > 0) Goals(all, stage.Story, ref y);
            Enemies(all, stage, ref y);
            Drops(all, ref y);
            all.Add(Make.Room("End", "list", y, 40));
            return all;
        }

        public override void Tapped(string id)
        {
            if (id == "Close") Desk.Close(this);
        }

        /// <summary>What the server says he pays, and whether he has. A stage that is not open yet shows what the config says.</summary>
        private void Goals(List<Element> all, StoryPlace story, ref float y)
        {
            var known = Stages.Known(Desk, _stage);
            Section(all, "Goals", TextIds.Goals, ref y);
            foreach (var goal in story.Goals)
            {
                var his = known?.Goals.FirstOrDefault(g => g.Id == goal.Id);
                var done = his?.Done == true;
                all.Add(Make.Part("Goal/" + goal.Id, "list-row", "list", Side, y, Width, 116, e =>
                {
                    (e.Form, e.Icon, e.Text) = ("button", done ? "done" : "open", Asks(goal));
                    var gets = his?.Rewards ?? goal.Gets.Select(g => new ItemCount { Item = g.Id ?? "", Count = g.Count });
                    e.Text2 = done ? Desk.Words.Text(TextIds.GoalDone) : string.Join(", ", gets.Select(g => Thing(g.Item, g.Count)));
                }));
                y += 128;
            }
        }

        private void Enemies(List<Element> all, Stage stage, ref float y)
        {
            Section(all, "Enemies", TextIds.Enemies, ref y);
            for (var i = 0; i < stage.Waves.Count; i++)
            {
                all.Add(Make.Text("Wave/" + i, "list", Side + 10, y + 14, 240, 48, Desk.Words.Text(TextIds.BattleNumber, ("number", i + 1)), "label"));
                var x = 320f;
                foreach (var spawn in stage.Waves[i].Enemies)
                {
                    var tables = Desk.Config.Tables;
                    var enemy = tables.EnemyTable.FindById(spawn.Boss == null ? spawn.Enemy! : tables.BossTable.FindById(spawn.Boss).Enemy);
                    var id = "Wave/" + i + "/" + (int)x;
                    all.Add(Make.Part(id, "element-badge", "list", x, y, 76, 76, e => e.Icon = enemy.Element.ToString().ToLowerInvariant()));
                    if (spawn.Boss != null) all.Add(Make.Text(id + "/Boss", "list", x + 90, y + 14, 160, 48, Desk.Words.Text(TextIds.Boss), "ready"));
                    x += spawn.Boss != null ? 260 : 90;
                }
                y += 92;
            }
        }

        /// <summary>Each table is one roll for each win, so each stands by itself. The numbers are the server's, as he wrote them.</summary>
        private void Drops(List<Element> all, ref float y)
        {
            var words = Desk.Words;
            Section(all, "Drops", TextIds.Drops, ref y);
            if (_drops == null)
            {
                for (var i = 0; i < 3; i++, y += 108)
                    all.Add(Make.Part("Coming " + i, "list-row", "list", Side, y, Width, 96, e => (e.Text, e.State) = ("", State.Loading)));
                return;
            }
            if (_drops.Tables.Length == 0)
            {
                all.Add(Make.Text("None", "list", Side + 10, y, Width - 20, 60, words.Text(TextIds.DropsNone)));
                y += 80;
                return;
            }
            if (_drops.MainAfterClears > 0)
            {
                all.Add(Make.Text("Sure", "list", Side + 10, y, Width - 20, 56,
                    _drops.NextIsSure ? words.Text(TextIds.DropsSure) : words.Text(TextIds.DropsMain, ("after", _drops.MainAfterClears), ("wins", _drops.ClearsWithoutMain)), "quiet", "left", true));
                y += 72;
            }
            for (var i = 0; i < _drops.Tables.Length; i++) Table(all, "Drop/" + i + "/", _drops.Tables[i], ref y);
            if (_drops.Luck.Lines.Length == 0) return;
            Section(all, "Luck", TextIds.DropsLuck, ref y);
            Table(all, "Luck/", _drops.Luck, ref y);
        }

        private void Table(List<Element> all, string id, ShownDrops table, ref float y)
        {
            for (var i = 0; i < table.Lines.Length; i++, y += 108)
            {
                var line = table.Lines[i];
                var nothing = line.Thing.Kind == DropKind.Nothing;
                all.Add(Make.Part(id + i, "list-row", "list", Side, y, Width, 96, e =>
                {
                    (e.Form, e.Icon) = ("button", nothing ? "minus" : Things.Icon(line.Thing.Id));
                    (e.Text, e.Text3) = (nothing ? Desk.Words.Text(TextIds.DropsNothing) : Thing(line.Thing.Id, line.Thing.Count), Desk.Words.Text(TextIds.Percent, ("percent", line.Percent)));
                    if (line.Main) e.Tint = "title";
                }));
            }
            y += 16;
        }

        private void Section(List<Element> all, string id, string text, ref float y)
        {
            all.Add(Make.Text("Section/" + id, "list", Side, y + 12, Width, 52, Desk.Words.Text(text), "section"));
            y += 76;
        }

        private string Thing(string id, long count) => Desk.Words.Text(TextIds.Thing, ("name", Things.Name(Desk.Words, id)), ("count", Written.Number(count)));

        private string Asks(BonusGoal goal) => goal.Count switch
        {
            BonusCount.Falls when goal.Most == 0 => Desk.Words.Text(TextIds.GoalNoFalls),
            BonusCount.Falls => Desk.Words.Text(TextIds.GoalFalls, ("count", goal.Most)),
            BonusCount.TimeMs => Desk.Words.Text(TextIds.GoalTime, ("seconds", goal.Most / 1000)),
            _ => Desk.Words.Text(TextIds.GoalUnits, ("count", goal.Most)),
        };
    }
}
