using System.Collections.Generic;
using Game.Strings;
using Game.UiKit;

namespace Game.Boot
{
    /// <summary>Where a StartPage stands: the name of the game, and below it one quiet line or a box with buttons.</summary>
    public static class StartLayout
    {
        private const float ButtonHeight = 132, Step = 156;

        /// <summary>The question for the month and year of birth, under the name of the game.</summary>
        public static ScreenLayout For(string title, AgeQuestion question, StringTable texts)
        {
            var parts = Ground(title);
            parts.AddRange(question.Parts(texts));
            return new ScreenLayout("start", parts);
        }

        private static List<Element> Ground(string title) => new List<Element>
            {
                new Element { Id = "ground", Part = "art", At = "fill", Numbers = new float[] { 0, 0, 1080, 2340 }, Art = "place", Form = "cover" },
                new Element { Id = "shade", Part = "scrim", At = "fill", Numbers = new float[] { 0, 0, 1080, 2340 } },
                new Element { Id = "title", Part = "text", At = "middle", Numbers = new float[] { 60, 460, 960, 120 }, Text = title, Role = "title", Align = "center" },
            };

        public static ScreenLayout For(string title, StartPage page)
        {
            var parts = Ground(title);
            if (page.Title == null)
            {
                parts.Add(new Element { Id = "status", Part = "text", At = "middle", Numbers = new float[] { 60, 1140, 960, 80 }, Text = page.Status, Role = "body", Align = "center" });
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
            const float top = 660, words = 720;
            parts.Add(new Element { Id = "box", Part = "pop-up", At = "middle", Numbers = new float[] { 60, top, 960, words + buttons.Count * Step + 40 }, Text = page.Title });
            parts.Add(new Element { Id = "body", Part = "text", At = "middle", Numbers = new float[] { 120, top + 150, 840, words - 180 }, Text = page.Body, Role = "body", Align = "center", On = true });
            for (var i = 0; i < buttons.Count; i++)
                parts.Add(new Element { Id = buttons[i].Id, Part = buttons[i].Part, At = "middle", Numbers = new float[] { 150, top + words + i * Step, 780, ButtonHeight }, Text = buttons[i].Words });
            return new ScreenLayout("start", parts);
        }
    }
}
