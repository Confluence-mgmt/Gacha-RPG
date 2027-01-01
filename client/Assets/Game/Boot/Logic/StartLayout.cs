using System;
using System.Collections.Generic;
using System.Linq;
using Game.Strings;
using Game.UiKit;

namespace Game.Boot
{
    /// <summary>Where a StartPage stands: the name of the game large over Kaeda, and before her one quiet line or a box with buttons. Until the logo comes (R112).</summary>
    public static class StartLayout
    {
        private const float ButtonHeight = 132, Step = 156;

        /// <summary>Where everything ends, every box and the quiet line: under it a test build has its own buttons (TestBuild/OfferLayout). So much room words have at least, and so much a line of them takes.</summary>
        private const float Foot = 1810, LeastWords = 520, Line = 48;

        /// <summary>Fewer letters than a line really has: words break early, and larger words need room too.</summary>
        private const int Letters = 40;

        /// <summary>Kaeda as Home has her (Art/Heroes), the head between the name and the box. All of it hangs at the middle, so it stays together on every glass.</summary>
        private static readonly float[] Hero = { 106, 414, 868, 1400 }, WholeHero = { 106, 366, 868, 1400 };

        /// <summary>
        /// A box that begins higher than this would hide her face. Then the name stands on one line, and she so much higher. Where even that is not enough, she is not there: her face ends at
        /// Chin of the height of her painting.
        /// </summary>
        private const float HighBox = 860, Higher = 126, Chin = .28f;

        /// <summary>The question for the month and year of birth, under the name of the game.</summary>
        public static ScreenLayout For(string title, AgeQuestion question, StringTable texts)
        {
            var asks = question.Parts(texts);
            var parts = Ground(title, asks[0].Rect.Y);
            parts.AddRange(asks);
            return new ScreenLayout("start", parts);
        }

        /// <param name="box">Where the box begins. Null: there is none, and she stands there whole.</param>
        private static List<Element> Ground(string title, float? box)
        {
            var high = box < HighBox;
            var hero = box == null ? WholeHero : new[] { Hero[0], Hero[1] - (high ? Higher : 0), Hero[2], Hero[3] };
            var parts = new List<Element>
            {
                new Element { Id = "ground", Part = "art", At = "fill", Numbers = new float[] { 0, 0, 1080, 2340 }, Art = "place", Form = "cover" },
                new Element { Id = "shade", Part = "scrim", At = "fill", Numbers = new float[] { 0, 0, 1080, 2340 } },
                new Element { Id = "hero", Part = "art", At = "middle", Numbers = hero, Art = "figure_u01" },
                // As wide as the first of its two lines.
                new Element { Id = "title", Part = "text", At = "middle", Numbers = high ? new float[] { 60, 272, 960, 110 } : new float[] { 270, 286, 540, 220 }, Text = title, Role = "mainBig", Align = "center", On = !high },
                new Element { Id = "line", Part = "art", At = "middle", Numbers = new float[] { 330, high ? 386 : 514, 420, 5 }, Art = "line", Tint = "gold" },
            };
            if (box < hero[1] + Chin * hero[3]) parts.RemoveAll(e => e.Id == "hero");
            if (box == null) parts.Insert(2, new Element { Id = "stone", Part = "art", At = "middle", Numbers = hero, Art = "home_ground" });
            return parts;
        }

        public static ScreenLayout For(string title, StartPage page)
        {
            if (page.Title == null)
            {
                var parts = Ground(title, null);
                // The painted stone ends here in a straight line, because on Home a button lies over it. So the words get a plate that does the same.
                if (!string.IsNullOrEmpty(page.Status)) parts.Add(new Element { Id = "plate", Part = "name-plate", At = "middle", Numbers = new float[] { 250, Foot - 84, 580, 84 } });
                parts.Add(new Element { Id = "status", Part = "text", At = "middle", Numbers = new float[] { 270, Foot - 80, 540, 76 }, Text = page.Status, Role = "body", Align = "center" });
                return new ScreenLayout("start", parts);
            }
            var buttons = new List<(string Id, string? Words, string Part)>
            {
                ("start", page.Start, "main-button"),
                // Neither way is the right one, and neither login is the better one: so both look the same.
                ("apple", page.Apple, "second-button"),
                ("google", page.Google, "second-button"),
                ("new-game", page.NewGame, "second-button"),
                ("keep", page.Keep, "main-button"),
                ("go-on", page.GoOn, page.Keep == null ? "main-button" : "second-button"),
                ("update", page.Update, "main-button"),
                ("retry", page.Retry, page.Update == null ? "main-button" : "second-button"),
                ("have-account", page.HaveAccount, "second-button"),
                ("start-new", page.StartNew, "second-button"),
                ("give-up", page.GiveUp, "second-button"),
            }.FindAll(b => b.Words != null);
            // The box is as high as its words need.
            var words = Math.Max(LeastWords, 190 + Line * page.Body!.Split('\n').Sum(p => p.Length / Letters + 1));
            var top = Foot - words - buttons.Count * Step - 40;
            var boxed = Ground(title, top);
            boxed.Add(new Element { Id = "box", Part = "pop-up", At = "middle", Numbers = new float[] { 60, top, 960, words + buttons.Count * Step + 40 }, Text = page.Title });
            boxed.Add(new Element { Id = "body", Part = "text", At = "middle", Numbers = new float[] { 120, top + 150, 840, words - 180 }, Text = page.Body, Role = "body", Align = "center", On = true });
            for (var i = 0; i < buttons.Count; i++)
                boxed.Add(new Element { Id = buttons[i].Id, Part = buttons[i].Part, At = "middle", Numbers = new float[] { 150, top + words + i * Step, 780, ButtonHeight }, Text = buttons[i].Words });
            return new ScreenLayout("start", boxed);
        }
    }
}
