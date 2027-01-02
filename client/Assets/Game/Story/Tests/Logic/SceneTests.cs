using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Game.BattleView;
using Game.Menu;
using Game.Menu.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;
using TextIds = Game.Story.TextIds;

namespace Game.Story.Tests
{
    /// <summary>Two heroes speak before a fight, and the player can always go on.</summary>
    public sealed class SceneTests
    {
        private const string Stage = "s1_4", First = "I know this gate.", Skip = MenuFrame.Close;

        private readonly List<string> _reports = new List<string>();
        private readonly List<FightOrder> _fights = new List<FightOrder>();
        private readonly HashSet<string> _missing = new HashSet<string>();
        private string _folder = "";
        private Guid _who;
        private PaperMenu _menu = null!;
        private QuestCalls _calls = null!;
        private Action<MenuDesk, MenuPage, string?>? _scenes;
        private Func<MenuDesk, string, Action?>? _again;
        private Func<FightOrder, bool> _open = null!;

        private static string Real => File.ReadAllText(Path.Combine(PaperMenu.Repo, "config/story.json"));

        [SetUp]
        public void NewPhone()
        {
            (_scenes, _again, _open) = (QuestPlaces.Scenes, QuestPlaces.ReadAgain, QuestFight.Open);
            _folder = Path.Combine(Path.GetTempPath(), "story-" + Guid.NewGuid().ToString("N"));
            _who = Guid.NewGuid();
            _reports.Clear();
            _missing.Clear();
            _fights.Clear();
            QuestFight.Open = order =>
            {
                _fights.Add(order);
                return true;
            };
            NewMenu();
            NewApp();
        }

        [TearDown]
        public void ThrowAway()
        {
            (QuestPlaces.Scenes, QuestPlaces.ReadAgain, QuestFight.Open) = (_scenes, _again, _open); // in Unity the real ones come back
            _menu.Dispose();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        /// <summary>A server where 1-4 is open and was not won.</summary>
        private void NewMenu()
        {
            _menu = new PaperMenu(QuestPlaces.All().ToArray());
            _calls = new QuestCalls(_menu.Player, PaperMenu.Config);
            _menu.Player.Energy.Points = 100;
            Won(false);
        }

        private void Won(bool won) => _menu.Player.Progress.Stages.Single(s => s.Id == Stage).Won = won;

        /// <summary>The app is started: what it knew is gone, what lies on the phone is there.</summary>
        private void NewApp(string? file = null, Func<Task<string>>? read = null)
        {
            var scenes = new StageScenes(read ?? (() => Task.FromResult(file ?? Real)), new StoryMemory(_folder, () => _who, _reports.Add), id => !_missing.Contains(id), e => _reports.Add(e.Message));
            (QuestPlaces.Scenes, QuestPlaces.ReadAgain) = (scenes.Tick, scenes.ReadAgain);
        }

        private void Prepare(string stage = Stage)
        {
            _menu.Start();
            Assert.IsTrue(_menu.Desk.Go(new PreparePage(stage)));
            _menu.Pass(1500);
        }

        /// <summary>The team stands, he taps Battle, and the scene is there.</summary>
        private void Tell(string stage = Stage)
        {
            Prepare(stage);
            Assert.IsFalse(Speaks, "first the team, then the story");
            Tap(MenuFrame.Main);
        }

        /// <summary>That fight is over, and nobody won it: the page with Battle is as before.</summary>
        private void Over()
        {
            if (QuestFight.Now is { } now) QuestFight.Ended(now.Token);
            _calls.Battle = null;
            _fights.Clear();
            _menu.ComeBack();
            _menu.Pass(900);
        }

        private void Tap(string id)
        {
            Assert.IsTrue(_menu.Tap(id), id + " takes no tap; there are " + string.Join(", ", _menu.Ids));
            _menu.Pass(900);
        }

        private bool Speaks => _menu.Has("Words");

        /// <summary>Another file: one speaker, and he has no picture.</summary>
        private static string With(params string[] scenes) => "{\"speakers\":[{\"id\":\"u01\",\"element\":\"fire\"}],\"scenes\":[" + string.Join(",", scenes) + "]}";

        /// <summary>The lines of one scene, all said by u01: words that are there, by their number in the real one.</summary>
        private static string One(string stage, string when, params int[] lines) => "{\"stage\":\"" + stage + "\",\"when\":\"" + when + "\",\"right\":\"u01\",\"lines\":["
            + string.Join(",", lines.Select(n => "{\"who\":\"u01\",\"text\":\"story.s1_4.before." + n + "\"}")) + "]}";

        /// <summary>Each tap is the next line, however fast somebody taps: none is taken for the second tap of a quick finger (T-281).</summary>
        [Test]
        public void EachQuickTapIsTheNextLine([Values(3, 6, 10)] int eachSecond)
        {
            Tell();
            var lines = StoryFile.Parse(Real).Scenes.Single(s => s.Stage == Stage).Lines;
            for (var i = 0; i < lines.Count; i++)
            {
                Assert.AreEqual(PaperMenu.Words.Text(lines[i].Text), _menu.Part("Words").Text);
                Assert.IsTrue(_menu.Hurry("Anywhere"), "line " + i);
                _menu.Pass(1000f / eachSecond);
            }
            _menu.Pass(500);
            Assert.IsFalse(Speaks);
        }

        [Test]
        public void FromData()
        {
            Tell();
            var file = StoryFile.Parse(Real);
            var scene = file.Scenes.Single(s => s.Stage == Stage);
            for (var i = 0; i < scene.Lines.Count; i++)
            {
                var left = scene.Lines[i].Who == scene.Left;
                Assert.AreEqual(PaperMenu.Words.Text("story.s1_4.before." + (i + 1)), _menu.Part("Words").Text);
                Assert.AreEqual(left ? "Kaeda Voss" : "Dorrin Holt", _menu.Part("Name").Text);
                Assert.AreEqual(left ? "fire" : "earth", _menu.Part("Sign").Icon);
                Assert.AreEqual((left ? null : "off", left ? "off" : null), (_menu.Part("Left").Tint, _menu.Part("Right").Tint), "who speaks is bright");
                Tap("Anywhere");
            }
            Assert.IsFalse(Speaks);
            Assert.AreEqual(Stage, _fights.Single().Stage, "its last word leads into the fight");
            Over();
            Assert.IsEmpty(_reports);

            // Other data, no code: one who speaks alone, without a picture, and at another stage.
            NewApp(With(One("s2_4", "before", 2)));
            _menu.Desk.Go(new PreparePage("s2_4"));
            _menu.Pass(1500);
            Tap(MenuFrame.Main);
            Assert.IsTrue(_menu.Has("RightSign") && !_menu.Has("Right") && !_menu.Has("LeftSign") && !_menu.Has("Left"));
            Assert.AreEqual(("fire", "Kaeda Voss"), (_menu.Part("RightSign").Icon, _menu.Part("RightName").Text), "a missing picture is no empty place");
        }

        [Test]
        public void Skips()
        {
            Tell();
            Assert.AreEqual(First, _menu.Part("Words").Text);
            Tap(Skip);
            Assert.IsFalse(Speaks);
            Assert.AreEqual(Stage, _fights.Single().Stage);

            // The back gesture of the phone skips too.
            _who = Guid.NewGuid();
            NewApp();
            Over();
            Tap(MenuFrame.Main);
            Assert.IsTrue(Speaks);
            Assert.IsTrue(_menu.Desk.BackPressed());
            _menu.Pass(900);
            Assert.IsFalse(Speaks);
            Assert.AreEqual(Stage, _fights.Single().Stage, "only the scene is skipped");

            // One tick, and no scene comes by itself any more, not even after the app was closed.
            _who = Guid.NewGuid();
            NewApp();
            Over();
            Tap(MenuFrame.Main);
            Assert.IsFalse(_menu.Part("All").On);
            Tap("All");
            Assert.IsTrue(_menu.Part("All").On);
            Tap(Skip);
            Over();
            NewApp(With(One("s2_4", "before", 2)));
            _menu.Desk.Go(new PreparePage("s2_4"));
            _menu.Pass(1500);
            Tap(MenuFrame.Main);
            Assert.IsFalse(Speaks);
            Over();
            Assert.AreEqual(0, _reports.Count);

            // It is taken back on a scene that is read again.
            NewApp();
            _menu.Desk.Back();
            _menu.Pass(1500);
            Tap("Story");
            Assert.IsTrue(_menu.Part("All").On);
            Tap("All");
            Tap(Skip);
            NewApp(With(One("s2_4", "before", 2)));
            _menu.Desk.Go(new PreparePage("s2_4"));
            _menu.Pass(1500);
            Tap(MenuFrame.Main);
            Assert.IsTrue(Speaks);
        }

        /// <summary>Whatever begins a fight without the page with Battle meets no scene: Again on the result, and one day the fights that follow each other by themselves.</summary>
        [Test]
        public void AFightThatBeginsByItselfNeverStops()
        {
            _menu.Start();
            _menu.Desk.Go("Quests");
            _menu.Pass(1500);
            QuestFight.Start(_menu.Desk, Stage, new long[] { 101 }, true, _calls.Config, () => { });
            _menu.Pass(1500);
            Assert.AreEqual(Stage, _fights.Single().Stage);
            Assert.IsFalse(Speaks);
        }

        [Test]
        public void ShortEnough()
        {
            var file = StoryFile.Parse(Real);
            Assert.IsNotEmpty(file.Scenes);
            var stages = PaperMenu.Config.Tables.StageTable;
            var texts = new List<string>();
            foreach (var scene in file.Scenes)
            {
                var name = scene.Stage + " " + scene.When;
                Assert.IsTrue(stages.TryFindById(scene.Stage, out var stage) && stage.Story is { HardOf: null }, name + " is no Normal stage of the story");
                Assert.That(scene.Lines.Count, Is.InRange(6, 10), name); // rule 1 of part 7 of docs/CAMPAIGN.md
                foreach (var who in new[] { scene.Left, scene.Right }.Where(w => w != null)) CollectionAssert.Contains(scene.Lines.Select(l => l.Who), who, name + ": who stands there says something");
                foreach (var line in scene.Lines)
                {
                    texts.Add(line.Text);
                    Assert.LessOrEqual(PaperMenu.Words.Text(line.Text).Split(' ').Length, 12, line.Text);
                }
            }
            Assert.That(file.Scenes.Select(s => s.Stage + s.When), Is.Unique);
            foreach (var chapter in file.Scenes.GroupBy(s => stages.FindById(s.Stage).Story!.Chapter))
            {
                Assert.LessOrEqual(chapter.Sum(s => s.Lines.Count), 60, "chapter " + chapter.Key);
                foreach (var group in chapter.GroupBy(s => stages.FindById(s.Stage).Story!.Number is var n && n <= 3 ? "1-3" : n <= 7 ? "4-7" : "8-10"))
                    Assert.LessOrEqual(group.Count(), 2, "chapter " + chapter.Key + ", stages " + group.Key);
            }
            // Each line and each name has room where it stands.
            _menu.Start();
            var popUp = new ScenePopUp(file, file.Scenes, new StoryMemory(_folder, () => _who, _reports.Add).Mine(), _ => true, () => { }, e => throw e);
            Assert.IsTrue(_menu.Desk.Open(popUp));
            for (_menu.Pass(900); _menu.Desk.PopUp == popUp; Tap("Anywhere"))
                foreach (var word in _menu.Pieces.Where(p => p.Kind == PieceKind.Word && (p.Id == "Words" || p.Id.StartsWith("Name", StringComparison.Ordinal))))
                    Assert.IsTrue(Letters.Fit(word, _menu.Look), word.Id + ": " + word.Text);

            // No line is written that nobody says.
            var written = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(PaperMenu.Repo, "strings/text/story.en.json"))).Properties().Select(p => p.Name).ToArray();
            CollectionAssert.AreEquivalent(texts, written.Where(w => w != TextIds.Skip && w != TextIds.SkipAll && !w.StartsWith(TextIds.Name, StringComparison.Ordinal)));
        }

        /// <summary>
        /// Each line belongs to its stage by its key, and to its speaker by the script that the person reads. Without this a scene can stand at another
        /// stage, or two heroes can change their lines, and every other test is content.
        /// </summary>
        [Test]
        public void EveryLineIsWhereTheScriptHasIt()
        {
            const string where = "docs/handoff/story-lines.md";
            var script = new List<string>();
            var (stage, when, number) = ("", "", 0);
            foreach (var line in File.ReadAllLines(Path.Combine(PaperMenu.Repo, where)))
            {
                if (Regex.Match(line, @"^\*\*(\d+)-(\d+) ") is { Success: true } place) (stage, when) = ($"s{place.Groups[1].Value}_{place.Groups[2].Value}", "");
                else if (Regex.Match(line, @"^> \*(before|after) the fight") is { Success: true } scene) (when, number) = (scene.Groups[1].Value, 0);
                else if (Regex.Match(line, @"^> \*\*(.+?):\*\* (.+?)\s*$") is { Success: true } said) script.Add($"story.{stage}.{when}.{++number} {said.Groups[1].Value}: {said.Groups[2].Value}");
            }
            var file = StoryFile.Parse(Real);
            var app = file.Scenes.SelectMany(scene => scene.Lines.Select((line, i) =>
            {
                Assert.AreEqual($"story.{scene.Stage}.{scene.When}.{i + 1}", line.Text, "the key says where it is said");
                Assert.IsTrue(line.Who == scene.Left || line.Who == scene.Right, line.Text + ": " + line.Who + " does not stand there");
                return $"{line.Text} {NameOf(line.Who)}: {PaperMenu.Words.Text(line.Text)}";
            })).ToArray();
            Assert.IsNotEmpty(app);
            CollectionAssert.AreEqual(script, app, "config/story.json with strings/text/story.en.json, against " + where);

            // As the script calls him: "Kaeda Voss" is Kaeda.
            static string NameOf(string who) => (PaperMenu.Words.HasText(TextIds.Name + who) ? PaperMenu.Words.Text(TextIds.Name + who) : PaperMenu.Words.Name("unit." + who)).Replace("Saint ", "").Split(' ', ',')[0];
        }

        /// <summary>A unit has its name from the names of the units. Here is only who is no unit yet, and he goes from here when he is one.</summary>
        [Test]
        public void NobodyHasTwoNames()
        {
            var file = StoryFile.Parse(Real);
            foreach (var speaker in file.Speakers)
            {
                var isUnit = PaperMenu.Config.Tables.UnitTable.TryFindById(speaker.Id, out var unit);
                Assert.AreNotEqual(isUnit, PaperMenu.Words.HasText(TextIds.Name + speaker.Id), speaker.Id + ": his name belongs in one place");
                if (isUnit) Assert.AreEqual(unit!.Element.ToString().ToLowerInvariant(), speaker.Element, speaker.Id);
                if (speaker.Picture is { } picture)
                    Assert.AreEqual(1, Directory.GetFiles(Path.Combine(PaperMenu.Repo, "client/Assets"), picture.Id + ".png", SearchOption.AllDirectories).Count(f => f.Replace('\\', '/').Contains("/Resources/Looks/Plain/Pictures/")), picture.Id);
            }
            Assert.That(file.Speakers.Select(s => PaperMenu.Words.HasText(TextIds.Name + s.Id) ? PaperMenu.Words.Text(TextIds.Name + s.Id) : PaperMenu.Words.Name("unit." + s.Id)), Is.Unique);
        }

        [Test]
        public void Once()
        {
            Tell();
            Tap("Anywhere");
            Tap(Skip);
            Over();
            Tap(MenuFrame.Main);
            Assert.IsFalse(Speaks, "another scene of the app and back");
            NewApp();
            Over();
            Tap(MenuFrame.Main);
            Assert.IsFalse(Speaks, "the app was closed");
            Over();
            Assert.IsEmpty(_reports);

            // Again from the page of the stage, as often as he likes, and it does not come by itself after that.
            for (var i = 0; i < 2; i++)
            {
                Tap("Story");
                Assert.AreEqual(First, _menu.Part("Words").Text);
                for (var n = 0; n < 8; n++) Tap("Anywhere");
                Assert.IsFalse(Speaks);
            }

            // It is the player who has seen it, not the phone.
            var me = _who;
            _who = Guid.NewGuid();
            Tap(MenuFrame.Main);
            Assert.IsTrue(Speaks);
            Tap(Skip);
            _who = me;
            Over();
            Tap(MenuFrame.Main);
            Assert.IsFalse(Speaks);

            // One who has won it already has no use for it, but can read it.
            _who = Guid.NewGuid();
            Won(true);
            Over();
            Tap(MenuFrame.Main);
            Assert.IsFalse(Speaks);
            Over();
            Tap("Story");
            Assert.IsTrue(Speaks);
            Tap(Skip);

            // A stage without a scene has no button.
            _menu.Desk.Go(new PreparePage("s1_5"));
            _menu.Pass(1500);
            Assert.IsFalse(_menu.Has("Story"));
        }

        /// <summary>The one after the fight comes on the list that OK leads to, once and only for a stage that he won now.</summary>
        [Test]
        public void AfterTheFight()
        {
            var two = With(One(Stage, "before", 1), One(Stage, "after", 4, 6));
            NewApp(two);
            Tell();
            Tap(Skip);
            Over();
            Won(true);
            NewApp(two); // also when the app was closed on the result
            _menu.Desk.Go("Home");
            _menu.Pass(1500);
            _menu.Desk.Refresh();
            _menu.Desk.Go("Quests");
            _menu.Pass(1500);
            Assert.AreEqual("I was the first one through.", _menu.Part("Words").Text);
            Tap(Skip);
            _menu.ComeBack();
            Assert.IsFalse(Speaks);
            // Read again: the one before, then the one after.
            _menu.Desk.Go(new PreparePage(Stage));
            _menu.Pass(1500);
            Tap("Story");
            var read = new List<string>();
            for (; Speaks && read.Count < 9; Tap("Anywhere")) read.Add(_menu.Part("Words").Text!);
            CollectionAssert.AreEqual(new[] { First, "I was the first one through.", "I know. I counted them." }, read);

            // One who won it long ago gets none.
            _who = Guid.NewGuid();
            _menu.ComeBack();
            _menu.Desk.Back();
            _menu.Pass(1500);
            Assert.IsFalse(Speaks);
        }

        [Test]
        public void CostsNothing()
        {
            // The same fight without any scene, with one that is read, and with one that is skipped in the middle.
            var ends = new List<string>();
            foreach (var way in new[] { "none", "read", "skipped", "closed" })
            {
                _menu.Dispose();
                NewMenu();
                _who = Guid.NewGuid();
                NewApp();
                if (way == "none") (QuestPlaces.Scenes, QuestPlaces.ReadAgain) = (null, null);
                _menu.Start();
                var asked = _menu.Server.Calls.Length;
                Assert.IsTrue(_menu.Desk.Go(new PreparePage(Stage)));
                _menu.Pass(1500);
                Assert.IsFalse(Speaks);
                var before = _menu.Server.Calls.Skip(asked).ToArray();
                _fights.Clear();
                Tap(MenuFrame.Main);
                Assert.AreEqual(way != "none", Speaks);
                if (way != "none") CollectionAssert.AreEqual(before, _menu.Server.Calls.Skip(asked), "a scene asks the server nothing, and nothing is begun before its end");
                if (way == "read") for (var i = 0; i < 8; i++) Tap("Anywhere");
                if (way == "skipped") Tap("Anywhere");
                if (way == "skipped") Tap(Skip);
                CollectionAssert.DoesNotContain(before, "StartBattle");
                if (way == "closed")
                {
                    // The app ends in the middle: nothing was begun, and he has not seen it to its end.
                    Tap("Anywhere");
                    NewApp();
                    _menu.ComeBack();
                    Assert.IsNull(_calls.Battle);
                    Assert.AreEqual(100, _menu.Player.Energy.Points);
                    Assert.IsFalse(Speaks, "nor does a fight begin that he did not ask for");
                    Tap(MenuFrame.Main);
                    Assert.AreEqual(First, _menu.Part("Words").Text);
                    Tap(Skip);
                }
                var fight = _fights.Single();
                ends.Add(string.Join(" ", _menu.Player.Energy.Points, _calls.Started.Count, fight.Stage, fight.Seed, _calls.Battle!.StartHash, string.Join(",", _calls.Started.Single().Units)));
            }
            Assert.AreEqual(1, ends.Distinct().Count(), string.Join("\n", ends));
        }

        /// <summary>The fight goes on whatever is wrong with the story: a file that is slow, broken or gone, a line that nobody can say, a phone that writes nothing.</summary>
        [TestCase("slow")]
        [TestCase("gone")]
        [TestCase("broken")]
        [TestCase("nobody")]
        [TestCase("disk")]
        [TestCase("without")]
        public void NeverInTheWay(string what)
        {
            var late = new TaskCompletionSource<string>();
            switch (what)
            {
                case "slow": NewApp(null, () => late.Task); break;
                case "gone": NewApp(null, () => Task.FromException<string>(new IOException("gone"))); break;
                case "broken": NewApp("{"); break;
                case "nobody": NewApp(With(One(Stage, "before", 1, 99))); break;
                case "disk": File.WriteAllText(_folder, "a file where the folder should be"); break;
                case "without": QuestPlaces.Scenes = null; QuestPlaces.ReadAgain = null; break;
            }
            Prepare();
            Assert.AreEqual(what == "disk", _menu.Has("Story") && what != "nobody", what);
            Tap(MenuFrame.Main);
            if (what == "disk")
            {
                Tap(Skip);
                File.Delete(_folder);
            }
            Assert.IsFalse(Speaks);
            Assert.AreEqual(what != "slow" && what != "without", _reports.Count > 0, string.Join(", ", _reports));
            Assert.LessOrEqual(_reports.Count, 2, "not with every picture");
            Assert.AreEqual(Stage, _fights.Single().Stage);
        }

        /// <summary>The file comes when he is somewhere else by now: nothing opens there. On the way back the scene is there.</summary>
        [Test]
        public void ALateFileOpensNothingElsewhere()
        {
            var late = new TaskCompletionSource<string>();
            NewApp(null, () => late.Task);
            Prepare();
            Assert.IsFalse(_menu.Has("Story"));
            _menu.Desk.Go("Home");
            late.SetResult(Real);
            _menu.Pass(1500);
            Assert.IsFalse(Speaks);
            _menu.Desk.Go(new PreparePage(Stage));
            _menu.Pass(1500);
            Assert.IsTrue(_menu.Has("Story"));
            Assert.IsFalse(Speaks);
            Tap(MenuFrame.Main);
            Assert.IsTrue(Speaks);
        }

        /// <summary>He was faster than the file and has begun the fight: no scene comes over it, neither while the server is asked nor while the fight loads.</summary>
        [Test]
        public void ALateFileDoesNotComeOverAFight()
        {
            var late = new TaskCompletionSource<string>();
            NewApp(null, () => late.Task);
            Prepare();
            _menu.Hold = true;
            Tap(MenuFrame.Main);
            late.SetResult(Real);
            _menu.Pass(300);
            Assert.IsFalse(Speaks);
            _menu.Hold = false;
            _menu.Pass(1500);
            Assert.AreEqual(Stage, _fights.Single().Stage);
            Assert.IsFalse(Speaks);
        }

        /// <summary>He reads something else when the file comes: nothing comes over it, and the scene is there with Battle.</summary>
        [Test]
        public void ALateFileWaitsForTheBoxInFront()
        {
            var late = new TaskCompletionSource<string>();
            NewApp(null, () => late.Task);
            Prepare();
            Tap("Look");
            var box = _menu.Desk.PopUp;
            Assert.IsNotNull(box);
            late.SetResult(Real);
            _menu.Pass(900);
            Assert.AreSame(box, _menu.Desk.PopUp);
            _menu.Desk.Close(box!);
            _menu.Pass(900);
            Assert.IsFalse(Speaks, "he has not asked for the fight yet");
            Tap(MenuFrame.Main);
            Assert.IsTrue(Speaks);
        }

        /// <summary>Who taps quickly taps once more than there are lines. That tap does nothing for a moment, and then the one fight that he asked for begins, by itself.</summary>
        [TestCase("Anywhere")]
        [TestCase(Skip)]
        public void OneTapTooManyDoesNothing(string end)
        {
            Tell();
            if (end != Skip) for (var i = 0; i < 7; i++) Tap("Anywhere");
            Assert.IsTrue(_menu.Tap(end));
            for (var ms = 0; ms < 550; ms += 50)
            {
                _menu.Pass(50);
                foreach (var id in new[] { MenuFrame.Main, "Look", "Story", "Next", MenuFrame.Back }) Assert.IsFalse(_menu.Tap(id), id + " after " + (ms + 50));
            }
            Assert.IsTrue(_menu.Desk.PopUp is { HasClose: false } && !_menu.Has(MenuFrame.Close), "a breath has nothing to close");
            Assert.IsTrue(_menu.Desk.BackPressed(), "the back gesture is taken too");
            Assert.IsTrue(_menu.Desk.Page is PreparePage);
            Assert.IsEmpty(_calls.Started);
            _menu.Pass(1200);
            Assert.AreEqual(Stage, _fights.Single().Stage);
            Assert.AreEqual(1, _calls.Started.Count);
        }

        [Test]
        public void HeHasSeenItWhoWasThereWhenItOpened()
        {
            Tell();
            var me = _who;
            _who = Guid.NewGuid();
            Tap(Skip);
            Assert.IsTrue(Speaks, "the other one has not");
            Tap(Skip);
            _who = me;
            NewApp();
            Over();
            Tap(MenuFrame.Main);
            Assert.IsFalse(Speaks);
        }

        /// <summary>The box for the words holds three lines, so 113 letters are too many though they are only twelve words.</summary>
        [Test]
        public void ALineThatDoesNotFitIsFound()
        {
            Tell();
            var words = _menu.Pieces.Last(p => p.Id == "Words");
            Piece With(string text) => new Piece(words.Id, words.Kind, words.Box) { Text = text, Role = words.Role, Lines = words.Lines };
            var longest = string.Join(" ", Enumerable.Repeat("overwhelm", 11)) + " oak";
            Assert.AreEqual((12, 113), (longest.Split(' ').Length, longest.Length));
            Assert.IsFalse(Letters.Fit(With(longest), _menu.Look));
            Assert.IsTrue(Letters.Fit(With(string.Join(" ", Enumerable.Repeat("overwhelm", 8))), _menu.Look), "three lines have room");
        }

        /// <summary>The app does not bring a picture that the file names: the sign and the name stand there, and it is told once.</summary>
        [Test]
        public void APictureThatIsNotInTheAppIsNoEmptyPlace()
        {
            _missing.Add("story_u07");
            Tell();
            Assert.IsTrue(_menu.Has("Left") && !_menu.Has("Right"));
            Assert.AreEqual(("earth", "Dorrin Holt"), (_menu.Part("RightSign").Icon, _menu.Part("RightName").Text));
            Tap("Anywhere");
            Tap(Skip);
            Over();
            Tap("Story");
            Assert.IsTrue(_menu.Has("RightSign"));
            Tap(Skip);
            StringAssert.Contains("story_u07", _reports.Single());
        }

        private static string Two => With(One(Stage, "before", 1), One(Stage, "after", 4));

        [Test]
        public void SkipAllAlsoSkipsWhatComesAfterAFight()
        {
            NewApp(Two);
            Tell();
            Tap("All");
            Tap(Skip);
            Over();
            Won(true);
            _menu.Desk.Go("Home");
            _menu.Pass(1500);
            _menu.Desk.Refresh();
            _menu.Desk.Go("Quests");
            _menu.Pass(1500);
            Assert.IsFalse(Speaks);

            // It does not come later either, when he wants scenes again: that fight is long over.
            _menu.Desk.Go(new PreparePage(Stage));
            _menu.Pass(1500);
            Tap("Story");
            Tap("All");
            Tap(Skip);
            _menu.Desk.Back();
            _menu.Pass(1500);
            Assert.IsFalse(Speaks);
            Assert.IsEmpty(_reports);
        }

        /// <summary>The one after the fight would tell how it ends.</summary>
        [Test]
        public void WhatComesAfterTheFightCannotBeReadBeforeIt()
        {
            NewApp(Two);
            Tell();
            Tap(Skip);
            Over();
            Tap("Story");
            Assert.AreEqual(First, _menu.Part("Words").Text);
            Tap("Anywhere");
            Assert.IsFalse(Speaks);
            NewApp(With(One(Stage, "after", 4)));
            _menu.ComeBack();
            Assert.IsFalse(_menu.Has("Story"));
        }

        private string Written => Path.Combine(_folder, _who.ToString("N") + ".txt");

        /// <summary>The app ended when the new file was written and the old one gone, and the new one had not its name yet.</summary>
        [Test]
        public void TheMemoryIsWholeAtEveryMoment()
        {
            Tell();
            Tap(Skip);
            Assert.IsFalse(File.Exists(Written + ".new"));
            File.Move(Written, Written + ".new");
            NewApp();
            Over();
            Tap(MenuFrame.Main);
            Assert.IsFalse(Speaks);
            Assert.IsEmpty(_reports);
        }

        [Test]
        public void AMemoryThatCannotBeReadOnlyBringsTheSceneOnceMore()
        {
            Tell();
            Tap(Skip);
            using (new FileStream(Written, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                NewApp();
                Over();
                Tap(MenuFrame.Main);
                Assert.IsTrue(Speaks);
                StringAssert.Contains("cannot be read", _reports.Single());
            }
            Tap(Skip);
            Assert.AreEqual(Stage, _fights.Single().Stage);
        }
    }
}
