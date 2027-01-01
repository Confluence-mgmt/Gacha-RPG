using System;
using System.Collections.Generic;
using Game.Menu;
using Game.Quests;
using Game.UiKit;

namespace Game.Results
{
    /// <summary>The pages after a fight that show its end. They share the row at the foot: Again with its tick, OK, Details.</summary>
    public abstract class EndPage : AfterPage
    {
        protected EndPage(FightResult fight) => Fight = fight;

        /// <summary>It comes and goes in its place. Walking in from the side, half of it was beyond the glass for as long as a quick player looks at it (T-266).</summary>
        public override Way Way => Way.Fade;

        protected FightResult Fight { get; private protected set; }

        /// <summary>The player has seen how it ended, so nobody needs it any more once he goes.</summary>
        protected virtual bool IsSeen => true;

        internal override bool Over => QuestFight.Now is { } now && now.Token != Fight.End.Token;

        private protected override void Seen()
        {
            if (IsSeen) AfterTheFight.Keeper.Forget(Fight);
        }

        /// <param name="leads">OK is what most do next. False: something above it is.</param>
        protected IEnumerable<Element> Buttons(bool leads = true)
        {
            var words = Desk.Words;
            yield return Make.Part("Again", "second-button", "bottom", 44, 2103, 220, 104, e => (e.Text, e.Tint) = (words.Text(TextIds.Again), "chosen"));
            yield return Make.Part("Auto", "tick-box", "bottom", 284, 2097, 92, 136, e => (e.Text, e.On) = (words.Text(TextIds.Auto), QuestPlaces.ChoiceOf(Desk).Auto));
            yield return Make.Part("Ok", leads ? "main-button" : "second-button", "bottom", 400, 2103, 286, 104, e => e.Text = words.Text(TextIds.Ok));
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

        /// <summary>The same stage with the same team, as Prepare begins it.</summary>
        private void Again()
        {
            if (!IsReady(Fight.Stage, Fight.Team)) return;
            AfterTheFight.Keeper.Forget(Fight);
            QuestFight.Start(Desk, Fight.Stage, Fight.Team, QuestPlaces.ChoiceOf(Desk).Auto, Config!, () => Config = null);
        }

        protected static string Clock(int ticks)
        {
            var hundredths = ticks * 100L / Game.Sim.SimInfo.TicksPerSecond;
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:00}:{1:00}.{2:00}", hundredths / 6000, hundredths / 100 % 60, hundredths % 100);
        }
    }
}
