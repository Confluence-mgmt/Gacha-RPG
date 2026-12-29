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

        public ScreenLayout Layout => new ScreenLayout("stop", new[] { Make.Part(Id, "second-button", "top", 300, 152, 480, 80, e =>
        {
            Fill(e);
            e.HitNumbers = new float[] { 300, 140, 480, 124 }; // the safe area of a phone begins there, and a finger needs more than the button is high
        }) });

        /// <summary>The fight goes on to its end. True: the button says something else now.</summary>
        public bool Tapped(string id)
        {
            if (id != Id || !_run.GoesOn) return false;
            ByItself.Stop(_run, Quests.TextIds.StopTapped);
            return true;
        }

        public void Fill(Element e)
        {
            var text = !_run.GoesOn ? TextIds.RunStops : _run.Most > 0 ? TextIds.RunStopFightOf : TextIds.RunStopFight;
            e.Icon = _run.GoesOn ? "close" : "tick";
            e.Text = _words.Text(text, ("number", _run.Number), ("count", _run.Most));
            e.Tint = _run.GoesOn ? null : "off";
        }
    }
}
