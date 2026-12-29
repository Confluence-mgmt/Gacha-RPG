using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Menu;
using Game.Quests;
using Game.UiKit;

namespace Game.Results
{
    /// <summary>All pages after a fight. They stand in the frame without tabs and Back, lead back to the list, and can begin the next fight.</summary>
    public abstract class AfterPage : MenuPage
    {
        /// <summary>The part that takes a tap anywhere.</summary>
        public const string Anywhere = "Anywhere";

        /// <summary>The one that the server plays with. Null: not asked yet, or it is another one by now.</summary>
        private protected string? Config { get; set; }

        public override MenuFoot Foot => MenuFoot.Nothing;
        public override bool HasBack => false;
        public override string? Ground => null;

        /// <summary>Another fight has begun since. Who leaves that one does not want to see this again.</summary>
        internal abstract bool Over { get; }

        /// <summary>The player goes on from here, so what this page showed need not come again.</summary>
        private protected abstract void Seen();

        protected async Task LoadConfigAsync() => Config = await QuestFight.BeforeAsync(Desk);

        /// <summary>The place itself. On the pages that wait for a tap anywhere it takes it, and nothing else may lie there then.</summary>
        protected static Element Place(bool taps) => Make.Part(Anywhere, "art", "fill", 0, 0, 1080, 2340, e =>
        {
            (e.Art, e.Form) = (QuietGround, "cover");
            if (taps) e.HitNumbers = new[] { 0f, 0, 1080, 2340 };
        });

        /// <summary>Words on a dark strip that fades to the sides.</summary>
        protected static IEnumerable<Element> Strip(string id, float y, float height, string text, string role = "body", float x = 150)
        {
            yield return Make.Part(id + "/Strip", "art", "top", x, y, 780, height, e => (e.Art, e.Tint) = ("band", "shade"));
            yield return Make.Text(id, "top", x + 20, y, 740, height, text, role, "center");
        }

        /// <summary>A line on a panel: words at the left, a number at the right, and a thin line below.</summary>
        private protected IEnumerable<Element> Line(string id, float y, string text, string number)
        {
            yield return Make.Text(id + "/Word", "top", 100, y, 560, 60, Desk.Words.Text(text));
            yield return Make.Text(id, "top", 680, y, 300, 60, number, "number", "right");
            yield return Make.Part(id + "/Line", "art", "top", 90, y + 60, 900, 4, e => (e.Art, e.Tint) = ("line", "tab"));
        }

        /// <summary>
        /// Things that came in, two beside each other, each with its name: many share a picture. They land one after the other. More kinds than there is
        /// room for: the last line says how many are not shown.
        /// </summary>
        /// <param name="time">Since the page came, in milliseconds.</param>
        private protected IEnumerable<Element> Landed(string id, float y, IReadOnlyList<KeyValuePair<string, long>> things, float time)
        {
            var shown = things.Count > MostThings ? MostThings - 1 : things.Count;
            for (var i = 0; i < shown; i++)
            {
                var way = System.Math.Min(1, System.Math.Max(0, (time - i * LandMs) / LandsInMs));
                if (way <= 0) yield break;
                var (thing, count) = (things[i].Key, things[i].Value);
                var (x, top) = (84 + 474 * (i % 2), y + ThingHigh * (i / 2));
                yield return Make.Part(id + "/" + i + "/Picture", "art", "top", x, top + 6 - 40 * (1 - way * way), 92, 92, e => (e.Art, e.Tint) = ("icon_" + Things.Icon(thing), Things.Tint(thing)));
                var name = Things.Name(Desk.Words, thing);
                var two = name.Length > 13; // words in several lines begin at the top of their room
                yield return Make.Text(id + "/" + i + "/Name", "top", x + 104, top + (two ? 8 : 26), two ? 190 : 214, two ? 96 : 52, name, "label", "left", two);
                yield return Make.Text(id + "/" + i, "top", x + 322, top + 22, 100, 60, Desk.Words.Text(TextIds.Count, ("count", Written.Number(count, 10_000))), "number", "right");
            }
            if (shown < things.Count && time > shown * LandMs) yield return Make.Text(id + "/More", "top", 558, y + ThingHigh * (shown / 2) + 22, 422, 60, Desk.Words.Text(TextIds.More, ("count", things.Count - shown)), "number", "center");
        }

        private protected static string Up(long number, float share) => Written.Number(share < 1 ? (long)(number * (double)share) : number);

        /// <summary>One lands so long after the other, and falls so long.</summary>
        protected const float LandMs = 80, LandsInMs = 220;
        protected const int MostThings = 10;
        private protected const float ThingHigh = 112;

        /// <summary>How much room they need.</summary>
        private protected static float HighOf(int things) => ThingHigh * ((System.Math.Min(MostThings, System.Math.Max(1, things)) + 1) / 2);

        /// <summary>Why no other fight comes, in the middle of a panel of this height.</summary>
        private protected IEnumerable<Element> Why(ByItselfRun run, string at, float y, float height)
        {
            const float line = 52;
            var text = ByItself.Says(Desk, run) ?? "";
            var two = text.Length > 46; // words in several lines begin at the top of their room
            yield return Make.Text("Why", at, 90, y + height / 2 - (two ? line : line / 2), 900, two ? 2 * line : line, text, "number", "center", two);
        }

        /// <summary>Nothing leads back from here, so the gesture does what OK does.</summary>
        public override bool GoesBack()
        {
            Leave();
            return true;
        }

        /// <summary>Back to the list that the stage was chosen from. What led from there to the fight is skipped.</summary>
        protected void Leave()
        {
            Seen();
            ToTheList();
            // So that the frame says the right words while this page goes, it lies right in front of that list for a moment.
            Desk.Way.Push(Desk.Way.Place, this);
            Desk.Back();
        }

        /// <summary>What led from the list to the fight, and what came after it, does not lie on the way any more.</summary>
        private protected void ToTheList()
        {
            while (Desk.Way.Now is AfterPage || Desk.Way.Now is PreparePage || Desk.Way.Now is ModePage)
                if (!Desk.Way.Pop()) break;
        }

        /// <summary>False: no fight can begin there now, and the player was told why.</summary>
        private protected bool IsReady(string stage, long[] team)
        {
            if (!Desk.Player.Loaded || QuestPlaces.IsShut(Desk, stage) || QuestPlaces.IsShort(Desk, stage)) return false;
            if (Config == null)
            {
                Desk.Load(this); // the question failed, or the config is another one by now
                return false;
            }
            if (team.All(u => Desk.Player.Unit(u) != null)) return true;
            Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.TeamGone), Desk.Words.Text(TextIds.TeamGoneBody), Desk.Words.Text(TextIds.Ok)));
            return false;
        }

        /// <summary>After a win: this stage again or the next ones, one fight after the other.</summary>
        private protected void AskToKeepGoing(string stage, long[] team)
        {
            var next = ByItself.NextOf(Desk, stage);
            if (next != null && Stages.Known(Desk, next) == null) next = null; // not open yet
            Desk.Open(new ByItselfPopUp(stage, next, (first, goesOn, most) =>
            {
                if (!IsReady(first, team)) return;
                Seen();
                ByItself.Begin(Desk, first, team, goesOn, most, Config!, () => Config = null);
            }));
        }
    }
}
