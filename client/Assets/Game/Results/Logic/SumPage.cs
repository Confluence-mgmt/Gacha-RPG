using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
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
            _things = run.Things.Where(t => t.Key != PlayerStore.Gold).ToArray();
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
            yield return Make.Part("Why/Band", "panel", "top", 90, 508, 900, 116);
            yield return Make.Text("Why", "top", 120, 520, 840, 92, ByItself.Says(Desk, _run), "number", "center", true);
            var share = System.Math.Min(1, _ran / RunMs);
            foreach (var e in Line("Won", 650, TextIds.SumWon, _run.Won == _run.Fights ? Written.Number(_run.Won) : words.Text(TextIds.SumOf, ("won", _run.Won), ("count", _run.Fights)))) yield return e;
            foreach (var e in Line("Energy", 732, TextIds.SumEnergy, Written.Number(_run.Energy))) yield return e;
            foreach (var e in Line("Gold", 814, TextIds.Gold, Up(_run.Count(PlayerStore.Gold), share))) yield return e;
            foreach (var e in Line("Xp", 896, TextIds.Xp, Up(_run.Xp, share))) yield return e;
            foreach (var e in Strip("Things", 1010, 68, words.Text(TextIds.SumThings), "section")) yield return e;
            if (_things.Length == 0) yield return Make.Text("Things/None", "top", 90, 1110, 900, 60, words.Text(TextIds.SumNothing), "quiet", "center");
            foreach (var e in Tiles("Thing", 1098, 3, _things)) yield return e;
            var notes = Notes().ToArray();
            if (notes.Length > 0) yield return Make.Text("Notes", "bottom", 60, 2006, 960, 80, string.Join("\n", notes), "label", "center", true);
            if (_run.Won > 0 && Desk.Player.Loaded && ByItself.IsOffered(Desk)) yield return Make.Part("Keep", "second-button", "bottom", 44, 2103, 320, 104, e => (e.Text, e.Tint) = (words.Text(Quests.TextIds.KeepGoing), "chosen"));
            yield return Make.Part("Ok", "main-button", "bottom", 400, 2103, 286, 104, e => e.Text = words.Text(TextIds.Ok));
            if (_last != null) yield return Make.Part("Details", "second-button", "bottom", 750, 2103, 286, 104, e => e.Text = words.Text(TextIds.Details));
        }

        public override void Tick(float milliseconds)
        {
            if (_ran >= RunMs) return;
            _ran += milliseconds;
            Show();
        }

        public override void Tapped(string id)
        {
            if (id == "Ok") Leave();
            else if (id == "Details") Desk.Open(new DetailsPopUp(_last!));
            else if (id == "Keep") AskToKeepGoing(_run.Stage, _run.Team);
            else TellOf(id, "Thing", _things);
        }

        private IEnumerable<Element> Line(string id, float y, string text, string number)
        {
            yield return Make.Part(id + "/Strip", "art", "top", 150, y, 780, 72, e => (e.Art, e.Tint) = ("band", "shade"));
            yield return Make.Text(id + "/Word", "top", 240, y, 330, 72, Desk.Words.Text(text));
            yield return Make.Text(id, "top", 580, y, 250, 72, number, "number", "right");
        }

        private static string Up(long number, float share) => Written.Number(share < 1 ? (long)(number * (double)share) : number);

        private IEnumerable<string> Notes()
        {
            if (_run.Sold > 0) yield return Desk.Words.Text(TextIds.Sold, ("count", _run.Sold), ("gold", Written.Number(_run.SoldGold)));
            if (_run.InMail) yield return Desk.Words.Text(TextIds.InMail);
        }
    }
}
