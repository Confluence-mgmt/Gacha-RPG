using System;
using Game.Menu;
using Game.Quests;
using Game.Strings;
using Game.UiKit;

namespace Game.Results
{
    /// <summary>The button over a fight that is one of many: which one it is, and one tap makes it the last. It stands where the fight has nothing: between speed and menu.</summary>
    public sealed class StopSign
    {
        public const string Id = "Stop";

        private readonly ByItselfRun _run;
        private readonly StringTable _words;

        private StopSign(ByItselfRun run, StringTable words) => (_run, _words) = (run, words);

        /// <summary>Null: this fight stands alone, or no other one comes after it anyway.</summary>
        public static StopSign? Of(Guid? token, StringTable words) => token is { } fight && ByItself.Of(fight) is { GoesOn: true } run ? new StopSign(run, words) : null;

        public ScreenLayout Layout => new ScreenLayout("stop", new[] { Make.Part(Id, "second-button", "top", 330, 152, 420, 80, Fill) });

        /// <summary>The fight goes on to its end. True: the button says something else now.</summary>
        public bool Tapped(string id)
        {
            if (id != Id || !_run.GoesOn) return false;
            ByItself.Stop(_run, Quests.TextIds.StopTapped);
            return true;
        }

        public void Fill(Element e)
        {
            var many = _run.Most > 0;
            e.Text = !_run.GoesOn ? _words.Text(TextIds.RunLast) : _words.Text(many ? TextIds.RunStopFightOf : TextIds.RunStopFight, ("number", _run.Number), ("count", _run.Most));
            e.Tint = _run.GoesOn ? null : "off";
        }
    }
}
