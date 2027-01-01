using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Impact.Tests;
using Game.Menu;
using Game.Menu.Tests;
using Game.Story;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>T-266, 3: Maren stood as a blue gem beside Kaeda and talked. Whoever speaks and whoever a player can meet has a picture of his own, in the whole story and the whole cast.</summary>
    public sealed class SpeakerTests
    {
        private static readonly Lazy<Dictionary<string, string>> Pictures = new(() => Directory.GetFiles(Path.Combine(PaperMenu.Repo, "client/Assets"), "*.png", SearchOption.AllDirectories)
            .Where(f => f.Replace('\\', '/').Contains("/Resources/Looks/Plain/Pictures/")).ToDictionary(f => Path.GetFileNameWithoutExtension(f), f => f));

        private static readonly Lazy<JObject> Stages = new(() => JObject.Parse(File.ReadAllText(Path.Combine(PaperMenu.Repo, "config/stages.json"))));

        private static StoryFile Real => StoryFile.Parse(File.ReadAllText(Path.Combine(PaperMenu.Repo, "config/story.json")));

        [Test]
        public void WhoeverSpeaksHasAPictureOfHisOwn()
        {
            var file = Real;
            var worn = new Dictionary<string, string>();
            foreach (var who in file.Scenes.SelectMany(s => s.Lines.Select(l => l.Who).Concat(new[] { s.Left, s.Right }.Where(w => w != null).Select(w => w!))).Distinct())
            {
                var picture = file.Who(who).Picture;
                Assert.IsNotNull(picture, who + " has none and would be a gem");
                Assert.IsTrue(Pictures.Value.ContainsKey(picture!.Id), who + ": there is no " + picture.Id);
                StringAssert.EndsWith("_" + who, picture!.Id, "his own");
                Assert.IsFalse(worn.ContainsKey(picture.Id), picture.Id);
                worn.Add(picture.Id, who);
                if (!PaintedGlass.IsFetched) continue;
                var image = PaintedGlass.Image.OfFile(Pictures.Value[picture.Id]);
                Assert.AreEqual(image.Wide / (float)image.High, picture.Width / (float)picture.Height, .02f, picture.Id + " is stretched");
            }
            Assert.GreaterOrEqual(worn.Count, 7);
        }

        /// <summary>In each scene of the story, at the first line and after each tap: two people, and no sign in place of one.</summary>
        [Test]
        public void NoSceneHasAGem([Values(0, 1, 2)] int glass)
        {
            var file = Real;
            foreach (var scene in file.Scenes)
            {
                using var menu = new PaperMenu(PaperMenu.Glasses[glass].Glass);
                menu.Start();
                var story = new StoryMemory(Path.Combine(Path.GetTempPath(), "speakers-" + Guid.NewGuid().ToString("N")), () => Guid.Empty, m => Assert.Fail(m));
                menu.Desk.Open(new ScenePopUp(file, new[] { scene }, story.Mine(), Pictures.Value.ContainsKey, () => { }, e => Assert.Fail(e.ToString())));
                for (var i = 0; i < scene.Lines.Count; i++)
                {
                    menu.Pass(900);
                    CollectionAssert.IsEmpty(menu.Ids.Where(id => id is "LeftSign" or "RightSign"), scene.Stage);
                    foreach (var (id, who) in new[] { ("Left", scene.Left), ("Right", scene.Right) })
                    {
                        if (who == null) continue;
                        var (box, picture) = (menu.Place(id), file.Who(who).Picture!);
                        Assert.AreEqual(picture.Id, menu.Part(id).Art);
                        var body = box.X + picture.Middle;
                        Assert.IsTrue(body > 100 && body < PaperMenu.Glasses[glass].Glass.Width - 100, $"{who} stands beside the glass in {scene.Stage}");
                        Assert.Greater(box.Bottom, menu.Place("Box").Y, "and floats in the air");
                    }
                    if (i == 1) menu.WritePieces("Story-" + scene.Stage, PaperMenu.Glasses[glass].Name);
                    menu.Tap("Anywhere");
                }
            }
        }

        /// <summary>Everybody who can be drawn, chosen, lent, or fights for the player: whole, close up, and on the card of the fight.</summary>
        [Test]
        public void EverybodyAPlayerCanMeetIsPainted()
        {
            foreach (var unit in Reachable())
            {
                foreach (var picture in new[] { Things.Figure(unit), Things.Fighter(unit), Things.Face(unit), Things.Bust(unit), Things.Head(unit), "card_" + unit })
                {
                    StringAssert.EndsWith("_" + unit, picture, unit + " would be a shadow");
                    Assert.IsTrue(Pictures.Value.ContainsKey(picture), picture);
                }
            }
        }

        internal static string[] Reachable()
        {
            string Read(string file) => File.ReadAllText(Path.Combine(PaperMenu.Repo, "config", file));
            var units = PaperMenu.Config.Tables.UnitTable.All.Select(u => u.Id).ToHashSet();
            // Every word in quotes that names a unit, in every file that gives somebody or puts him into a fight. The table of the units itself gives nobody, but for who can be chosen at the start.
            return new[] { "banners.json", "stages.json", "opening.json", "drops.json", "shop.json", "events.json", "missions.json", "money.json", "raids.json", "news.json", "player_ranks.json" }
                .SelectMany(f => JObject.Parse(Read(f)).Descendants().OfType<JValue>().Where(v => v.Type == JTokenType.String).Select(v => (string)v!)).Where(units.Contains)
                .Concat(PaperMenu.Config.Tables.UnitTable.All.Where(u => u.Starter == true).Select(u => u.Id)).Distinct().OrderBy(u => u, StringComparer.Ordinal).ToArray();
        }
    }
}
