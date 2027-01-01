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

        /// <summary>False: the server names none, or one of a newer version. Then the page has nothing but a button that asks again.</summary>
        private bool Knows(string? stage) => stage != null && Stages.Row(Desk, stage) != null;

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
            foreach (var e in Head(title, waits)) yield return e;
            if (!Knows(Stage))
            {
                foreach (var e in Go(Text(TextIds.GoOn))) yield return e; // it asks the server again
                yield break;
            }
            // The three battles of the session, and which of them is won.
            var way = Rules(s => s.FirstStages).Concat(Later()).ToArray();
            yield return Make.Part("Next", "panel", "top", 110, 440, 860, 306);
            yield return Make.Text("Next/Line", "top", 140, 456, 800, 52, line, "label", "center");
            yield return Make.Text("Stage", "top", 140, 502, 800, 92, Stages.Name(Desk, Stage!), "title", "center");
            yield return Make.Part("Way", "art", "top", 540 - 150 * (way.Length - 1), 667, 300 * (way.Length - 1), 6, e => (e.Art, e.Tint) = ("line", "edge"));
            for (var i = 0; i < way.Length; i++)
            {
                var (won, now) = (Stages.Known(Desk, way[i])?.Won == true, way[i] == Stage);
                var size = now ? 84 : 64;
                yield return Picture("Way/" + (i + 1), won || now ? "orb_on" : "orb", "top", 540 - 150 * (way.Length - 1) + 300 * i, 670, size, size, won ? "heal" : now ? "ready" : "edge");
                if (won) yield return Picture("Way/" + (i + 1) + "/Won", "icon_tick", "top", 540 - 150 * (way.Length - 1) + 300 * i, 670, 44, 44, "sign");
                else yield return Make.Text("Way/" + (i + 1) + "/Number", "top", 540 - 150 * (way.Length - 1) + 300 * i - 40, 644, 80, 52, Written.Number(i + 1), "number", "center");
            }
            var team = Team;
            // They stand together on the lit stone, all painted, on one line and true to each other.
            yield return Picture("Stone", "portal_floor", "bottom", 540, 1590, 1060, 365);
            var here = team.Take(4).Select(u => Desk.Player.Unit(u)).ToArray();
            var row = Stand.Row(here.Where(u => u != null).Select(u => u!.Unit).ToArray(), 540, 1600, 1040);
            for (int i = 0, at = 0; i < here.Length; i++)
            {
                if (!(here[i] is { } unit)) continue;
                var (x, y, wide, high) = row[at++];
                yield return Make.Part("Member/" + (i + 1), "art", "bottom", x, y, wide, high, e => e.Art = Things.Fighter(unit.Unit));
            }
            for (var i = 0; i < team.Length && i < 4; i++)
            {
                if (!(Desk.Player.Unit(team[i]) is { } unit)) continue;
                var middle = 540 + 256 * (i - (team.Length - 1) / 2f);
                yield return Make.Part("Name/" + (i + 1), "name-plate", "bottom", middle - 122, 1778, 244, 68);
                yield return Make.Part("Element/" + (i + 1), "element-badge", "bottom", middle - 112, 1782, 60, 60, e => e.Icon = Things.ElementOf(Desk.Config, unit.Unit));
                yield return Make.Text("Name/" + (i + 1) + "/Word", "bottom", middle - 50, 1782, 158, 60, Name(unit.Unit).Split(' ')[0], "label", "center");
            }
            // Without a team it is no less ready: the tap makes one first.
            foreach (var e in Go(Text(TextIds.TeamGo), waits == null, _wants)) yield return e;
        }

        /// <summary>The server plays the fight with a config, and the app has to have the same.</summary>
        public override async Task LoadAsync()
        {
            if (Stage == null) return;
            try { _config = (await Desk.Server.Service<IPlayerService>().GetConfigVersion()).ContentHash; }
            catch
            {
                // Nobody asks any more, so the button may not wait any longer: a tap asks again.
                if (_wants && Page.IsShown)
                {
                    _wants = false;
                    Page.Draw();
                }
                throw;
            }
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
            var units = AutoTeam.Of(Desk, Session.Starter); // the one he chose is never the one who stays at home
            _ = Desk.ChangeAsync(new SaveTeamRequest { RequestId = Guid.NewGuid(), Number = 1, Units = units }, (s, r) => s.Service<IBoxService>().SaveTeam(r), team =>
            {
                Desk.Player.Take(team);
                then?.Invoke();
            });
        }

        public override void Tapped(string id)
        {
            if (id != "Go") return;
            if (Stage == null || !Knows(Stage)) Desk.Refresh();
            else if (QuestFight.Result?.Invoke(null) is { } result) Desk.Go(result); // he chose Later: this one first, or the win is lost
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
            // By hand: else there is nothing to do for him in his first three battles. Auto is explained after them (AutoView), and "Again" on the result is by hand too.
            QuestPlaces.ChoiceOf(Desk).Auto = false;
            QuestFight.Start(Desk, Stage, Team, false, _config, () => _config = null);
        }
    }
}
