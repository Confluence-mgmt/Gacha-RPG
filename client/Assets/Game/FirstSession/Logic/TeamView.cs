using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Quests;
using Game.UiKit;
using Game.Units;

namespace Game.FirstSession
{
    /// <summary>
    /// The next battle of the session: its name, the team, Battle. The team is made by itself, once. The battle, its result and what goes wrong with it are those
    /// of the quests (QuestFight), and after it he stands here again.
    /// </summary>
    internal class TeamView : StepView
    {
        private string? _config;
        private bool _teamAsked;

        /// <summary>He has tapped Battle, and the app does not know yet what the server plays with.</summary>
        private bool _wants;

        /// <summary>The one the server names. While he grows he may win the first one again: then it is that one.</summary>
        protected virtual string? Stage => Desk.Player.Progress.Next.Stage;

        protected virtual (string Title, string Line) Says()
        {
            var again = Session.Step == SessionStep.LaterStages;
            var left = again ? Later().Count(s => Stages.Known(Desk, s)?.Won != true) : 0;
            return (Text(TextIds.TeamTitle), Text(left == 1 ? TextIds.TeamLast : TextIds.TeamNext));
        }

        protected override bool HasGo => true;

        private IReadOnlyList<string> Rules(Func<Config.FirstSession, IReadOnlyList<string>> of) => Desk.Config.Story is { } rules ? of(rules.FirstSession) : Array.Empty<string>();
        private IReadOnlyList<string> Later() => Rules(s => s.LaterStages);

        private long[] Team => Desk.Player.Box.Teams.OrderBy(t => t.Number).Select(t => t.Units.Where(u => u != 0 && Desk.Player.Unit(u) != null).ToArray()).FirstOrDefault(t => t.Length > 0) ?? Array.Empty<long>();

        /// <summary>When the next point of energy comes. Null: there is enough. In this session that is a wait and never an offer.</summary>
        private string? Waits()
        {
            if (Stage == null || !(Stages.Row(Desk, Stage) is { } stage)) return null;
            var energy = Desk.Player.EnergyAt(Desk.Now);
            if (energy.Points >= Stages.Cost(Desk, stage)) return null;
            return Text(TextIds.TeamEnergy, ("time", Desk.Left(Desk.Now.ToUnixTimeMilliseconds() + (long)(energy.Next ?? TimeSpan.Zero).TotalMilliseconds)));
        }

        public override IEnumerable<Element> Parts()
        {
            var (title, line) = Says();
            var waits = Waits();
            foreach (var e in Head(title, waits ?? line)) yield return e;
            if (Stage == null) yield break;
            // The three battles of the session, and which of them is won.
            var way = Rules(s => s.FirstStages).Concat(Later()).ToArray();
            yield return Make.Part("Way", "art", "field", 540 - 150 * (way.Length - 1), 447, 300 * (way.Length - 1), 6, e => (e.Art, e.Tint) = ("line", "edge"));
            for (var i = 0; i < way.Length; i++)
            {
                var (won, now) = (Stages.Known(Desk, way[i])?.Won == true, way[i] == Stage);
                var size = now ? 76 : 48;
                yield return Picture("Way/" + (i + 1), won || now ? "orb_on" : "orb", "field", 540 - 150 * (way.Length - 1) + 300 * i, 450, size, size, won ? "heal" : now ? "ready" : "edge");
                if (won) yield return Picture("Way/" + (i + 1) + "/Won", "icon_tick", "field", 540 - 150 * (way.Length - 1) + 300 * i, 450, 44, 44, "sign");
            }
            yield return Make.Part("Stage", "name-plate", "field", 140, 520, 800, 96, e => (e.Text, e.Role, e.Tint) = (Stages.Name(Desk, Stage), "section", "title"));
            var team = Team;
            for (var i = 0; i < 4; i++)
            {
                var unit = i < team.Length ? Desk.Player.Unit(team[i]) : null;
                if (unit == null) continue;
                yield return Make.Part("Member/" + (i + 1), "unit-card", "field", 5 + 271 * i + (4 - team.Length) * 135.5f, 830, 257, 430, e =>
                {
                    (e.Form, e.Art, e.Icon) = ("team", Things.Fighter(unit.Unit), Things.ElementOf(Desk.Config, unit.Unit));
                    (e.Text, e.Text2) = (Name(unit.Unit).Split(' ')[0], Text(Units.TextIds.Level, ("level", unit.Level)));
                });
            }
            foreach (var e in Go(Text(TextIds.TeamGo), waits == null && team.Length > 0, _wants)) yield return e;
        }

        /// <summary>The server plays the fight with a config, and the app has to have the same.</summary>
        public override async Task LoadAsync()
        {
            if (Stage == null) return;
            var version = await Desk.Server.Service<IPlayerService>().GetConfigVersion();
            _config = version.ContentHash;
            if (!Page.IsShown) return;
            var wants = _wants;
            _wants = false;
            Page.Draw();
            if (wants && Desk.PopUp == null) Begin();
        }

        public override void Tick(float milliseconds)
        {
            if (_teamAsked || Team.Length > 0 || Desk.Busy || Desk.PopUp != null || Desk.Player.Units.Count == 0) return;
            _teamAsked = true;
            Save(null);
        }

        private void Save(Action? then)
        {
            var units = AutoTeam.Of(Desk);
            _ = Desk.ChangeAsync(new SaveTeamRequest { RequestId = Guid.NewGuid(), Number = 1, Units = units }, (s, r) => s.Service<IBoxService>().SaveTeam(r), team =>
            {
                Desk.Player.Take(team);
                then?.Invoke();
            });
        }

        public override void Tapped(string id)
        {
            if (id != "Go" || Stage == null) return;
            if (QuestFight.Result?.Invoke(null) is { } result) Desk.Go(result); // he chose Later: this one first, or the win is lost
            else if (Waits() != null || QuestPlaces.IsShut(Desk, Stage)) Page.Draw();
            else if (Team.Length == 0) Save(Begin);
            else Begin();
        }

        private void Begin()
        {
            if (Stage == null || !Page.IsShown) return;
            if (_config == null)
            {
                _wants = true;
                Page.Next(); // the answer is still on its way, the question failed, or the config is another one by now
                return;
            }
            QuestFight.Start(Desk, Stage, Team, QuestPlaces.ChoiceOf(Desk).Auto, _config, () => _config = null);
        }
    }
}
