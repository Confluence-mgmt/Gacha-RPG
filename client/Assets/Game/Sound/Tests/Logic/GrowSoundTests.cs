using System;
using System.Linq;
using System.Threading.Tasks;
using Game.App;
using Game.Menu;
using Game.Menu.Tests;
using Game.Units;
using NUnit.Framework;

namespace Game.Audio.Tests
{
    /// <summary>What is heard while something grows. The page stands for all of them: units, equipment, and what comes later.</summary>
    public sealed class GrowSoundTests
    {
        [Test]
        public void LightWordAndEachStep()
        {
            using var menu = Open(out var page);
            using var ear = new Ear();
            page.Grow(3);
            CollectionAssert.AreEqual(new[] { Cue.Grow }, ear.Hear(menu.Pass, 700));
            CollectionAssert.AreEqual(new[] { Cue.Flash }, ear.Hear(menu.Pass, 500));
            CollectionAssert.AreEqual(new[] { Cue.GrowWord }, ear.Hear(menu.Pass, 500), "with the word");
            Assert.IsEmpty(ear.Hear(menu.Pass, 1450), "the first step ends at 3,240");
            CollectionAssert.AreEqual(new[] { Cue.LevelUp, Cue.LevelUp, Cue.LevelUp }, ear.Hear(menu.Pass, 6000));
        }

        [Test]
        public void ATapEndsItAndNothingComesAfter()
        {
            using var menu = Open(out var page);
            using var ear = new Ear();
            page.Grow(3);
            ear.Hear(menu.Pass, 1000);
            menu.Tap("Info");
            Assert.IsFalse(page.Running);
            CollectionAssert.AreEqual(new[] { Cue.Tap }, ear.Hear(menu.Pass, 6000));
        }

        private static PaperMenu Open(out Grown page)
        {
            var it = page = new Grown();
            var menu = new PaperMenu(new MenuPlace("Units", () => it));
            menu.Start();
            menu.Tap("Tabs/Units");
            menu.Pass(1000);
            return menu;
        }

        private sealed class Grown : GrowPage
        {
            public void Grow(int steps) => Celebrate(Sheet()!, "Stronger", "Yes!", steps);
            protected override GrowSheet? Sheet() => new GrowSheet
            {
                Name = "One",
                Picture = "icon_star",
                Lines = Array.Empty<GrowValue>(),
                Values = Array.Empty<GrowValue>(),
                Places = Enumerable.Range(0, 5).Select(_ => new GrowPlace()).ToArray(),
            };
            protected override string? Missing => null;
            protected override string Does => "Do";
            protected override void Do() { }
            protected override Task AskAsync(Func<bool> still) => Task.CompletedTask;
        }
    }
}
