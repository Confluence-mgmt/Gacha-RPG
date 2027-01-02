using System;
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
            Enemies(all, stage, ref y);
            if (stage.Story?.Goals.Count > 0) Goals(all, stage.Story, ref y);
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
                    (e.Form, e.Icon, e.Text) = ("button", done ? "done" : "open", Stages.Asks(Desk, goal));
                    var gets = his?.Rewards ?? goal.Gets.Select(g => new ItemCount { Item = g.Id ?? "", Count = g.Count });
                    e.Text2 = done ? Desk.Words.Text(TextIds.GoalDone) : string.Join(", ", gets.Select(g => Stages.Thing(Desk, g.Item, g.Count)));
                }));
                y += 128;
            }
        }

        /// <summary>A box for each battle: everybody with his face, his name and how many. The last one shows the chief large, and says what hurts him.</summary>
        private void Enemies(List<Element> all, Stage stage, ref float y)
        {
            Section(all, "Enemies", TextIds.Enemies, ref y);
            for (var i = 0; i < stage.Waves.Count; i++)
            {
                var isLast = i == stage.Waves.Count - 1;
                var chief = isLast ? Foes.ChiefOf(Desk, stage) : null;
                var others = Foes.Of(Desk, stage, i).Where(f => chief == null || f.NameId != chief.NameId).ToArray();
                var weak = isLast ? Foes.WeakTo(Desk, stage) : Array.Empty<Config.Element>();
                var id = "Wave/" + i;
                var line = y + 54;
                var (across, step) = others.Length < 3 ? (2, 462) : (3, 308); // two have room for a long name
                var lines = (others.Length + across - 1) / across;
                var high = (chief != null ? 250 : 60 + (weak.Length > 0 ? 84 : 0)) + 92 * lines;
                all.Add(Make.Part(id, "panel", "list", Side, y, Width, high));
                if (chief != null)
                {
                    // He stands where the stage is: its picture fills the box, dark where the words are.
                    all.Add(Make.Part(id + "/Place", "art", "list", Side + 12, y + 12, Width - 24, 226, e => (e.Art, e.Form) = (Stages.Picture(Desk, stage), "cover")));
                    var words = Side + (Stages.IsGiant(Desk, stage) ? 28 : 226);
                    if (!Stages.IsGiant(Desk, stage)) all.Add(Face(stage, id + "/Face", chief, Side + 24, y + 56, 176)); // a giant is on his own picture already
                    all.Add(Make.Text(id + "/Chief", "list", words, y + 62, 700, 70, Desk.Words.Name(chief.NameId), "section"));
                    if (chief.IsBoss)
                    {
                        all.Add(Make.Part(id + "/Boss/Plate", "art", "list", Side + 756, y + 14, 180, 50, e => (e.Art, e.Tint, e.Form) = ("band_points", "danger", "plate")));
                        all.Add(Make.Text(id + "/Boss", "list", Side + 766, y + 14, 160, 50, Desk.Words.Text(TextIds.Boss), "label", "center"));
                    }
                    if (weak.Length > 0) all.AddRange(WeakTo(Desk, weak, "list", words, y + 150));
                    line = y + 246;
                }
                all.Add(Make.Text(id + "/Battle", "list", Side + 28, y + 12, 400, 46, Desk.Words.Text(TextIds.BattleNumber, ("number", i + 1)), "label"));
                for (var n = 0; n < others.Length; n++)
                {
                    var (foe, x, at) = (others[n], Side + 20 + step * (n % across), line + 92 * (n / across));
                    all.Add(Face(stage, id + "/" + n + "/Face", foe, x, at, 84));
                    all.Add(Make.Text(id + "/" + n + "/Name", "list", x + 90, at + (foe.Count > 1 ? 0 : 18), step - 92, 46, Desk.Words.Name(foe.NameId), "label"));
                    if (foe.Count > 1) all.Add(Make.Text(id + "/" + n + "/Count", "list", x + 90, at + 42, step - 92, 44, Desk.Words.Text(TextIds.FoeCount, ("count", foe.Count)), "quiet"));
                }
                if (chief == null && weak.Length > 0) all.AddRange(WeakTo(Desk, weak, "list", Side + 28, y + high - 84));
                y += high + 12;
            }
        }

        /// <summary>His picture. Who has none yet is the sign of his element, a little smaller.</summary>
        private Element Face(Config.Stage stage, string id, Foe foe, float x, float y, float size) => Foes.Face(Desk, stage, foe) is { } face
            ? Make.Part(id, "art", "list", x, y, size, size, e => e.Art = face)
            : Make.Part(id, "element-badge", "list", x + size * .06f, y + size * .06f, size * .88f, size * .88f, e => e.Icon = foe.Sign);

        /// <summary>"Weak to", and the sign and the name of each element that hurts more.</summary>
        internal static IEnumerable<Element> WeakTo(MenuDesk desk, IReadOnlyList<Config.Element> weak, string at, float x, float y)
        {
            yield return Make.Text("Weak/Word", at, x, y + 6, 140, 56, desk.Words.Text(TextIds.WeakTo), "number");
            for (var i = 0; i < weak.Count; i++)
            {
                var (sign, left) = (Foes.SignOf(weak[i]), x + 146 + 220 * i);
                yield return Make.Part("Weak/" + i, "element-badge", at, left, y, 68, 68, e => e.Icon = sign);
                yield return Make.Text("Weak/" + i + "/Name", at, left + 78, y + 6, 136, 56, desk.Words.Name("element." + sign), "number");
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
                    (e.Form, e.Icon) = ("button", "minus");
                    if (!nothing) Things.Show(Desk.Config, e, line.Thing.Id);
                    (e.Text, e.Text3) = (nothing ? Desk.Words.Text(TextIds.DropsNothing) : Stages.Thing(Desk, line.Thing.Id, line.Thing.Count), Desk.Words.Text(TextIds.Percent, ("percent", line.Percent)));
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
    }
}
