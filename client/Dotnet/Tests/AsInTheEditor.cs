using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Game.App;
using Game.ArenaScreens;
using Game.AutoSettings;
using Game.Comfort;
using Game.Contracts;
using Game.CutInOptions;
using Game.FirstSession;
using Game.Home;
using Game.Impact;
using Game.Menu;
using Game.Menu.Tests;
using Game.MenuPages;
using Game.MenuPages.Tests;
using Game.MoneyShop;
using Game.Net;
using Game.Net.Tests;
using Game.Quests;
using Game.Results;
using Game.Resume;
using Game.RoomScreens;
using Game.Story;
using Game.SummonScreens;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;
using NUnit.Framework.Interfaces;

[assembly: Game.Client.Tests.AsInTheEditor]

namespace Game.Client.Tests
{
    /// <summary>
    /// In Unity every Register of our features has run before the first test, and in plain dotnet nobody calls them: they stand beside what needs Unity.
    /// So before each test the same is set here. Without it thirty tests were green here and red in Unity for the windows of Apple and Google (run
    /// 52299310318), and two hundred for the settings of Auto, which asked the stand-in server something it could not answer (run 52345394674).
    /// </summary>
    [AttributeUsage(AttributeTargets.Assembly)]
    public sealed class AsInTheEditorAttribute : Attribute, ITestAction
    {
        private static readonly List<Exception> Reports = new List<Exception>();
        private string _folder = "";

        public ActionTargets Targets => ActionTargets.Test;

        /// <summary>It comes before SetUp: AsInTheEditorTests. A feature that registers something new belongs here too, or into NeedsUnity below.</summary>
        public void BeforeTest(ITest test)
        {
            Unanswered();
            Reports.Clear();
            _folder = Path.Combine(Path.GetTempPath(), "as-in-the-editor-" + Guid.NewGuid().ToString("N"));
            string In(string name) => Path.Combine(_folder, name);
            void Ignore(string problem) { }

            LoginWindows.Use(new Windows());
            QuestFight.Settings = new KeptAutos();
            AfterTheFight.Keeper = new ResultKeeper(In("result"), Ignore);
            LostFights.Use(In("result"), Ignore);
            ByItself.Keeper = new ByItselfKeeper(In("result"), Ignore);
            (AfterTheFight.AppVersion, ArenaFights.AppVersion) = ("1.0", "1.0");
            SignIn.Changed -= ByItself.PlayerChanged;
            SignIn.Changed += ByItself.PlayerChanged;
            QuestFight.Result = AfterTheFight.Waiting;
            var fights = new OpenFights(new SavedFights(In("taps"), Ignore), "1.0");
            QuestFight.GoOn = fights.GoOnAsync;
            QuestFight.Over = fights.Over;
            ArenaFights.Files = new SavedFights(In("arena-taps"), Ignore);
            ArenaPlaces.Notes = new ArenaNotes(In("arena-taps"), Ignore);
            MenuPlaces.First = ArenaFights.FirstAfter(AfterTheFight.First);
            // Unity reads the file of the scenes over several pictures, and a test without Unity's loop never sees it come.
            var scenes = new StageScenes(() => new TaskCompletionSource<string>().Task, new StoryMemory(In("story"), () => SignIn.Player, Ignore), _ => true, Reports.Add);
            (QuestPlaces.Scenes, QuestPlaces.ReadAgain) = (scenes.Tick, scenes.ReadAgain);
            BannerView.Beside = new DirectDoor();
            SessionPlaces.Memory = new SessionMemory(In("first-session"), () => SignIn.Player, Ignore);
            HomePage.Session = SessionPlaces.Runs;
            MenuPlaces.Corner = () => new WayOut();
            Opening.Read = () => File.ReadAllTextAsync(Path.Combine(PaperMenu.Repo, OpeningFile.Path));
            Opening.Report = Reports.Add;
            RoomPlaces.ShowFight = RoomFights.Show;
            RoomPlaces.Report = Reports.Add;
            ArenaFights.Report = Reports.Add;
            var comfort = new ComfortSettings(In("comfort.json"), Ignore);
            var cutIns = new SeenCutIns(null, Ignore);
            OptionsPage.Settings = () => comfort;
            OptionsPage.CutIns = new CutInChoice(() => cutIns);
            OptionsPage.Build = () => null; // BuildInfo gives the line only to a Home where somebody is signed in
            LicencesPage.Read = LicenceFiles.Read;
            Units.TeamStrip.Read(ClientFolder.Read("Assets/Game/Units/Resources/" + Units.TeamStrip.Figures + ".txt"));
            RevealPopUp.Still = MenuDesk.Still = BattleView.StageCard.Still = SessionPage.Still = HomePage.Still = Units.GrowPage.Still = Units.TeamLife.Still = Town.TownPage.Still = DropsPage.Still = () => comfort.ReducedShake;
            RevealPopUp.Calm = DropsPage.Calm = Units.GrowPage.Calm = () => comfort.ReducedFlashes;
        }

        /// <summary>A question that no stand-in knows, and a fault that Unity writes into its log, which makes a test red there.</summary>
        public void AfterTest(ITest test)
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
            Assert.IsEmpty(Reports, "Unity would log these");
            Assert.IsEmpty(Unanswered(), "the app asks this in Unity, and the stand-in server has no answer. Give it the one of the real server: FakeServer.Answer, FakePlayer, or the calls of the feature");
        }

        internal static string[] Unanswered()
        {
            lock (FakeServer.Unanswered)
            {
                var calls = FakeServer.Unanswered.Distinct().ToArray();
                FakeServer.Unanswered.Clear();
                return calls;
            }
        }

        /// <summary>As EditorOnlySignIn: both are there. A test that opens one has forgotten to bring its own.</summary>
        private sealed class Windows : ILoginWindows
        {
            public bool Has(LoginProvider provider) => true;
            public Task<LoginAnswer> AskAsync(LoginProvider provider, SignInNumber number, DateTimeOffset serverNow) => throw new InvalidOperationException("a test opened the real window of " + provider);
            public void Cancel() { }
        }
    }

    public sealed class AsInTheEditorTests
    {
        /// <summary>What a Register sets and nobody can set here, and why no test misses it.</summary>
        private static readonly Dictionary<string, string> NeedsUnity = new Dictionary<string, string>
        {
            ["QuestFight.Open"] = "loads the Battle scene; a test that begins a fight brings its own",
            ["Opening.Open"] = "loads the Battle scene; a test that begins the first fight brings its own",
            ["WayOut.Anew"] = "loads the Home scene",
            ["WayOut.ToStart"] = "loads the Boot scene with a new connection",
            ["QuickAnswer.Server"] = "the connection of the phone (GameNet); a test that tells a victory early brings that of its server",
            ["RoomFights.Leave"] = "leaves the Battle scene, and does nothing without one",
            ["ByItself.Awake"] = "keeps the glass of the phone lit",
            ["MoneyPlaces.Flow"] = "null in Unity too, until a scene has somebody signed in",
            ["MoneyPlaces.OpenAddress"] = "the browser",
            ["PersonalDataPage.HandOver"] = "the window of the phone that hands files over",
            ["Typing.Start"] = "the keyboard of the phone",
            ["SupportPage.Copy"] = "the clipboard",
            ["RoomPlaces.Copy"] = "the clipboard",
            ["RoomPlaces.Paste"] = "the clipboard",
            ["RevealPopUp.Opened"] = "a sound",
            ["LoginPopUp.Notes"] = "the folder of the phone; a test of what is remembered brings its own",
            ["StageFigures.Has"] = "says for whom there is such a figure, and without Unity there is none; a test of the live stage brings its own",
            ["StageFigures.Of"] = "a figure of Unity's; the page has a picture without one",
            ["DropsPage.Canvas"] = "the elements that paint the chests; the show runs without them",
            ["StageFigures.Free"] = "the memory of those figures",
        };

        private bool _wasThere;

        [SetUp]
        public void Look() => _wasThere = LoginWindows.Now.Has(LoginProvider.Apple) && LoginWindows.Now.Has(LoginProvider.Google) && QuestFight.Settings is KeptAutos;

        [Test]
        public void AllIsThereBeforeSetUp() => Assert.IsTrue(_wasThere);

        /// <summary>Also when the app stays quiet about it. What a test lets go wrong on purpose is no hole.</summary>
        [Test]
        public void AQuestionThatTheStandInDoesNotKnowIsSeen()
        {
            using var menu = new PaperMenu();
            menu.Start();
            menu.Server.Accidents.Enqueue(FakeServer.Accident.UnknownCall);
            Assert.IsTrue(menu.Desk.Server.Service<INewsService>().GetNews().ResponseAsync.IsFaulted);
            Assert.IsEmpty(AsInTheEditorAttribute.Unanswered());
            Assert.IsTrue(menu.Desk.Server.Service<INewsService>().GetNews().ResponseAsync.IsFaulted);
            CollectionAssert.AreEqual(new[] { "/INewsService/GetNews" }, AsInTheEditorAttribute.Unanswered());
        }

        /// <summary>
        /// Every place in our plain C# that a feature fills when Unity starts is filled here as well, or stands above with a reason. It reads the methods that Unity
        /// calls by itself, and what they call in their own class.
        /// </summary>
        [Test]
        public void WhatUnityRegistersIsRegisteredHere()
        {
            var game = Path.Combine(ClientFolder.Path, "Assets", "Game") + Path.DirectorySeparatorChar;
            var classes = Directory.GetFiles(game, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Substring(game.Length).Split(Path.DirectorySeparatorChar).Any(d => d == "Logic" || d == "Tests" || d == "Editor"))
                .SelectMany(f => Parse(f).DescendantNodes().OfType<TypeDeclarationSyntax>()).ToArray();
            var unity = classes.SelectMany(SetAtTheStart).Distinct().ToArray();
            CollectionAssert.Contains(unity, "QuestFight.Settings", "the methods are not found any more");
            var here = Parse(Path.Combine(ClientFolder.Path, "Dotnet", "Tests", "AsInTheEditor.cs")).DescendantNodes().OfType<MethodDeclarationSyntax>()
                .Where(m => m.Identifier.ValueText == nameof(AsInTheEditorAttribute.BeforeTest)).SelectMany(Set).ToArray();
            Assert.IsEmpty(unity.Except(here).Except(NeedsUnity.Keys).OrderBy(n => n), "a Register sets these in Unity: set them in AsInTheEditorAttribute.BeforeTest too, or say in NeedsUnity why that cannot be");
            Assert.IsEmpty(here.Concat(NeedsUnity.Keys).Except(unity).OrderBy(n => n), "no Register sets these any more");
            Assert.IsEmpty(here.Intersect(NeedsUnity.Keys));
        }

        private static SyntaxNode Parse(string file) => CSharpSyntaxTree.ParseText(File.ReadAllText(file), new CSharpParseOptions(preprocessorSymbols: new[] { "UNITY_5_3_OR_NEWER", "UNITY_EDITOR" }), file).GetRoot();

        private static IEnumerable<string> SetAtTheStart(TypeDeclarationSyntax type)
        {
            var methods = type.Members.OfType<MethodDeclarationSyntax>().ToArray();
            var called = new HashSet<MethodDeclarationSyntax>();
            var next = new Stack<MethodDeclarationSyntax>(methods.Where(m => m.AttributeLists.SelectMany(l => l.Attributes).Any(a => a.Name.ToString() == "RuntimeInitializeOnLoadMethod")));
            while (next.Count > 0)
            {
                var method = next.Pop();
                if (!called.Add(method)) continue;
                var names = method.DescendantNodes().OfType<InvocationExpressionSyntax>().Select(c => c.Expression).OfType<IdentifierNameSyntax>().Select(n => n.Identifier.ValueText).ToArray();
                foreach (var other in methods.Where(m => names.Contains(m.Identifier.ValueText))) next.Push(other);
            }
            return called.SelectMany(Set);
        }

        /// <summary>Such as "QuestFight.Settings", also out of (a, b) = (c, d). Only what our plain C# has: the rest is Unity's own.</summary>
        private static IEnumerable<string> Set(MethodDeclarationSyntax method) => method.DescendantNodes().OfType<AssignmentExpressionSyntax>()
            .SelectMany(a => a.Left is TupleExpressionSyntax many ? many.Arguments.Select(x => x.Expression) : new[] { a.Left })
            .OfType<MemberAccessExpressionSyntax>().Select(m => (Type: m.Expression.ToString().Split('.').Last(), Name: m.Name.Identifier.ValueText))
            .Where(m => Plain.Contains(m)).Select(m => m.Type + "." + m.Name).Distinct();

        private static readonly HashSet<(string, string)> Plain = new HashSet<(string, string)>(typeof(QuestFight).Assembly.GetTypes()
            .SelectMany(t => t.GetMembers(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).Where(m => m is PropertyInfo || m is System.Reflection.EventInfo || m is FieldInfo).Select(m => (t.Name, m.Name))));
    }
}
