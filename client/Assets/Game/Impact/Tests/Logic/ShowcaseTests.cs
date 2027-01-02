using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using ActionSlot = Game.Sim.ActionSlot;

namespace Game.Impact.Tests
{
    /// <summary>The painted cut-ins (rulings R88, R95): three steps, their lengths, and the band in a fight together.</summary>
    [Parallelizable(Fights.AtOnce)]
    public sealed class ShowcaseTests
    {
        private static readonly ActionSlot[] Levels = { ActionSlot.Arts, ActionSlot.TrueArts, ActionSlot.SuperArts };

        /// <summary>Read once: Look asks for it at every picture of every stage.</summary>
        private static readonly Lazy<Showcase> OfArts = new Lazy<Showcase>(() => Paintings.Shipped().Of(ActionSlot.Arts)!);

        /// <summary>One picture of a cut-in.</summary>
        private sealed class Shot
        {
            public float Ms, Size, FaceX, FaceY, Name;
            public LightBox Box;
            public bool HasFigure, HasPanel, HasFrame, HasAura;
            public LightBox Panel;
            public int Shade;
            public Piece[] Over = Array.Empty<Piece>();
        }

        private static List<Shot> Play(ActionSlot level, int phone, bool isTogether = false, Action<SheetStage>? change = null, ShowcaseBook? book = null, int hero = 0)
        {
            var stage = Bring(phone, isTogether, book);
            change?.Invoke(stage);
            stage.Show.Call(hero, level);
            return Watch(stage);
        }

        private static SheetStage Bring(int phone, bool isTogether = false, ShowcaseBook? book = null, CutInMode mode = CutInMode.Full)
        {
            var stage = new SheetStage(isTogether ? "u01 u02" : "u01", phone, isTogether, mode);
            stage.Show.Hang("u01", book ?? Paintings.AllThree());
            stage.Rest(1.2f);
            return stage;
        }

        private static List<Shot> Watch(SheetStage stage, Action<Shot>? each = null)
        {
            var shots = new List<Shot>();
            for (var i = 0; i < 60 * 6 && (stage.Show.CutIn.IsOn || i == 0); i++)
            {
                stage.Next();
                if (!stage.Show.CutIn.IsOn) break;
                shots.Add(Look(stage));
                each?.Invoke(shots[shots.Count - 1]);
            }
            return shots;
        }

        private static Shot Look(SheetStage stage)
        {
            var over = stage.Show.Over.ToArray();
            var painting = OfArts.Value;
            var hers = over.Where(p => p.Layer != null && p.Alpha > 0 && !p.IsGhost).ToArray();
            var shot = new Shot { Ms = stage.Show.CutIn.Time * 1000, Over = over, Name = stage.Show.Name.Alpha, HasAura = over.Any(p => p.Layer != null && p.IsGhost && p.Alpha > 0) };
            if (hers.Length > 0 && hers[0].Shows(out var box, out _))
                (shot.HasFigure, shot.Box, shot.Size, shot.Shade, shot.FaceX, shot.FaceY) = (true, box, hers[0].Width, hers[0].Shade & 0xffffff, hers[0].X + ((painting.FaceX - .5f) * hers[0].Width), hers[0].Y + ((painting.FaceY - .5f) * hers[0].Height));
            var panel = over[CutInShow.PanelAt];
            (shot.HasPanel, shot.Panel) = (panel.Alpha > 0, LightBox.Around(panel.X, panel.Y, panel.Width, panel.Height));
            shot.HasFrame = over.Skip(CutInShow.FrameAt).Take(CutInShow.FrameCount).Count(p => p.Alpha > .3f && p.Picture == ImpactPicture.Glow) == 2;
            return shot;
        }

        // ---- 1

        /// <summary>Arts calm on a band, trueArts the whole picture in motion, superArts first close and then wide in its own frame. On every phone.</summary>
        [Test]
        public void ThreeSteps([Values(0, 1, 2)] int phone)
        {
            var layout = new SheetStage("u01", phone).Layout;
            float wide = layout.Width, high = layout.FieldHeight;
            var (arts, whole, super) = (Play(ActionSlot.Arts, phone), Play(ActionSlot.TrueArts, phone), Play(ActionSlot.SuperArts, phone));
            float Area(LightBox b) => (b.Right - b.Left) * (b.Bottom - b.Top) / (wide * high);

            // Arts: a band and no more, she stands in it in her own colors, and hardly moves.
            var stands = arts.Where(s => s.Ms > 300 && s.Ms < 660).ToArray();
            Assert.IsTrue(stands.Length > 15 && stands.All(s => s.HasFigure && s.HasPanel && !s.HasFrame && !s.HasAura));
            Assert.Less(stands.Max(s => Area(s.Panel)), .5f, "the fight is seen above and below it");
            Assert.IsTrue(stands.All(s => s.Shade == 0xffffff && Math.Abs(s.Box.Bottom - s.Panel.Bottom) < 1), "she is cut where the band ends");
            Assert.IsTrue(stands.All(s => s.Box.Top < s.Panel.Top), "and her head comes out of it");
            Assert.Less(stands.Max(s => s.Size) / stands.Min(s => s.Size), 1.03f, "calm");

            Assert.IsTrue(arts.Where(s => s.Ms > 300 && s.HasFigure).All(s => s.Panel.Bottom - s.Panel.Top > 486), "the band closes only when she is gone: its edge never cuts her head");

            // trueArts: all of the field, much too large and red at first, then it snaps to its place and goes on growing.
            var first = whole.First(s => s.HasFigure);
            var settled = whole.Where(s => s.Ms > 500 && s.Ms < 960).ToArray();
            Assert.IsTrue(settled.All(s => s.HasFigure && Area(s.Panel) > .99f && s.HasAura && !s.HasFrame));
            Assert.That(first.Size / settled[0].Size, Is.InRange(1.3f, 1.65f));
            Assert.Less(ImpactRows.LightOf((1 << 24) | first.Shade), .3f, "in one dark color");
            Assert.IsTrue(settled.All(s => s.Shade == 0xffffff));
            Assert.Greater(settled.Last().Size / settled[0].Size, 1.03f, "in motion");
            Assert.IsTrue(whole.Any(s => s.HasFigure && s.Box.Right < wide * .8f), "an edge uncovers it");

            float Aura(Shot s) => s.Over.Where(p => p.IsGhost && p.Layer != null).Sum(p => p.Alpha);
            Assert.Less(settled.Max(Aura) - settled.Min(Aura), .03f, "the aura never blinks");

            // superArts: whole for a moment, so that one sees who it is, close, and then wide between two burning lines.
            var who = super.First(s => s.HasFigure);
            var close = super.Where(s => s.Ms > 240 && s.Ms < 500).ToArray();
            var wideOnes = super.Where(s => s.Ms > 700 && s.Ms < 1700).ToArray();
            Assert.Less(who.Ms, 110);
            Assert.IsTrue(close.All(s => s.HasFigure && s.HasFrame) && wideOnes.All(s => s.HasFigure && s.HasFrame && s.HasAura));
            Assert.Greater(close.Min(s => s.Size) / wideOnes[0].Size, 1.8f, "close");
            Assert.Less(who.Size / wideOnes[0].Size, 1.2f);
            Assert.That(close.Last().FaceX, Is.InRange(wide * .4f, wide * .6f), "and it ends at the face");
            Assert.That(close.Last().FaceY, Is.InRange(high * .3f, high * .6f));
            Assert.IsTrue(wideOnes.All(s => s.Shade == 0xffffff && s.Panel.Left > 20 && s.Panel.Right < wide - 20), "a frame of its own");

            // The steps: each covers more than the last or stands longer, and in each the face is in sight and nothing ends inside the field.
            Assert.Less(arts.Last().Ms, whole.Last().Ms);
            Assert.Less(whole.Last().Ms, super.Last().Ms);
            Assert.IsTrue(stands.All(s => s.FaceX > wide * .3f && s.FaceX < wide * .7f && s.FaceY > s.Panel.Top - 60 && s.FaceY < (s.Panel.Top + s.Panel.Bottom) / 2));
            foreach (var shot in settled.Concat(wideOnes))
            {
                Assert.That(shot.FaceX, Is.InRange(wide * .3f, wide * .7f));
                Assert.That(shot.FaceY, Is.InRange(high * .1f, high * .5f));
            }
            foreach (var shot in settled.Concat(wideOnes)) Assert.IsTrue(Covers(shot), $"{shot.Ms}: the painting fills its place");
        }

        /// <summary>From edge to edge, and down to the bar of the name, behind which it ends: with the legs going on below, the bar cut her (T-264, both judges).</summary>
        private static bool Covers(Shot s) => s.Box.Left <= s.Panel.Left + .01f && s.Box.Right >= s.Panel.Right - .01f && s.Box.Top <= s.Panel.Top + .01f && Math.Abs(s.Box.Bottom - s.Over[CutInShow.BandAt].Y) < 1 && s.Over[CutInShow.BandAt].Alpha > .99f;

        /// <summary>Four layers never go farther against each other than their drawings bear, and none shows its edge.</summary>
        [Test]
        public void LayersStayWithinTheirDrawing([Values(0, 1, 2)] int phone)
        {
            var all = JObject.Parse(Paintings.Json);
            var one = (JObject)all["arts"]!["layers"]![0]!;
            float[] moves = { 0, 30f / 2048, 10f / 2048, 10f / 2048 };
            all["true"] = new JObject { ["face"] = all["arts"]!["face"]!.DeepClone(), ["layers"] = new JArray(moves.Select((m, i) => { var l = (JObject)one.DeepClone(); (l["file"], l["moves"]) = ("layer_" + i, m); return l; })) };
            all["super"] = all["true"]!.DeepClone();
            var book = ShowcaseBook.Read(all.ToString(), "u01");
            foreach (var level in new[] { ActionSlot.TrueArts, ActionSlot.SuperArts })
            {
                float least = 0, most = 0;
                foreach (var shot in Play(level, phone, book: book))
                {
                    var layers = shot.Over.Where(p => p.Layer != null && !p.IsGhost && p.Alpha > 0).ToArray();
                    if (layers.Length == 0) continue;
                    CollectionAssert.AreEqual(new[] { "layer_0", "layer_1", "layer_2", "layer_3" }, layers.Select(l => l.Layer!.File), "from the back to the front");
                    for (var i = 1; i < 4; i++) Assert.LessOrEqual(Math.Abs(layers[i].X - layers[i - 1].X), (moves[i] * layers[i].Width) + .01f);
                    if (shot.HasPanel && shot.Ms > 600 && shot.Box.Right >= shot.Panel.Right - .01f)
                        foreach (var layer in layers) Assert.IsTrue(layer.X - (layer.Width / 2) <= shot.Panel.Left && layer.X + (layer.Width / 2) >= shot.Panel.Right, "no edge of a layer is seen");
                    var apart = (layers[3].X - layers[0].X) / layers[0].Width;
                    (least, most) = (Math.Min(least, apart), Math.Max(most, apart));
                }
                Assert.Greater(most - least, .01f, "they do move");
            }
        }

        // ---- 2

        [Test]
        public void Lengths()
        {
            var lengths = Fights.Config.Combat.CutIn;
            foreach (var level in Levels)
            {
                float whole = lengths.Of(level), still = Fights.Config.Impact!.CutIns.Of(level).StillMs;
                Assert.AreEqual(whole + still, Held(level, CutInMode.Full), 45, level + ": as long as the config says");
                Assert.AreEqual((whole + still) / 2, Held(level, CutInMode.Short), 45, level + ": half");
                Assert.AreEqual(0, Held(level, CutInMode.Off), level + ": off");
                // A short one is a whole one in less time: she comes, stands in her own colors, and goes.
                var stage = Bring(0, mode: CutInMode.Short);
                stage.Show.Call(0, level);
                var shots = Watch(stage);
                Assert.Greater(shots.Count(s => s.HasFigure && s.Shade == 0xffffff && s.Panel.Bottom - s.Panel.Top > 400) * SheetStage.Picture * 1000, whole * .12f, level + ": seen");
                Assert.LessOrEqual(shots.Last(s => s.HasPanel).Ms, (whole / 2) + 20);

                if (level == ActionSlot.Arts) Assert.IsFalse(shots.Any(s => s.Ms > 175 && s.Ms < 260 && s.HasAura), "she stands in half of the time too");

                // A tap ends it, whenever it comes, and it leaves on its way.
                foreach (var at in new[] { .02f, .1f, .2f, .3f, .5f, .75f })
                {
                    stage = Bring(0);
                    stage.Show.Call(0, level);
                    if (at * 1000 > whole) continue;
                    stage.Rest(at);
                    stage.Show.EndCutIn();
                    var left = 0f;
                    for (; stage.Fight.Clock.IsHeld; left += SheetStage.Picture * 1000) stage.Next();
                    Assert.LessOrEqual(left, Fights.Config.Impact!.CutIns.Of(level).ExitMs + 40, $"{level} at {at}");
                    // When so much changed in this second that its going would be one flash too many, the gate keeps its picture until there is room (R85).
                    var stays = 0f;
                    for (; stage.Show.Over.Any(p => p.Alpha > 0); stays += SheetStage.Picture) stage.Next();
                    Assert.Less(stays, stage.Show.HeldBack[(int)LightSheet.CutIn] > 0 ? .4f : .01f, $"{level} at {at}: nothing of it stays");
                }
            }

            float Held(ActionSlot level, CutInMode mode)
            {
                var stage = Bring(0, mode: mode);
                stage.Show.Call(0, level);
                var held = 0f;
                for (; stage.Fight.Clock.IsHeld; held += SheetStage.Picture * 1000) stage.Next();
                return held;
            }
        }

        /// <summary>Twice in a row, on the last picture, while a page is open, when nothing runs, and when another one waits: a tap is never too much.</summary>
        [Test]
        public void TapsAtOddMoments()
        {
            var stage = Bring(0);
            stage.Show.EndCutIn();
            Assert.IsFalse(stage.Show.CutIn.IsOn);
            stage.Show.Call(0, ActionSlot.SuperArts);
            stage.Rest(.8f);
            stage.Fight.Clock.Set(Hold.Player, true);
            stage.Show.EndCutIn();
            stage.Fight.Clock.Set(Hold.Player, false);
            stage.Rest(.5f);
            Assert.IsTrue(stage.Show.CutIn.IsOn, "a finger on a page is none for it");
            var left = 0f;
            for (; stage.Show.CutIn.IsOn; left += SheetStage.Picture)
            {
                stage.Show.EndCutIn(); // a finger that drums must not hold it
                stage.Next();
            }
            Assert.Less(left, .25f);

            // The next one that waits has its turn.
            stage = Bring(0);
            stage.Show.Call(0, ActionSlot.Arts);
            stage.Rest(.2f);
            stage.Show.Call(0, ActionSlot.TrueArts);
            stage.Next();
            stage.Show.EndCutIn();
            stage.Rest(.1f);
            Assert.AreEqual(ActionSlot.TrueArts, stage.Show.CutIn.Level);
            Assert.IsTrue(stage.Fight.Clock.IsHeld);
        }

        // ---- 3

        /// <summary>Nothing waits there, so only the band comes, over all heads: no figure, no number of a hit and no blow is behind it.</summary>
        [Test]
        public void Together([Values(0, 1, 2)] int phone, [Values(1, 2, 3)] int ability)
        {
            var stage = Bring(phone, true);
            var (tap, _) = SheetStage.Abilities[ability];
            stage.Tap(0, tap);
            int hits = 0, seen = 0;
            stage.Fight.Ticked += () => hits += Enumerable.Range(0, stage.Fight.Events.Count).Count(i => stage.Fight.Events[i].Type == BattleEventType.Hit);
            for (var i = 0; i < 60 * 4; i++)
            {
                stage.Next();
                Assert.IsFalse(stage.Fight.Clock.IsHeld, "nothing stops");
                if (!stage.Show.CutIn.IsOn) continue;
                var lowest = stage.Show.Over.Where(p => p.Alpha > 0 && p.Picture != ImpactPicture.Shard).Select(FootOf).DefaultIfEmpty(0).Max();
                if (stage.Show.Over.Any(p => p.Alpha > 0 && p.Layer != null)) seen++;
                foreach (var figure in stage.Fight.Figures.Where(f => f.Unit.Present))
                    Assert.LessOrEqual(lowest, stage.Fight.PlaceOnGlass(stage.Layout, figure).HeadY - 119, $"{figure.Id} at {i}: his numbers, too");
                Assert.IsTrue(stage.Show.Name.Alpha <= 0 || stage.Show.Name.Y < lowest);
            }
            Assert.Greater(seen, 30, "the band is there");
            Assert.Greater(hits, 0);

            static float FootOf(Piece p) => p.Layer != null ? (p.Shows(out var box, out _) ? box.Bottom : 0) : p.Y + (p.Height / 2);
        }

        /// <summary>Of somebody else's Arts only the name comes, painting or not.</summary>
        [Test]
        public void TheOthersSayOnlyTheirNames()
        {
            var stage = Bring(0, true);
            stage.Show.Hang("u02", ShowcaseBook.Read(Paintings.Json.Replace("u01\",", "u02\","), "u02"));
            stage.Show.Call(1, ActionSlot.Arts);
            var shots = Watch(stage, shot => Assert.IsTrue(shot.Name <= 0 || stage.Show.Name.Y > stage.Layout.FieldHeight / 2, "in the bar at the foot, as ever"));
            Assert.IsTrue(shots.Any(s => s.Name > .9f));
            Assert.IsFalse(shots.Any(s => s.HasFigure || s.HasPanel));
        }

        /// <summary>Whoever lies there takes no hits, so nothing of him needs to be seen: the band may stand where he falls out of it.</summary>
        [Test]
        public void TheDeadLeaveRoom()
        {
            float Foot(bool isDead)
            {
                var stage = new SheetStage("u01 u02", 0, true, CutInMode.Full);
                stage.Show.Hang("u01", Paintings.AllThree());
                stage.Rest(1.2f);
                var highest = stage.Fight.Figures.Where(f => f.Unit.Present).OrderBy(f => stage.Fight.PlaceOnGlass(stage.Layout, f).HeadY).First();
                if (isDead) highest.Unit.Alive = false;
                stage.Show.Call(0, ActionSlot.Arts);
                stage.Rest(.4f);
                return stage.Show.Over[CutInShow.PanelAt].Height;
            }
            Assert.Greater(Foot(true), Foot(false) + 1);
        }

        /// <summary>A tap on my glass is none for the name of somebody else.</summary>
        [Test]
        public void ATapLeavesTheNamesOfOthers()
        {
            var stage = Bring(0, true);
            stage.Show.Call(1, ActionSlot.Arts);
            stage.Rest(.3f);
            stage.Show.EndCutIn();
            stage.Rest(.2f);
            Assert.IsTrue(stage.Show.CutIn.IsOn && stage.Show.Name.Alpha > .9f);
        }

        /// <summary>What is cut away is cut away at the right end: textures begin at the bottom, the glass at the top.</summary>
        [Test]
        public void ThePartThatIsSeen()
        {
            var piece = new Piece { X = 500, Y = 400, Width = 400, Height = 400, Within = new LightBox(350, 0, 2000, 300) };
            Assert.IsTrue(piece.Shows(out var box, out var part));
            Assert.AreEqual((350f, 200f, 700f, 300f), (box.Left, box.Top, box.Right, box.Bottom));
            Assert.AreEqual((.125f, .75f, .875f, .25f), (part.U, part.V, part.Wide, part.High), "the uppermost quarter");
            piece.Within = new LightBox(0, 0, 2000, 200);
            Assert.IsFalse(piece.Shows(out _, out _));
        }

        /// <summary>A face far to one side is still where one looks first, and the painting still fills its place.</summary>
        [Test]
        public void TheFaceIsFoundWhereverItIs([Values(.3f, .7f)] float x)
        {
            var all = JObject.Parse(Paintings.Json);
            all["super"] = all["arts"]!.DeepClone();
            all["super"]!["face"]![0] = x;
            var shots = Play(ActionSlot.SuperArts, 0, book: ShowcaseBook.Read(all.ToString(), "u01"));
            const float wide = 1080;
            float At(Shot s) => s.Over[CutInShow.PaintAt].X + ((x - .5f) * s.Size);
            Assert.That(At(shots.Last(s => s.Ms < 500)), Is.InRange(wide * .45f, wide * .55f), "the close look ends there");
            Assert.IsTrue(shots.Where(s => s.Ms > 700 && s.Ms < 1700).All(s => Covers(s) && (At(s) < wide / 2) == (x < .5f)));
        }

        /// <summary>An enemy who reaches to the top of the field leaves no room: then only nothing comes, and not a band before his face.</summary>
        [Test]
        public void NoRoomOverTheHeads()
        {
            var stage = Bring(0, true);
            var over = new Piece[CutInShow.Pieces];
            WordPlace name = default, level = default;
            foreach (var clear in new[] { -50f, 0, ShowcaseShow.LeastBand - 1 })
            {
                ShowcaseShow.Draw(over, ref name, ref level, 400, 800, ActionSlot.Arts, Fights.Config.Impact!.CutIns.Arts, Paintings.Shipped().Of(ActionSlot.Arts)!, "element_fire", "element_fire", true, true, false, false, false, 1, clear, stage.Layout);
                Assert.IsTrue(over.All(p => !(p.Alpha > 0)) && !(name.Alpha > 0), clear.ToString());
            }
        }

        // ---- What is not there, and what is wrong

        /// <summary>
        /// A hero without any painting has the very cut-in of before there were some. A step without its own had that too until T-264: the gray stand-in, which nobody may meet any more (R120).
        /// Now it has the picture of the Arts.
        /// </summary>
        [Test]
        public void WhereNoPaintingIsAllStaysAsItWas()
        {
            foreach (var level in Levels)
            {
                var hasOne = Paintings.Shipped().Of(level) != null;
                Assert.IsTrue(hasOne, "three paintings of her own (T-263)");
                var (with, without) = (new SheetStage("u01", 0, mode: CutInMode.Full), new SheetStage("u01", 0, mode: CutInMode.Full));
                with.Show.Hang("u01", Paintings.Shipped());
                without.Show.Hang("u02", Paintings.AllThree());
                foreach (var stage in new[] { with, without })
                {
                    stage.Rest(1);
                    stage.Show.Call(0, level);
                }
                var (isSame, painted) = (true, 0);
                for (var i = 0; i < 150; i++)
                {
                    with.Next();
                    without.Next();
                    Assert.IsFalse(without.Show.Over.Any(p => p.Layer != null && p.Alpha > 0));
                    isSame &= with.Show.Over.SequenceEqual(without.Show.Over);
                    painted += with.Show.Over.Any(p => p.Layer != null && p.Alpha > .5f) ? 1 : 0;
                }
                Assert.IsFalse(isSame, level.ToString());
                Assert.Greater(painted, 20, level.ToString());
            }
        }

        [TestCase("{", "is not JSON")]
        [TestCase("{\"unit\":\"u02\"}", "'unit' must be 'u01'")]
        [TestCase("{\"unit\":\"u01\",\"ultra\":{}}", "nobody knows 'ultra'")]
        [TestCase("{\"unit\":\"u01\",\"arts\":[]}", "must be an object")]
        [TestCase("{\"unit\":\"u01\",\"arts\":{\"face\":[1],\"layers\":[]}}", "two numbers")]
        [TestCase("{\"unit\":\"u01\",\"arts\":{\"face\":[0.5,0.2],\"layers\":[]}}", "1 to 4")]
        [TestCase("{\"unit\":\"u01\",\"arts\":{\"face\":[0.5,1.2],\"layers\":[{}]}}", "from 0 to 1")]
        [TestCase("{\"unit\":\"u01\",\"arts\":{\"face\":[0.5,0.2],\"layers\":[{\"from\":\"x\"}]}}", "'file' must be a text")]
        [TestCase("{\"unit\":\"u01\",\"arts\":{\"face\":[0.5,0.2],\"layers\":[{\"file\":\"../a\"}]}}", "without a folder")]
        [TestCase("{\"unit\":\"u01\",\"arts\":{\"face\":[0.5,0.2],\"layers\":[{\"file\":\"a\",\"from\":\"b\",\"light\":\"00\"}]}}", "must be 1024 digits")]
        public void AWrongFileSaysWhatIsWrong(string json, string what) =>
            StringAssert.Contains(what, Assert.Throws<FormatException>(() => ShowcaseBook.Read(json, "u01"))!.Message);

        [Test]
        public void AMissingPictureTakesOnlyItsStep()
        {
            var all = JObject.Parse(Paintings.Json);
            all["true"] = all["arts"]!.DeepClone();
            all["true"]!["layers"]![0]!["file"] = "not_there";
            all.Remove("super"); // a book of two steps, whatever is shipped
            var book = ShowcaseBook.Read(all.ToString(), "u01");
            CollectionAssert.AreEquivalent(new[] { "showcase_arts_figure", "not_there" }, book.Files);
            book.Without("not_there");
            Assert.IsNull(book.Of(ActionSlot.TrueArts));
            Assert.IsNotNull(book.Of(ActionSlot.Arts));
            var layers = new List<ShowcaseLayer>();
            book.Hold("showcase_arts_figure", layers.Add);
            CollectionAssert.AreEqual(book.Of(ActionSlot.Arts)!.Layers, layers);
        }

        /// <summary>Whatever is shipped comes from an approved picture and never from one that the person has refused, and it is there.</summary>
        [Test]
        public void OnlyApprovedPaintingsAreShipped()
        {
            foreach (var file in Directory.GetFiles(Path.Combine(Fights.Project, "client/Assets/Art/Units"), ShowcaseBook.FileName, SearchOption.AllDirectories))
            {
                var unit = Path.GetFileName(Path.GetDirectoryName(file)!);
                var json = File.ReadAllText(file);
                foreach (var name in ShowcaseBook.Read(json, unit).Files) Assert.IsTrue(File.Exists(Path.Combine(Path.GetDirectoryName(file)!, name + ".png")), name);
                foreach (var from in JObject.Parse(json).Descendants().OfType<JProperty>().Where(p => p.Name == "from").Select(p => (string)p.Value!))
                {
                    Assert.IsTrue(File.Exists(Path.Combine(Fights.Project, from)), from);
                    foreach (var refused in Enumerable.Range(2, 8).Select(n => $"showcase_super_{n}/").Concat(new[] { "showcase_super/", "showcase_super_layer", "showcase_super_10/level-0-1", "showcase_super_10/level-0-2", "showcase_true_3", "showcase_true_layer" })) StringAssert.DoesNotContain(refused, from, "refused by R95 and R96");
                }
            }
        }

        // ---- R85 and R87 hold for paintings too

        /// <summary>Alone the gate lets every one of them through whole: nothing is taken away, nothing stands still, on every phone and with fewer flashes too.</summary>
        [Test]
        public void TheGateLetsThemThrough([Values(0, 1, 2)] int phone, [Values] bool isCalm)
        {
            foreach (var level in Levels)
                foreach (var isTogether in new[] { false, true })
                {
                    var stage = Bring(phone, isTogether);
                    stage.Show.ReducedFlashes = isCalm;
                    stage.Show.Call(0, level);
                    var brightest = 0f;
                    var (held, before) = ("", 0);
                    var shots = Watch(stage, shot =>
                    {
                        if (stage.Show.HeldBack[(int)LightSheet.CutIn] is var now && now > before) held += $" {shot.Ms:0}"; before = now;
                        var map = new LightMap();
                        map.Fit(stage.Layout.Width, stage.Layout.FieldHeight);
                        foreach (var piece in shot.Over) LightPainter.Lay(map, piece);
                        brightest = Math.Max(brightest, map.Adds.Count(a => a > LightLimits.NearlyWhite) / (float)LightGate.Places);
                    });
                    var what = $"{level} {phone} together {isTogether}";
                    Assert.AreEqual(0, stage.Show.HeldBack[(int)LightSheet.CutIn], what + " at" + held);
                    Assert.IsTrue(shots.Any(s => s.HasFigure && s.HasPanel), what);
                    Assert.Less(brightest, .05f, what + ": never a white screen");
                }
        }

        /// <summary>The same as a player has it: she is tapped, and what burns at her feet shines beside her cut-in, whenever the tap comes.</summary>
        [Test]
        public void TheGateLetsThemThroughInAFight([Values(0, 1, 2)] int phone, [Values(1, 2, 3)] int ability, [Values(.3f, .5f, 1.7f)] float after)
        {
            var stage = new SheetStage("u01", phone, mode: CutInMode.Full);
            stage.Show.Hang("u01", Paintings.AllThree());
            stage.Rest(after);
            stage.Tap(0, SheetStage.Abilities[ability].Tap);
            stage.Until(() => stage.Show.CutIn.IsOn);
            var (held, before) = ("", 0);
            var shots = Watch(stage, shot =>
            {
                if (stage.Show.HeldBack[(int)LightSheet.CutIn] is var now && now > before) held += $" {shot.Ms:0}";
                before = now;
            });
            Assert.AreEqual(0, stage.Show.HeldBack[(int)LightSheet.CutIn], "at" + held);
            float ends = Fights.Config.Combat.CutIn.Of(Levels[ability - 1]);
            Assert.IsTrue(shots.Where(s => s.Ms > 100 && s.Ms < ends - 20).All(s => s.HasPanel), "from the first picture to the last");
            Assert.IsTrue(shots.Where(s => s.Ms > 100 && s.Ms < ends - (ability == 1 ? 80 : 20)).All(s => s.HasFigure), "in the Arts she fades on the band before it closes");
        }

#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
        /// <summary>Another cut-in ran just before hers, closes still, or hers comes twice: she never stands over the bare field, and nothing that is half open or half closed stays. If there is no room for her yet, she comes a little later, whole and at once.</summary>
        [Test]
        public void RightAfterAnotherOne([Values(0, 1, 2)] int phone, [Values(1, 2, 3)] int ability, [Values(1, 2, 3)] int before, [Values] bool isHers)
        {
            var wrong = new List<string>();
            foreach (var gap in new[] { 0, .05f, .1f, .2f, .3f, .4f, .5f, .6f, .7f, .8f, .9f, 1 })
            {
                var stage = new SheetStage("u01 u02", phone, mode: CutInMode.Full);
                stage.Show.Hang("u01", Paintings.AllThree());
                stage.Rest(1.2f);
                stage.Show.Call(isHers ? 0 : 1, Levels[before - 1]);
                if (gap > 0) stage.Until(() => !stage.Show.CutIn.IsOn || !stage.Fight.Clock.IsHeld);
                stage.Rest(gap);
                stage.Show.Call(0, Levels[ability - 1]);
                if (gap == 0) stage.Until(() => stage.Show.CutIn.Unit == 0 && stage.Show.CutIn.Level == Levels[ability - 1] || !stage.Show.CutIn.IsOn);
                int bare = 0, seen = 0, half = 0, longest = 0;
                Watch(stage, shot =>
                {
                    if (stage.Show.CutIn.Unit != 0 || stage.Show.CutIn.Level != Levels[ability - 1]) return;
                    var isWhole = shot.HasPanel && IsWhole(shot, stage, ability);
                    if (shot.HasFigure && !shot.HasPanel) bare++;
                    if (shot.HasFigure && isWhole) seen++;
                    half = shot.HasPanel && !isWhole ? half + 1 : 0;
                    longest = Math.Max(longest, half);
                });
                // It opens within 130 ms and closes within 200: 8 and 12 pictures.
                if (bare > 0 || longest > 13 || seen < 20) wrong.Add($"gap {gap}: bare {bare} half {longest} seen {seen}");
            }
            Assert.IsEmpty(wrong, string.Join("; ", wrong));
        }

        /// <summary>
        /// Something else has flashed a few times, on a part of the field or all of it, and ended so many pictures ago, or it flashes while she stands there. Then the gate refuses some of what she
        /// wants to do. She waits, or stands still, but she never loses her panel, and nothing half open stays.
        /// </summary>
        [Test]
        public void ARefusedPaintingKeepsItsParts([Values(1, 2, 3)] int ability, [Values(1, 2, 3, 4)] int flashes, [Values(1, .5f)] float share)
        {
            int held = 0, both = 0;
            for (var quiet = -18; quiet <= 60; quiet += 3)
            {
                var stage = Bring(0);
                for (var i = 0; i < flashes * 6 && quiet >= 0; i++) Flash(i);
                stage.Rest(Math.Max(0, quiet) * SheetStage.Picture);
                stage.Show.Call(0, Levels[ability - 1]);
                int half = 0, longest = 0;
                for (var i = 0; stage.Show.CutIn.IsOn; i++)
                {
                    if (quiet < 0 && i >= -quiet && i < -quiet + (flashes * 6) && i > 13) Flash(i + quiet);
                    else stage.Next();
                    var shot = Look(stage);
                    Assert.IsTrue(shot.HasPanel || !shot.HasFigure, $"{quiet}: at {shot.Ms}");
                    if (shot.HasPanel) both++;
                    half = shot.HasPanel && !IsWhole(shot, stage, ability) ? half + 1 : 0;
                    longest = Math.Max(longest, half);
                }
                Assert.LessOrEqual(longest, 13, $"{quiet}: nothing half open stays");
                held += stage.Show.HeldBack[(int)LightSheet.CutIn];

                void Flash(int i)
                {
                    var map = stage.Fight.Gate.Paint(LightSheet.Words);
                    if (i % 6 < 3) map.Lay(new LightBox(0, stage.Layout.FieldHeight * (1 - share), stage.Layout.Width, stage.Layout.FieldHeight), 1, .5f);
                    stage.Fight.Gate.Shows();
                    stage.Next();
                }
            }
            if (flashes > 1) Assert.Greater(held, 0, "it was refused");
            Assert.Greater(both, 0);
        }
#endif

        /// <summary>Its panel is as large as it gets.</summary>
        private static bool IsWhole(Shot shot, SheetStage stage, int ability) =>
            shot.Panel.Bottom - shot.Panel.Top > (ability == 1 ? CutInShow.PanelTop - CutInShow.PanelFoot : stage.Layout.FieldHeight) - 6 && shot.Panel.Right - shot.Panel.Left > stage.Layout.Width - (ability == 3 ? 106 : 6);

        /// <summary>One after the other, as fast as a finger can, on every ground: never too many flashes on a large part of the glass (WCAG 2.3.1).</summary>
        [Test]
        public void NoFlashLimitIsBroken([Values(CutInMode.Full, CutInMode.Short)] CutInMode mode, [Values(1, 2, 3, 4)] int seed)
        {
            var grounds = new float?[] { null, .2f, .5f, 1 };
            var fight = Fights.Start((ulong)seed);
            var screen = new WholeScreen(fight, false, grounds, new SeenCutIns(null, _ => { }) { Mode = mode }).WithSheets().WithPaintings();
            var hero = fight.Figures.First(f => f.Id == "u01").Unit.Index;
            for (var i = 0; i < 60 * 14; i++)
            {
                if (i % (20 + (seed * 13)) == 0) screen.Show.Call(hero, Levels[i / 20 % 3]);
                if (seed > 2 && i % 29 == 0) screen.Show.EndCutIn();
                screen.Next();
            }
            for (var g = 0; g < grounds.Length; g++) Assert.Less(screen.LargestThrice(g).Area, WholeScreen.LargeArea, $"ground {g} at {screen.LargestThrice(g).At}");
            Assert.LessOrEqual(screen.MostBegan, 3, screen.WhichBegan);
        }

        /// <summary>Law 3: with paintings, without them, tapped away or not, the fight ends the same.</summary>
        [Test]
        public void TheFightStaysTheSame()
        {
            var hashes = new HashSet<ulong>();
            foreach (var how in new[] { 0, 1, 2 })
            {
                var fight = Fights.Start(5);
                var stage = Stage.Of(fight);
                if (how > 0) stage.Show.Hang("u01", Paintings.AllThree());
                for (var i = 0; fight.State.Tick < 900 && !fight.IsOver && i < 60 * 200; i++)
                {
                    if (how == 2 && i % 7 == 0) stage.Show.EndCutIn();
                    stage.Next();
                }
                hashes.Add(fight.Hash);
            }
            Assert.AreEqual(1, hashes.Count);
        }
    }
}
