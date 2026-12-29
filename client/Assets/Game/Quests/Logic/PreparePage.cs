using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.Quests
{
    /// <summary>
    /// Before the fight: the stage, one of the teams, its equipment, what it costs, Battle and the tick for Auto. Teams and equipment
    /// are changed on their own pages, and this one is still there afterwards. Measures: README.md.
    /// </summary>
    public sealed class PreparePage : MenuPage
    {
        private const float First = 5, Step = 271;

        private readonly string _stage;
        private string? _config;
        private bool _free, _story;

        public PreparePage(string stage) => _stage = stage;

        public override string? Title => Stages.Name(Desk, _stage);
        public override string? Main => Desk.Words.Text(TextIds.Battle);
        public override bool MainReady => _config != null && Team().Length > 0 && Stages.Row(Desk, _stage) is { } stage && Stages.WhyNot(Desk, stage) == null;

        private int Number
        {
            get
            {
                var chosen = QuestPlaces.ChoiceOf(Desk).Team;
                if (chosen > 0 && chosen <= Most) return chosen;
                return Desk.Player.Box.Teams.Where(t => t.Units.Any(u => u != 0)).Select(t => t.Number).DefaultIfEmpty(1).Min();
            }
        }

        private int Most => Math.Max(1, Desk.Config.Box?.Teams ?? 1);
        private int Size => Desk.Config.Combat.Battle.UnitsPerParty;

        /// <summary>The server plays the fight with this one, and the app has to have the same.</summary>
        public override async Task LoadAsync()
        {
            _config = await QuestFight.BeforeAsync(Desk);
            Show();
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var stage = Stages.Row(Desk, _stage);
            var number = Number;
            if (stage != null) yield return Make.Part("Stars", "star-row", "top", 26, 482, 30 * Stages.Stars(stage), 30, e => e.Count = e.Max = Stages.Stars(stage));
            if (stage?.Level is { } level) yield return Make.Text("Level", "top", 38 + 30 * Stages.Stars(stage), 474, 200, 46, words.Text(TextIds.StageLevel, ("level", level)), "label");
            yield return Make.Part("Look", "icon-button", "top", 700, 370, 124, 124, e => (e.Form, e.Icon) = ("round", "search"));
            if (_story) yield return Make.Part("Story", "icon-button", "top", 850, 370, 124, 124, e => (e.Form, e.Icon) = ("round", "book"));
            var places = Places(number);
            for (var i = 0; i < Size; i++) yield return Member(number, i, places[i]);
            yield return Make.Text("Team", "top", 340, 502, 400, 48, words.Text(TextIds.Team, ("number", number)), "number", "center");
            if (Most > 1)
            {
                yield return Arrow("Before", "icon_before", 27, 0);
                yield return Arrow("Next", "icon_next", 1000, 956);
                for (var i = 1; i <= Most; i++)
                {
                    var on = i == number;
                    yield return Make.Part("Dot/" + i, "art", "top", 1058 - 22 * (Most - i + 1), 1018, 22, 22, e => (e.Art, e.Tint) = (on ? "orb_on" : "orb", on ? "ready" : "edge"));
                }
            }
            if (MenuPlaces.Find(QuestPlaces.Columns) is { } columns)
                yield return Make.Part("Equipment", "second-button", "top", 390, 976, 297, 290, e =>
                {
                    (e.Form, e.Icon, e.Text) = ("round", "shield", words.Text(TextIds.Equipment));
                    Desk.Sign(e, columns);
                });
            if (MenuPlaces.Find(QuestPlaces.Units) != null)
                yield return Make.Part("Change", "second-button", "top", 20, 1080, 340, 126, e => (e.Icon, e.Text) = ("units", words.Text(TextIds.TeamChange)));
            yield return Make.Part("Band", "panel", "bottom", 10, 1545, 1060, 220);
            if (stage != null)
            {
                var cost = Stages.Cost(Desk, stage);
                yield return Make.Text("Cost", "bottom", 560, 1580, 470, 60, words.Text(TextIds.EnergyCost, ("energy", cost)), "section", "right");
                if (ByItself.IsOffered(Desk)) yield return Make.Part("Keep", "second-button", "bottom", 40, 1590, 400, 124, e => (e.Icon, e.Text) = ("auto", words.Text(TextIds.KeepGoing)));
                if (Desk.Player.Loaded && Desk.Player.EnergyAt(Desk.Now).Points < cost) yield return Make.Text("Short", "bottom", 560, 1650, 470, 56, words.Text(TextIds.EnergyShort), "low", "right");
            }
            yield return Make.Part("Auto", "tick-box", "over", 826, 1892, 132, 132, e => (e.Text, e.On) = (words.Text(TextIds.Auto), QuestPlaces.ChoiceOf(Desk).Auto));
        }

        /// <summary>The free week can end, and the story can come, while the page stands there.</summary>
        public override void Tick(float milliseconds)
        {
            QuestFight.TellOfTheOld(Desk, this);
            QuestPlaces.Scenes?.Invoke(Desk, this, _stage);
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
            if (Ready() is { } team) QuestFight.Start(Desk, _stage, team, QuestPlaces.ChoiceOf(Desk).Auto, _config!, () => _config = null);
        }

        private void KeepGoing(string first, bool next, int most)
        {
            if (Ready() is { } team) ByItself.Begin(Desk, first, team, next, most, _config!, () => _config = null);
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
            Show();
        }

        /// <summary>The team as it stands there. Null: the place is free, or the unit is gone.</summary>
        private UnitInfo?[] Places(int number)
        {
            var ids = Desk.Player.Box.Teams.FirstOrDefault(t => t.Number == number)?.Units ?? Array.Empty<long>();
            return Enumerable.Range(0, Size).Select(i => i < ids.Length && ids[i] != 0 ? Desk.Player.Unit(ids[i]) : null).ToArray();
        }

        private long[] Team() => Places(Number).Where(u => u != null).Select(u => u!.Id).ToArray();

        // Each team has cards of its own: so the next one comes in and does not only change.
        private Element Member(int number, int place, UnitInfo? unit) => Make.Part("Member/" + number + "/" + place, unit == null ? "icon-button" : "unit-card", "top", First + Step * place, 556, 257, 362, e =>
        {
            var words = Desk.Words;
            e.Swipe = "Team";
            if (!Desk.Player.Loaded) e.State = State.Loading;
            if (unit == null)
            {
                (e.Icon, e.Text, e.Tint) = ("plus", words.Text(TextIds.Free), "tab");
                return;
            }
            (e.Form, e.Art, e.Icon) = ("team", Things.Figure(unit.Unit), Things.ElementOf(Desk.Config, unit.Unit));
            (e.Text, e.Text2) = (words.Text(TextIds.UnitLevel, ("level", unit.Level)), words.Text(TextIds.UnitLuck, ("luck", unit.Luck)));
            if (place == 0) (e.Flag, e.FlagTint) = (words.Text(TextIds.Leader), "support");
        });

        private static Element Arrow(string id, string picture, float x, float hit) => Make.Part(id, "art", "top", x, 950, 54, 63, e =>
        {
            (e.Art, e.Tint) = (picture, "ready");
            e.HitNumbers = new[] { hit, 920f, 124, 124 };
        });
    }
}
