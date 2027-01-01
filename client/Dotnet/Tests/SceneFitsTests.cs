using System;
using System.IO;
using System.Linq;
using Game.Impact.Tests;
using Game.Menu.Tests;
using Game.Story;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>T-267: Dorrin's shield and fist left the glass, and Kaeda stood on the shield. Everybody of chapter 1 lies whole on the glass above the waist, and in no scene of the story is a face covered.</summary>
    public sealed class SceneFitsTests
    {
        /// <summary>The face in the picture as shares of it: left, top, right, bottom. Read off the pictures.</summary>
        private static (float, float, float, float) FaceOf(string who) => who switch
        {
            "u01" => (.43f, .06f, .56f, .16f),
            "u02" => (.40f, .29f, .50f, .37f),
            "u05" => (.46f, .20f, .56f, .28f),
            "u07" => (.57f, .08f, .65f, .20f),
            "gorvane" => (.32f, .14f, .43f, .25f),
            "maelis" => (.37f, .05f, .52f, .17f),
            "harrec" => (.24f, .12f, .37f, .29f),
            _ => throw new ArgumentOutOfRangeException(nameof(who), who, "say where the face is"),
        };

        private static StoryFile Real => StoryFile.Parse(File.ReadAllText(Path.Combine(PaperMenu.Repo, "config/story.json")));

        private static string[] Every => Real.Scenes.Select(s => s.Id).ToArray();

        [TestCaseSource(nameof(Every))]
        public void WholeAndNoFaceCovered(string id)
        {
            if (!PaintedGlass.IsFetched) Assert.Ignore("the pictures are not fetched here");
            var file = Real;
            var scene = file.Scenes.Single(s => s.Id == id);
            var stage = scene.Stage;
            foreach (var (name, glass) in NewPlayerPicturesTests.Glasses)
            {
                using var menu = new PaperMenu(glass);
                menu.Start();
                var story = new StoryMemory(Path.Combine(Path.GetTempPath(), "fits-" + Guid.NewGuid().ToString("N")), () => Guid.Empty, m => Assert.Fail(m));
                menu.Desk.Open(new ScenePopUp(file, new[] { scene }, story.Mine(), _ => true, () => { }, e => Assert.Fail(e.ToString())));
                menu.Pass(900);
                menu.WritePieces("T267-story-" + stage, name);
                var people = new[] { (Id: "Left", Who: scene.Left!), (Id: "Right", Who: scene.Right!) }
                    .Select(p => (p.Who, Box: menu.Place(p.Id), Order: menu.Pieces.ToList().FindIndex(q => q.Id == p.Id), Image: PaintedGlass.Image.OfFile(Directory.GetFiles(Path.Combine(PaperMenu.Repo, "client/Assets"), file.Who(p.Who).Picture!.Id + ".png", SearchOption.AllDirectories).Single()))).ToArray();
                var boxTop = menu.Place("Name").Y;
                foreach (var (who, box, order, image) in people)
                {
                    var p = file.Who(who).Picture!;
                    var share = box.Width / p.Width;
                    // Not yet whole: Oriel, who comes in chapter 2, loses a wing of her staff. The giants are larger than the glass, and beside one the hero keeps his place.
                    var stays = !(scene.LeftMayLeave && who == scene.Left);
                    if (stays && p.From is { } from) Assert.GreaterOrEqual(box.X + from * share, 0, $"{who} in {stage} on {name}");
                    if (stays && p.To is { } to) Assert.LessOrEqual(box.X + to * share, glass.Width, $"{who} in {stage} on {name}");
                    Assert.Greater(box.Bottom, menu.Place("Box").Y, $"{who} in {stage} on {name} floats");
                    // Nobody who is drawn later lies on the face.
                    var (l, t, r, b) = FaceOf(who);
                    Assert.Greater(box.Y + t * box.Height, menu.Place("AllPlate").Bottom, $"{who} in {stage} on {name}: the face is under the buttons");
                    var other = people.Single(q => q.Who != who);
                    Assert.Less(box.Y + b * box.Height, boxTop, who + ": the name lies on the face");
                    if (other.Order < order) continue;
                    for (var fx = l; fx <= r; fx += .01f)
                        for (var fy = t; fy <= b; fy += .01f)
                        {
                            var (x, y) = (box.X + fx * box.Width, box.Y + fy * box.Height);
                            var (ox, oy) = ((x - other.Box.X) / other.Box.Width, (y - other.Box.Y) / other.Box.Height);
                            if (ox < 0 || oy < 0 || ox >= 1 || oy >= 1) continue;
                            Assert.Less(other.Image.Pixel((int)(ox * other.Image.Wide), (int)(oy * other.Image.High)).Alpha, .25f, $"{other.Who} lies on the face of {who} in {stage} on {name}");
                        }
                }
            }
        }
    }
}
