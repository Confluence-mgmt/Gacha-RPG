using System;
using System.Collections.Generic;
using System.Linq;
using Game.Quests;
using Game.UiKit;

namespace Game.FirstSession
{
    /// <summary>
    /// The scene before the first stage, with its own Skip (Story/README.md). It ends the step as soon as it is closed. There is none, or the story is
    /// quiet: the step passes without it.
    /// </summary>
    internal sealed class StoryView : StepView
    {
        /// <summary>So long the file of the story may take. A phone reads it in far less.</summary>
        private const float Longest = 3000;

        private float _since;
        private bool _opened, _passes;

        protected override bool HasGo => _passes;

        /// <summary>The button is only for the case that the step did not go through: it is seen for a blink at most.</summary>
        public override IEnumerable<Element> Parts() => _passes && !Desk.Busy ? Go(Text(TextIds.GoOn)) : Array.Empty<Element>();

        public override void Tick(float milliseconds)
        {
            _since += milliseconds;
            if (_passes || !Page.IsShown) return;
            if (_opened)
            {
                if (!(Desk.PopUp is Story.ScenePopUp)) Pass(); // behind the short dark after a scene, so that nobody waits for it
                return;
            }
            if (Desk.Busy || Desk.PopUp != null) return;
            // The first question makes the story read its file.
            QuestPlaces.Scenes?.Invoke(Desk, Page, null);
            var first = Desk.Config.Story?.FirstSession.FirstStages.FirstOrDefault();
            if (first != null && QuestPlaces.ReadAgain?.Invoke(Desk, first) is { } read)
            {
                read();
                _opened = Desk.PopUp != null;
            }
            if (!_opened && _since > Longest) Pass();
        }

        public override void Tapped(string id)
        {
            if (id == "Go") Page.Pass(Session.Step);
        }

        private void Pass()
        {
            _passes = true;
            Page.Pass(Session.Step);
            Page.Draw();
        }
    }
}
