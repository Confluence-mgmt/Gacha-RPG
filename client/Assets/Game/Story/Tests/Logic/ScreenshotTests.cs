using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Game.Menu;
using Game.Menu.Tests;
using Game.Quests;
using Game.Quests.Tests;
using NUnit.Framework;

namespace Game.Story.Tests
{
    /// <summary>Where a scene stands on a tall phone, a small one and a tablet, and the pieces for the pictures in README.md. The same in Unity: StorySceneTests.cs.</summary>
    public sealed class ScreenshotTests
    {
        [Test]
        public void Places()
        {
            var (scenes, again) = (QuestPlaces.Scenes, QuestPlaces.ReadAgain);
            var folder = Path.Combine(Path.GetTempPath(), "story-" + Guid.NewGuid().ToString("N"));
            try
            {
                foreach (var (name, glass) in PaperMenu.Glasses)
                {
                    foreach (var plain in new[] { false, true })
                    {
                        var file = File.ReadAllText(Path.Combine(PaperMenu.Repo, "config/story.json"));
                        if (plain) file = file.Replace("\"picture\"", "\"none\"");
                        var story = new StageScenes(() => Task.FromResult(file), new StoryMemory(Path.Combine(folder, name + plain), () => Guid.Empty, m => Assert.Fail(m)), _ => true, e => throw e);
                        (QuestPlaces.Scenes, QuestPlaces.ReadAgain) = (story.Tick, story.ReadAgain);
                        using var menu = new PaperMenu(glass, QuestPlaces.All().ToArray());
                        _ = new QuestCalls(menu.Player, PaperMenu.Config);
                        menu.Player.Progress.Stages.Single(s => s.Id == "s1_4").Won = false;
                        menu.Start();
                        menu.Desk.Go(new PreparePage("s1_4"));
                        menu.Pass(1500);
                        Assert.IsTrue(menu.Tap(MenuFrame.Main)); // first the team, then the story
                        menu.Pass(900);
                        menu.WritePieces(plain ? "Story-plain" : "Story-scene", name);

                        // Skip and the tick stay on the glass, and the finger that wants the next line does not meet them.
                        var next = menu.Pieces.Last(p => p.Id == "Anywhere").Hit!.Value;
                        foreach (var id in new[] { "Close", "All" })
                        {
                            var box = menu.Pieces.Last(p => p.Id == id).Hit!.Value;
                            Assert.IsTrue(box.X >= 0 && box.Right <= glass.Width && box.Y >= glass.Above, id + " on " + name);
                            Assert.LessOrEqual(box.Bottom, next.Y, id + " on " + name);
                        }
                        var words = menu.Place("Box");
                        Assert.IsTrue(next.Y < words.Y && next.Bottom >= words.Bottom && next.X <= 0 && next.Right >= glass.Width, "a tap anywhere on " + name);
                        var line = menu.Place("Words");
                        Assert.IsTrue(line.X >= words.X + 28 && line.Right <= words.Right - 28 && line.Y >= words.Y + 28 && line.Bottom <= words.Bottom - 28, "the words stay in the box on " + name);
                        Assert.LessOrEqual(words.Bottom, glass.Height - glass.Below, name);
                        if (plain) continue;
                        // Since T-267 everybody lies whole on the glass: Dorrin is as wide as it with his shield, and Kaeda stands behind that (SceneFitsTests). Before, both were 1,300 high and cut.
                        Assert.GreaterOrEqual(menu.Place("Right").Width, 1040, "he fills the glass on " + name);
                        Assert.GreaterOrEqual(menu.Place("Left").Height, 900, "she is large on " + name);
                        menu.Tap("Anywhere");
                        menu.Pass(900);
                        menu.WritePieces("Story-answer", name);
                        menu.Tap("Close");
                        menu.Pass(900);
                        menu.WritePieces("Story-prepare", name);
                        Assert.IsTrue(menu.Has("Story"));
                    }
                }
            }
            finally
            {
                (QuestPlaces.Scenes, QuestPlaces.ReadAgain) = (scenes, again);
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }
    }
}
