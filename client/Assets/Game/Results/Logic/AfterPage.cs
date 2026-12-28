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
            (e.Art, e.Form) = ("place", "cover");
            if (taps) e.HitNumbers = new[] { 0f, 0, 1080, 2340 };
        });

        /// <summary>Words on a dark strip that fades to the sides.</summary>
        protected static IEnumerable<Element> Strip(string id, float y, float height, string text, string role = "body", float x = 150)
        {
            yield return Make.Part(id + "/Strip", "art", "top", x, y, 780, height, e => (e.Art, e.Tint) = ("band", "shade"));
            yield return Make.Text(id, "top", x + 20, y, 740, height, text, role, "center");
        }

        /// <summary>Things that came in, five beside each other. More kinds than there is room for: the last one says how many are not shown.</summary>
        private protected IEnumerable<Element> Tiles(string id, float y, int rows, IReadOnlyList<KeyValuePair<string, long>> things)
        {
            const int row = 5;
            const float step = 184, tile = 168;
            var room = rows * row;
            var shown = things.Count > room ? room - 1 : things.Count;
            for (var i = 0; i < shown; i++)
            {
                var (thing, count) = (things[i].Key, things[i].Value);
                yield return Make.Part(id + "/" + i, "item-card", "top", 88 + step * (i % row), y + step * (i / row), tile, tile, e =>
                    (e.Icon, e.Tint, e.Text) = (Things.Icon(thing), Things.Tint(thing), Desk.Words.Text(TextIds.Count, ("count", Written.Number(count, 100_000)))));
            }
            if (shown < things.Count) yield return Make.Text(id + "/More", "top", 88 + step * (shown % row), y + step * (shown / row), tile, tile, Desk.Words.Text(TextIds.More, ("count", things.Count - shown)), "section", "center");
        }

        /// <summary>Pictures alone do not say what a thing is.</summary>
        private protected void TellOf(string tapped, string id, IReadOnlyList<KeyValuePair<string, long>> things)
        {
            if (!tapped.StartsWith(id + "/", System.StringComparison.Ordinal) || !int.TryParse(tapped.Substring(id.Length + 1), out var at) || at >= things.Count) return;
            Desk.Open(new MessagePopUp(Things.Name(Desk.Words, things[at].Key), Desk.Words.Text(TextIds.Count, ("count", Written.Number(things[at].Value))), Desk.Words.Text(Menu.TextIds.Close)));
        }

        /// <summary>Why no other fight comes, in the middle of a panel of this height.</summary>
        private protected IEnumerable<Element> Why(ByItselfRun run, string at, float y, float height)
        {
            const float line = 52;
            var text = ByItself.Says(Desk, run) ?? "";
            var two = text.Length > 46; // words in several lines begin at the top of their room
            yield return Make.Text("Why", at, 110, y + height / 2 - (two ? line : line / 2), 860, two ? 2 * line : line, text, "number", "center", two);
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
            while (Desk.Way.Now is AfterPage || Desk.Way.Now is PreparePage || Desk.Way.Now is ModePage)
                if (!Desk.Way.Pop()) break;
            // So that the frame says the right words while this page goes, it lies right in front of that list for a moment.
            Desk.Way.Push(Desk.Way.Place, this);
            Desk.Back();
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
