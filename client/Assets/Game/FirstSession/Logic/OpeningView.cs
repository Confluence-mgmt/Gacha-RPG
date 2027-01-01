using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game.UiKit;

namespace Game.FirstSession
{
    /// <summary>
    /// Before the first fight: the giant for a moment, and then the fight begins by itself. Who comes back from the middle of it chooses: once more, or on
    /// without it. When the app cannot make it, he goes on too.
    /// </summary>
    internal sealed class OpeningView : StepView
    {
        /// <summary>So long he looks at the giant.</summary>
        private const float Looks = 1600;

        /// <summary>So much longer than that nothing of it may take. Then he goes on, or chooses.</summary>
        private const float Longest = 8000;

        private float _since, _opening;
        private bool _asked, _opens, _sent;
        private OpeningFile? _file;

        private bool Chooses => Page.Mine.OpeningHasBegun && !_opens;
        protected override bool HasGo => Chooses;
        public override string Ground => "place_field";

        public override IEnumerable<Element> Parts()
        {
            yield return Giant(0);
            foreach (var e in Head(Text(TextIds.OpeningTitle), Text(TextIds.OpeningLine))) yield return e;
            if (!Chooses) yield break;
            yield return Menu.Make.Part("Skip", "second-button", "bottom", 320, 2090, 440, 124, e => e.Text = Text(TextIds.OpeningSkip));
            foreach (var e in Go(Text(TextIds.OpeningGo))) yield return e;
        }

        public override IEnumerable<Element> Moving(float since)
        {
            yield return Giant(since);
            foreach (var e in base.Moving(since)) yield return e;
        }

        /// <summary>It comes nearer.</summary>
        private static Element Giant(float since)
        {
            var near = SessionPage.IsStill ? 1 : 1.12f - .12f / (1 + since / 900);
            return Picture("Giant", "boss", "field", 530, 1130, 1130 * near, 1130 * near);
        }

        /// <summary>Also each time he comes back from the fight.</summary>
        public override async Task LoadAsync()
        {
            _opens = false;
            Page.Draw();
            if (_asked) return;
            _asked = true;
            if (Page.Mine.OpeningWasWon) return;
            try { _file = OpeningFile.Parse(await Opening.Read()); }
            catch (Exception e) { Without(e); }
        }

        public override void Tick(float milliseconds)
        {
            _since += milliseconds;
            if (Desk.Busy || Desk.PopUp != null || !Page.IsShown) return;
            if (Page.Mine.OpeningWasWon)
            {
                if (_sent) Choose(); // and this is still the step: whatever it was, now the player has the two buttons
                else (_sent, _opens) = (true, true);
                if (_opens) Page.Pass(Session.Step);
            }
            else if (_opens)
            {
                // It was opened, and its scene takes the place of this one. When that never comes, he is not left with a picture.
                if ((_opening += milliseconds) >= Longest) Choose();
            }
            else if (_since >= Looks + Longest && _file == null) Without(new TimeoutException("nobody read " + OpeningFile.Path));
            else if (_since >= Looks + Longest && !Page.Mine.OpeningHasBegun) Choose();
            else if (!Page.Mine.OpeningHasBegun && _file != null && _since >= Looks) Begin();
        }

        private void Choose()
        {
            if (Chooses) return;
            (_opens, Page.Mine.OpeningHasBegun) = (false, true);
            Page.Draw();
        }

        public override void Tapped(string id)
        {
            if (id == "Go" && Page.Mine.OpeningWasWon || id == "Skip") Page.Pass(Session.Step);
            else if (id == "Go") Begin();
        }

        private void Begin()
        {
            if (_file == null || _opens) return;
            _opening = 0;
            try { _opens = Opening.Begin(Opening.Make(Desk.Config, _file), _file, Page.Mine); }
            catch (Exception e) { Without(e); }
        }

        /// <summary>Nobody is held up by a fight that this app cannot make.</summary>
        private void Without(Exception e)
        {
            Page.Mine.OpeningIsOver();
            Opening.Report(e);
        }
    }
}
