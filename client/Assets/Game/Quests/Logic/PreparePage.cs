using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;
using Game.Units;

namespace Game.Quests
{
    /// <summary>
    /// Before the fight: the stage, one of the teams, its equipment, what it costs, Battle and the tick for Auto. Teams and equipment
    /// are changed on their own pages, and this one is still there afterwards. Measures: README.md.
    /// </summary>
    public sealed class PreparePage : MenuPage
    {
        private static readonly TeamStrip Strip = TeamStrip.At(520, 846);

        private readonly string _stage;
        private string? _config;
        private bool _free, _story;

        /// <summary>So often the page asks whether there is a story by now: who answers looks through all scenes, and that is too much for each picture.</summary>
        private const float Asks = 250;
        private float _asked = Asks;
        private readonly TeamPower _power = new TeamPower();
        private readonly TeamLife _life = new TeamLife();

        /// <summary>So long a team has to stand there before the server is asked how strong it is, as on the page of the teams: whoever turns through ten of them asks once.</summary>
        private const float Rests = 300;
        private float? _since;

        /// <summary>What waits behind the scene before the fight: the fight itself. First the team, then the story, and its last word leads into the battle (T-267).</summary>
        private Action? _behind;

        public override string? Target => Number.ToString();

        public PreparePage(string stage) => _stage = stage;

        /// <summary>A Hard one has the name of its Normal one here: both words together are longer than the plate. "Hard" stands beside the level.</summary>
        public override string? Title => Stages.Name(Desk, HardOf ?? _stage);

        private string? HardOf => Stages.Row(Desk, _stage)?.Story?.HardOf;
        public override string? Main => Desk.Words.Text(TextIds.Battle);
        public override bool MainReady => _config != null && Team().Length > 0 && Stages.Row(Desk, _stage) is { } stage && Stages.WhyNot(Desk, stage) == null;

        private int Number => NumberOf(Desk);
        private int Most => MostOf(Desk);
        private static int MostOf(MenuDesk desk) => Math.Max(1, desk.Config.Box?.Teams ?? 1);

        /// <summary>The team that goes into the next fight.</summary>
        public static int NumberOf(MenuDesk desk)
        {
            var chosen = QuestPlaces.ChoiceOf(desk).Team;
            if (chosen > 0 && chosen <= MostOf(desk)) return chosen;
            return desk.Player.Box.Teams.Where(t => t.Units.Any(u => u != 0)).Select(t => t.Number).DefaultIfEmpty(1).Min();
        }
        private int Size => Desk.Config.Combat.Battle.UnitsPerParty;

        /// <summary>The server plays the fight with this one, and the app has to have the same.</summary>
        public override async Task LoadAsync()
        {
            if (Desk.PopUp == null) _behind = null; // he came back from elsewhere: no fight begins that he does not ask for now
            _config = await QuestFight.BeforeAsync(Desk);
            Show();
            if (!Desk.Player.Loaded) return;
            try { await _power.AskAsync(Desk, Places(Number)); }
            finally { Show(); }
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var stage = Stages.Row(Desk, _stage);
            var number = Number;
            if (stage != null) yield return Make.Part("Stars", "star-row", "top", 26, 482, 30 * Stages.Stars(stage), 30, e => e.Count = e.Max = Stages.Stars(stage));
            if (stage?.Level is { } level) yield return Make.Text("Level", "top", 38 + 30 * Stages.Stars(stage), 474, 300, 46, HardOf == null ? LevelWords(level) : words.Text(TextIds.Hard, ("stage", LevelWords(level))), "label");
            yield return Make.Part("Look", "icon-button", "top", 700, 370, 124, 124, e => (e.Form, e.Icon) = ("round", "search"));
            if (_story) yield return Make.Part("Story", "icon-button", "top", 850, 370, 124, 124, e => (e.Form, e.Icon) = ("round", "book"));
            var places = Places(number);
            foreach (var e in Strip.Ground(Desk, places, _life)) yield return e;
            // Each team has figures of its own: so the next one comes in and does not only change.
            for (var i = 0; i < Size; i++) yield return Strip.Member(Desk, "Member/" + number + "/" + i, places, "Team", _life);
            yield return Make.Text("Team", "top", 96, Strip.Foot + 6, 280, 50, words.Text(TextIds.Team, ("number", number)), "section");
            if (Most > 1)
            {
                yield return Arrow("Before", "icon_before", 27, 0);
                yield return Arrow("Next", "icon_next", 1000, 956);
                for (var i = 1; i <= Most; i++)
                {
                    var on = i == number;
                    yield return Make.Part("Dot/" + i, "art", "top", 984 - 22 * (Most - i + 1), Strip.Foot + 28, 22, 22, e => (e.Art, e.Tint) = (on ? "orb_on" : "orb", on ? "ready" : "edge"));
                }
            }
            if (MenuPlaces.Find(QuestPlaces.Columns) is { } columns)
                yield return Make.Part("Equipment", "second-button", "top", 390, 976, 297, 290, e =>
                {
                    (e.Form, e.Icon, e.Text) = ("round", "shield", words.Text(TextIds.Equipment));
                    Desk.Sign(e, columns);
                });
            if (MenuPlaces.Find(QuestPlaces.Units) != null)
                yield return Make.Part("Change", "second-button", "top", 20, 1126, 340, 126, e => (e.Icon, e.Text) = ("units", words.Text(TextIds.TeamChange)));
            if (stage != null)
            {
                if (ByItself.IsOffered(Desk)) yield return Make.Part("Keep", "second-button", "top", 720, 1126, 340, 126, e => (e.Icon, e.Text) = ("auto", words.Text(TextIds.KeepGoing)));
                foreach (var e in WhoWaits(stage, places)) yield return e;
            }
            yield return Make.Part("Auto", "tick-box", "over", 826, 1892, 132, 132, e => (e.Text, e.On) = (words.Text(TextIds.Auto), QuestPlaces.ChoiceOf(Desk).Auto));
        }

        /// <summary>
        /// From the buttons of the team down to Battle, as high as the phone has room: the place, who waits there, what he is weak to, and how the team stands against it. The lines stand in the
        /// field and come closer together on a low phone; the picture of a boss gets smaller with it.
        /// </summary>
        private IEnumerable<Element> WhoWaits(Config.Stage stage, UnitInfo?[] team)
        {
            var words = Desk.Words;
            var (chief, last) = (Foes.ChiefOf(Desk, stage), Foes.Last(Desk, stage));
            yield return Make.Room("Foot", "bottom", 1829); // the field ends with the band
            yield return Make.Part("Band/Place", "art", "tall", 20, 1296, 1040, 524, e => (e.Art, e.Form) = (Stages.Picture(Desk, stage), "cover"));
            yield return Make.Part("Band", "art", "tall", 10, 1286, 1060, 544, e => (e.Art, e.Tint, e.Form) = ("edge_metal", "gold", "plate"));
            // Without a chief the first of them stands there for all, and the names say who else waits.
            if ((chief ?? last.FirstOrDefault()) is { } shown && Foes.Face(Desk, stage, shown) is { } face && !Stages.IsGiant(Desk, stage)) // a giant is on his own picture already
                yield return Make.Part("Foe/Face", "art", "field", 600, 1300, 440, 440, e => e.Art = face);
            if (chief != null) yield return Make.Text("Foe", "field", 48, 1345, 660, 66, words.Name(chief.NameId), "section");
            else yield return Make.Text("Foe", "field", 48, 1353, 700, 50, string.Join(", ", last.Select(f => words.Name(f.NameId))), "label");
            foreach (var e in StagePopUp.WeakTo(Desk, Foes.WeakTo(Desk, stage), "field", 48, 1468)) yield return e;
            if (stage.Level is { } level) yield return Make.Text("MadeFor", "field", 48, 1599, 460, 50, team.Any(u => u != null)
                ? words.Text(TextIds.LevelTeam, ("level", level), ("team", (int)Math.Round(team.Where(u => u != null).Average(u => u!.Level)))) : words.Text(TextIds.Level, ("level", level)), "label");
            var strong = _power.Parts(Desk, team).FirstOrDefault()?.Text;
            if (strong != null) yield return Make.Text("Strength", "field", 48, 1711, 420, 50, words.Text(TextIds.Strength, ("power", strong)), "full");
            var cost = Stages.Cost(Desk, stage);
            yield return Make.Text("Cost", "field", 560, 1706, 470, 62, words.Text(TextIds.EnergyCost, ("energy", cost)), "section", "right");
            if (Desk.Player.Loaded && Desk.Player.EnergyAt(Desk.Now).Points < cost) yield return Make.Text("Short", "field", 720, 1590, 310, 56, words.Text(TextIds.EnergyShort), "low", "right");
        }

        private string LevelWords(int level) => Desk.Words.Text(TextIds.StageLevel, ("level", level));

        /// <summary>The free week can end, and the story can come, while the page stands there.</summary>
        public override void Tick(float milliseconds)
        {
            if (_life.Tick(milliseconds))
                foreach (var e in Strip.Living(Desk, _life, "Member/" + Number + "/", Places(Number), "Team")) Change(e);
            QuestFight.TellOfTheOld(Desk, this);
            if (_behind != null && Desk.PopUp == null && !Desk.Busy)
            {
                var begin = _behind;
                _behind = null;
                begin();
            }
            // A scene after another fight may wait for him. The one before this fight comes with Battle.
            QuestPlaces.Scenes?.Invoke(Desk, this, null);
            if (_since != null && (_since += milliseconds) >= Rests)
            {
                _since = null;
                Desk.Load(this);
            }
            if ((_asked += milliseconds) < Asks) return;
            _asked = 0;
            var now = (Stages.IsFree(Desk), QuestPlaces.ReadAgain?.Invoke(Desk, _stage) != null);
            if (now == (_free, _story)) return;
            (_free, _story) = now;
            Show();
        }

        public override void Swiped(string name, int way) => Turn(way);

        public override void Tapped(string id)
        {
            if (id == MenuFrame.Main) Begin();
            else if (id == "Keep") Desk.Open(new ByItselfPopUp(_stage, ByItself.NextOf(Desk, _stage) == null ? null : _stage, KeepGoing));
            else if (id == "Look") Desk.Open(new StagePopUp(_stage));
            else if (id == "Story") QuestPlaces.ReadAgain?.Invoke(Desk, _stage)?.Invoke();
            else if (id == "Before") Turn(-1);
            else if (id == "Next") Turn(1);
            else if (id == "Equipment") Desk.Go(QuestPlaces.Columns, Number);
            else if (id == "Auto")
            {
                QuestPlaces.ChoiceOf(Desk).Auto ^= true;
                Show();
            }
            else if ((id == "Change" || id.StartsWith("Member/", StringComparison.Ordinal)) && MenuPlaces.Find(QuestPlaces.Units) != null) Desk.Go(QuestPlaces.Units, Number);
        }

        private void Begin()
        {
            if (Ready() is { } team && !Tells(Begin)) QuestFight.Start(Desk, _stage, team, QuestPlaces.ChoiceOf(Desk).Auto, _config!, () => _config = null);
        }

        private void KeepGoing(string first, bool next, int most)
        {
            if (Ready() is { } team && !Tells(() => KeepGoing(first, next, most))) ByItself.Begin(Desk, first, team, next, most, _config!, () => _config = null);
        }

        /// <summary>True: there is a scene that he has not seen, and it is open now. Behind it everything is asked once more, and it does not come a second time.</summary>
        private bool Tells(Action then)
        {
            QuestPlaces.Scenes?.Invoke(Desk, this, _stage);
            if (Desk.PopUp == null) return false;
            _behind = then;
            return true;
        }

        /// <summary>Null: no fight can begin now, and the player was told why.</summary>
        private long[]? Ready()
        {
            if (!Desk.Player.Loaded || QuestPlaces.IsShut(Desk, _stage)) return null;
            if (_config == null)
            {
                Desk.Load(this); // the question failed, or the config is another one by now
                return null;
            }
            var team = Team();
            if (team.Length > 0) return QuestPlaces.IsShort(Desk, _stage) ? null : team;
            Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.Team, ("number", Number)), Desk.Words.Text(TextIds.TeamEmpty), Desk.Words.Text(Menu.TextIds.Close)));
            return null;
        }

        private void Turn(int way)
        {
            if (!Desk.Player.Loaded) return;
            QuestPlaces.ChoiceOf(Desk).Team = (Number - 1 + way + Most) % Most + 1;
            _since = 0;
            Show();
        }

        /// <summary>The team as it stands there. Null: the place is free, or the unit is gone.</summary>
        private UnitInfo?[] Places(int number)
        {
            var ids = Desk.Player.Box.Teams.FirstOrDefault(t => t.Number == number)?.Units ?? Array.Empty<long>();
            return Enumerable.Range(0, Size).Select(i => i < ids.Length && ids[i] != 0 ? Desk.Player.Unit(ids[i]) : null).ToArray();
        }

        private long[] Team() => Places(Number).Where(u => u != null).Select(u => u!.Id).ToArray();

        private static Element Arrow(string id, string picture, float x, float hit) => Make.Part(id, "art", "top", x, Strip.Foot, 54, 63, e =>
        {
            (e.Art, e.Tint) = (picture, "ready");
            e.HitNumbers = new[] { hit, Strip.Foot - 14, 124, 124 };
        });
    }
}
