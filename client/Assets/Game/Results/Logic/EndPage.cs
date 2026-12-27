using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Quests;
using Game.UiKit;

namespace Game.Results
{
    /// <summary>The pages after a fight. They stand in the frame without tabs and Back, and share the row at the foot: Again with its tick, OK, Details.</summary>
    public abstract class EndPage : MenuPage
    {
        /// <summary>The part that takes a tap anywhere.</summary>
        public const string Anywhere = "Anywhere";

        private string? _config;

        protected EndPage(FightResult fight) => Fight = fight;

        protected FightResult Fight { get; private protected set; }

        /// <summary>The player has seen how it ended, so nobody needs it any more once he goes.</summary>
        protected virtual bool IsSeen => true;

        public override MenuFoot Foot => MenuFoot.Nothing;
        public override bool HasBack => false;
        public override string? Ground => null;

        /// <summary>Another fight has begun since. Who leaves that one does not want to see this again.</summary>
        internal bool Over => QuestFight.Now is { } now && now.Token != Fight.End.Token;

        protected async Task LoadConfigAsync()
        {
            var version = await Desk.Server.Service<IPlayerService>().GetConfigVersion();
            _config = version.ContentHash;
        }

        /// <summary>The place itself. On the pages that wait for a tap anywhere it takes it, and nothing else may lie there then.</summary>
        protected static Element Place(bool taps) => Make.Part(Anywhere, "art", "fill", 0, 0, 1080, 2340, e =>
        {
            (e.Art, e.Form) = ("place", "cover");
            if (taps) e.HitNumbers = new[] { 0f, 0, 1080, 2340 };
        });

        /// <summary>Words on a dark strip that fades to the sides.</summary>
        protected static IEnumerable<Element> Strip(string id, float y, float height, string text, string role = "body")
        {
            yield return Make.Part(id + "/Strip", "art", "top", 150, y, 780, height, e => (e.Art, e.Tint) = ("band", "shade"));
            yield return Make.Text(id, "top", 170, y, 740, height, text, role, "center");
        }

        protected IEnumerable<Element> Buttons()
        {
            var words = Desk.Words;
            yield return Make.Part("Again", "second-button", "bottom", 44, 2103, 220, 104, e => (e.Text, e.Tint) = (words.Text(TextIds.Again), "chosen"));
            yield return Make.Part("Auto", "tick-box", "bottom", 284, 2097, 92, 136, e => (e.Text, e.On) = (words.Text(TextIds.Auto), QuestPlaces.ChoiceOf(Desk).Auto));
            yield return Make.Part("Ok", "main-button", "bottom", 400, 2103, 286, 104, e => e.Text = words.Text(TextIds.Ok));
            yield return Make.Part("Details", "second-button", "bottom", 750, 2103, 286, 104, e => e.Text = words.Text(TextIds.Details));
        }

        public override void Tapped(string id)
        {
            if (id == "Again") Again();
            else if (id == "Ok") Leave();
            else if (id == "Details") Desk.Open(new DetailsPopUp(Fight));
            else if (id == "Auto")
            {
                QuestPlaces.ChoiceOf(Desk).Auto ^= true;
                Show();
            }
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
            if (IsSeen) AfterTheFight.Keeper.Forget(Fight);
            while (Desk.Way.Now is EndPage || Desk.Way.Now is PreparePage || Desk.Way.Now is ModePage)
                if (!Desk.Way.Pop()) break;
            // So that the frame says the right words while this page goes, it lies right in front of that list for a moment.
            Desk.Way.Push(Desk.Way.Place, this);
            Desk.Back();
        }

        /// <summary>The same stage with the same team, as Prepare begins it.</summary>
        private void Again()
        {
            if (!Desk.Player.Loaded || QuestPlaces.IsShut(Desk, Fight.Stage) || QuestPlaces.IsShort(Desk, Fight.Stage)) return;
            if (_config == null)
            {
                Desk.Load(this); // the question failed, or the config is another one by now
                return;
            }
            var team = Fight.Team.Where(u => Desk.Player.Unit(u) != null).ToArray();
            if (team.Length < Fight.Team.Length)
            {
                Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.TeamGone), Desk.Words.Text(TextIds.TeamGoneBody), Desk.Words.Text(TextIds.Ok)));
                return;
            }
            AfterTheFight.Keeper.Forget(Fight);
            QuestFight.Start(Desk, Fight.Stage, team, QuestPlaces.ChoiceOf(Desk).Auto, _config, () => _config = null);
        }

        protected static string Clock(int ticks)
        {
            var hundredths = ticks * 100L / Game.Sim.SimInfo.TicksPerSecond;
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:00}:{1:00}.{2:00}", hundredths / 6000, hundredths / 100 % 60, hundredths % 100);
        }
    }
}
