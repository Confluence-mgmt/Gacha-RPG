using System;
using System.IO;
using System.Linq;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Menu.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.FirstSession.Tests
{
    /// <summary>The fight as the Battle scene has it, without a glass.</summary>
    internal sealed class OpeningDesk
    {
        private const float Picture = 1f / 30;

        public static readonly Look Look = Look.Parse(Look.Plain, System.IO.File.ReadAllText(Path.Combine(PaperMenu.Repo, "client/Assets/Art/UiKit/Resources/Looks/Plain/look.json")));

        public OpeningDesk(int glass = 0) : this(PaperMenu.Glasses[glass].Glass) { }

        /// <param name="order">Another fight than the first one: then there are no lessons.</param>
        public OpeningDesk(Glass glass, FightOrder? order = null)
        {
            File = OpeningFile.Parse(System.IO.File.ReadAllText(Path.Combine(PaperMenu.Repo, OpeningFile.Path)));
            Order = order ?? Opening.Make(PaperMenu.Config, File);
            Fight = Order.Start(PaperMenu.Config);
            var words = new FightWords(PaperMenu.Words, PaperMenu.Config);
            var layout = ScreenLayout.Parse(System.IO.File.ReadAllText(Path.Combine(PaperMenu.Repo, "client/Assets/Game/BattleOverlay/Resources/BattleOverlay/fight.layout.json")), words.Say);
            Overlay = new Overlay(Fight, words, layout, Look, (t, r) => t.Length * 20, "Giant");
            Glass = glass;
            Field = new FieldLayout(Glass.Width, Glass.Height, Glass.Below, Fight.Rules.Movement.FieldWidthMilli, Fight.Rules.Movement.FieldDepthMilli);
            Overlay.Fit(Glass, Field);
            if (order == null) Lessons = new OpeningLessons(Overlay, File, PaperMenu.Words);
        }

        public OpeningFile File { get; }
        public FightOrder Order { get; }
        public Fight Fight { get; }
        public Overlay Overlay { get; }
        public OpeningLessons Lessons { get; } = null!;
        public Glass Glass { get; }
        public FieldLayout Field { get; }
        public float Seconds { get; private set; }
        public int Broken { get; private set; }
        public float Lowest { get; private set; } = 1;

        public void Pass(float seconds = Picture)
        {
            Fight.Pass(seconds);
            Overlay.Draw(seconds);
            Lessons.Pass(seconds);
            Seconds += seconds;
            foreach (var unit in Fight.State.Units.Take(4)) Lowest = Math.Min(Lowest, (float)unit.Health / unit.Config.MaxHealth);
        }

        public void Until(Func<bool> isSo, string what, float most = 60)
        {
            for (var t = 0f; t < most; t += Picture)
            {
                if (isSo()) return;
                Pass();
            }
            Assert.Fail("it never came: " + what);
        }

        public void Tap(int column) => Overlay.Hands.Tapped(new TouchPlace(PlaceKind.Card, column));

        /// <summary>What each lesson asks for, after somebody has read it.</summary>
        public void Learn(float reads = 2)
        {
            foreach (var lesson in new[] { Lesson.Skill, Lesson.Arts, Lesson.Break })
            {
                Until(() => Lessons.Waits, lesson.ToString());
                Assert.AreEqual(lesson, Lessons.Now);
                for (var t = 0f; t < reads; t += Picture) Pass();
                if (lesson == Lesson.Arts) Overlay.Hands.Flicked(Lessons.Column);
                else Tap(Lessons.Column);
                Pass();
            }
        }
    }
}
