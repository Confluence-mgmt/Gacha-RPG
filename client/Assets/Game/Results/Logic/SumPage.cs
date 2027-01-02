using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.App;
using Game.Menu;
using Game.Quests;
using Game.UiKit;

namespace Game.Results
{
    /// <summary>After fights that followed by themselves: why they ended, and everything that came in, together.</summary>
    public sealed class SumPage : AfterPage
    {
        /// <summary>So long the numbers run up.</summary>
        public const float RunMs = 1200;

        private readonly ByItselfRun _run;
        private readonly FightResult? _last;
        private readonly KeyValuePair<string, long>[] _things;
        private float _ran;

        /// <param name="last">The end of the last fight, for its details. Null: it has none here, as after the app was closed.</param>
        public SumPage(ByItselfRun run, FightResult? last = null)
        {
            (_run, _last) = (run, last);
            // What is rare first: crystals, then units and equipment.
            _things = run.Things.Where(t => t.Key != PlayerStore.Gold).OrderBy(t => t.Key == "crystals" ? 0 : Things.IsUnit(t.Key) ? 1 : t.Key.StartsWith("eq_", System.StringComparison.Ordinal) ? 2 : 3).ToArray();
        }

        internal override bool Over => ByItself.Now != _run;

        private protected override void Seen()
        {
            if (_last != null) AfterTheFight.Keeper.Forget(_last);
            ByItself.Forget(_run);
        }

        public override Task LoadAsync() => LoadConfigAsync();

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Place(false);
            yield return Make.Part("Head", "name-plate", "top", 284, 400, 512, 84, e => (e.Text, e.Role, e.Tint) = (words.Text(TextIds.SumTitle), "title", "title"));
            var lines = Lines().ToArray();
            var list = 818 + 68 * lines.Length;
            yield return Make.Part("Page", "panel", "top", 40, 500, 1000, list - 500 + 78 + HighOf(_things.Length));
            foreach (var e in Why(_run, "top", 512, 104)) yield return e;
            var team = _run.Team.Select(Desk.Player.Unit).Where(u => u != null).ToArray();
            for (var i = 0; i < team.Length; i++)
            {
                var unit = team[i]!;
                yield return Make.Part("Member/" + i, "unit-card", "top", 540 - 105 * team.Length + 210 * i + 21, 624, 168, 168, e =>
                    (e.Means, e.Form, e.Art, e.Icon, e.Text) = (unit.Id.ToString(), "list", Things.Face(unit.Unit), Things.ElementOf(Desk.Config, unit.Unit), words.Text(Quests.TextIds.UnitLevel, ("level", unit.Level))));
            }
            for (var i = 0; i < lines.Length; i++)
                foreach (var e in Line(lines[i].Id, 812 + 68 * i, lines[i].Text, lines[i].Number)) yield return e;
            yield return Make.Text("Things", "top", 90, list, 900, 64, words.Text(TextIds.SumThings), "section", "center");
            if (_things.Length == 0) yield return Make.Text("Things/None", "top", 90, list + 84, 900, 60, words.Text(TextIds.SumNothing), "quiet", "center");
            foreach (var e in Landed("Thing", list + 70, _things, _ran)) yield return e;
            if (_run.InMail) yield return Make.Text("Notes", "bottom", 60, 2056, 960, 44, words.Text(TextIds.InMail), "label", "center");
            if (_run.Won > 0 && Desk.Player.Loaded && ByItself.IsOffered(Desk)) yield return Make.Part("Keep", "second-button", "bottom", 40, 2103, 250, 104, e => e.Text = words.Text(Quests.TextIds.KeepGoing));
            yield return Make.Part("Ok", "main-button", "bottom", 320, 2103, 440, 104, e => e.Text = words.Text(TextIds.Ok));
            if (_last != null) yield return Make.Part("Details", "second-button", "bottom", 790, 2103, 250, 104, e => e.Text = words.Text(TextIds.Details));
        }

        public override void Tick(float milliseconds)
        {
            if (_ran >= RunMs) return;
            _ran += milliseconds;
            Cues.Say(Cue.Count);
            Show();
        }

        public override void Tapped(string id)
        {
            if (id == "Ok") Leave();
            else if (id == "Details") Desk.Open(new DetailsPopUp(_last!));
            else if (id == "Keep") AskToKeepGoing(_run.Stage, _run.Team);
        }

        private IEnumerable<(string Id, string Text, string Number)> Lines()
        {
            var share = System.Math.Min(1, _ran / RunMs);
            yield return ("Won", TextIds.SumWon, _run.Won == _run.Fights ? Written.Number(_run.Won) : Desk.Words.Text(TextIds.SumOf, ("won", _run.Won), ("count", _run.Fights)));
            yield return ("Energy", TextIds.SumEnergy, Written.Number(_run.Energy));
            yield return ("Gold", TextIds.Gold, Up(_run.Count(PlayerStore.Gold), share));
            if (_run.Sold > 0) yield return ("Sold", TextIds.SumSold, Up(_run.SoldGold, share));
            yield return ("Xp", TextIds.Xp, Up(_run.Xp, share));
        }
    }
}
