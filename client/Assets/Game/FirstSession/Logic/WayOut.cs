using System;
using System.Collections.Generic;
using Game.Contracts;
using Game.Home;
using Game.Menu;
using Game.UiKit;
using Element = Game.UiKit.Element;

namespace Game.FirstSession
{
    /// <summary>
    /// The safety net of the first session: a small, quiet button in the lower right corner, where no page of it has anything. Every page leads on by itself, so nobody needs this one. Whoever stands
    /// there all the same gets out: Try again (the menus from their beginning), Start page (the app from its beginning, with the account and all that waits to be sent) and, as long as nothing was
    /// given yet, on to the first hero. The server knows the step and keeps what it gave, so none of them loses or brings anything.
    /// </summary>
    public sealed class WayOut : MenuCorner
    {
        private const string Button = "WayOut", Shade = Button + "/Shade", Box = Button + "/Box", Again = Button + "/Again", Start = Button + "/Start", Skip = Button + "/Skip", Shut = Button + "/Close";

        /// <summary>So long something may take on a page that has its own ways before this button comes there too.</summary>
        public const float Patience = 5000;

        /// <summary>Another Home scene, with nothing of this one. FirstSessionFeature sets both, a test its own.</summary>
        public static Action Anew { get; set; } = () => { };

        /// <summary>The Boot scene, as after the app was closed.</summary>
        public static Action ToStart { get; set; } = () => { };

        private bool _there, _open;
        private float _stuck;

        public override bool Tick(float milliseconds)
        {
            var runs = SessionPlaces.Runs(Desk);
            var front = Desk.Page;
            // On Home and on other pages the player has other ways. There it comes only when nothing answers for long.
            var silent = Desk.Busy || Desk.PopUp is { HasClose: false } && !(Desk.PopUp is MessagePopUp) || front is HomePage;
            _stuck = runs != false && silent ? _stuck + milliseconds : 0;
            var there = runs != false && (runs == true && front is SessionPage || _stuck >= Patience);
            if (there == _there) return false;
            _there = there;
            _open &= there;
            return true;
        }

        public override IEnumerable<Element> Parts()
        {
            if (!_there) yield break;
            if (!_open)
            {
                yield return Make.Part(Button, "icon-button", "bottom", 956, 2126, 104, 104, e => (e.Icon, e.Tint) = ("menu", "tab"));
                yield break;
            }
            var words = Desk.Words;
            var skips = MaySkip;
            var high = skips ? 950 : 800;
            float top = 1170 - high / 2f, y = top + 290;
            yield return Make.Part(Shade, "scrim", "fill", 0, 0, 1080, 2340);
            yield return Make.Part(Box, "pop-up", "middle", 110, top, 860, high, e => (e.Text, e.Text2) = (words.Text(TextIds.OutTitle), words.Text(TextIds.OutLine)));
            yield return Row(Again, "main-button", TextIds.OutAgain);
            yield return Row(Start, "second-button", TextIds.OutStart);
            if (skips) yield return Row(Skip, "second-button", TextIds.OutSkip);
            yield return Row(Shut, "second-button", Menu.TextIds.Close);

            Element Row(string id, string part, string text)
            {
                var row = Make.Part(id, part, "middle", 210, y, 660, 120, e => e.Text = words.Text(text));
                y += 150;
                return row;
            }
        }

        /// <summary>The fight and the scene give nothing, so nothing is lost without them.</summary>
        private bool MaySkip => Desk.Player.Loaded && (Desk.Player.Progress.Session.Step == SessionStep.OpeningFight || Desk.Player.Progress.Session.Step == SessionStep.StoryScene);

        public override void Tapped(string id)
        {
            if (id == Button || id == Shut) Open(id == Button);
            else if (id == Again) Go(Anew);
            else if (id == Start) Go(ToStart);
            else if (id == Skip)
            {
                var mine = SessionPlaces.Memory.Mine();
                mine.OpeningIsOver();
                mine.SkipsStory = true;
                Go(Anew);
            }
        }

        public override bool GoesBack()
        {
            if (!_open) return false;
            Open(false);
            return true;
        }

        private void Open(bool open)
        {
            _open = open;
            Desk.DrawCorner();
        }

        /// <summary>
        /// Once: with the end of the menus nothing here takes a tap any more. They end before the next scene loads and not with it: until it is there an answer can come, and the pages of before would go on
        /// with it on the empty way, where the next ones begin.
        /// </summary>
        private void Go(Action there)
        {
            var way = Desk.Way;
            Desk.End();
            way.Forget(); // no page comes along, so nothing that one of them remembers wrongly
            there();
        }
    }
}
