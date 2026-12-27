using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.App;
using Game.Boot.Tests;
using Game.Comfort;
using Game.Contracts;
using Game.FramePlayer;
using Game.FramePlayer.Tests;
using Game.Menu;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Game.SummonScreens.Tests
{
    /// <summary>Needs Unity: play mode. The summon tab in the real Home scene, with a stand-in for the network.</summary>
    public sealed class SummonSceneTests
    {
        /// <summary>For tools/ui: it is one element for the banner and one for the words, and they are meant to touch.</summary>
        private const string EndsOnTheEdge = "[{\"check\": \"overlap\", \"id\": \"Banner/*\", \"with\": \"Ends/*\", \"reason\": \"the end stands on the edge of the smaller banners, as measured in the recording\"}]";

        private TestPhone _phone = null!;
        private FakeSummon _summon = null!;
        private string _folder = "";
        private IDisposable? _places;

        [SetUp]
        public void NewPhone()
        {
            _phone = new TestPhone();
            _summon = new FakeSummon(_phone.Player);
            _folder = Path.Combine(Application.temporaryCachePath, "pulls-" + Guid.NewGuid().ToString("N"));
            // As new, effects at their loudest: whatever is stored on this machine does not count.
            GameComfort.Use(new ComfortSettings(_folder + "-comfort.json", Assert.Fail));
            _places = MenuPlaces.Only(SummonPlaces.All(new PullMemory(_folder, Assert.Fail)).Prepend(MenuPlaces.Find(MenuFrame.Home)!).ToArray());
        }

        [TearDown]
        public void RealPhoneAgain()
        {
            _places?.Dispose();
            _places = null;
            UnitLibrary.Use(null);
            GameComfort.Use(null);
            _phone.Dispose();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [UnityTest, Category(Captures.Category)]
        public IEnumerator SummonPicture() => Captures.Of("summon", OpenList, exceptions: EndsOnTheEdge);

        [UnityTest, Category(Captures.Category)]
        public IEnumerator BannerPicture() => Captures.Of("banner", () => OpenBanner());

        [UnityTest, Category(Captures.Category)]
        public IEnumerator ChancesPicture() => Captures.Of("chances", () => After("Details", "Line/0"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator PricePicture() => Captures.Of("summon-price", () => After("Multi", "Yes"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator PortalPicture() => Captures.Of("portal", OpenPortal);

        /// <summary>The portal opens by a real finger's tap, is heard, and shows what came, in the real scene.</summary>
        [UnityTest]
        public IEnumerator FromTheTabToTheResult()
        {
            Assert.IsNotNull(RevealPopUp.Opened, "SummonFeature gives the portal its sound once, at the start of the app: an earlier test took it away");
            _summon.Next.Enqueue(FakeSummon.One("u02", SummonTier.Star4));
            yield return OpenBanner();
            yield return Go("Single", () => Finger.Part("Yes") != null);
            yield return Go("Yes", () => Finger.Part("Open") != null);
            yield return Go("Open", () => GameObject.Find("Portal sound") != null);
            yield return Until(() => Finger.Part("Card/1") != null, At("what came"));
            Assert.AreEqual(1, _summon.Done.Count);
            yield return Go("Close", () => Finger.Part("Card/1") == null && Finger.Part("Single") != null);
            yield return Until(() => Directory.GetFiles(_folder).Length == 0, At("the pull was seen"));
        }

        /// <summary>A unit that has its pictures plays its own Skill on the stage, frame by frame, and leaves nothing behind.</summary>
        [UnityTest]
        public IEnumerator AUnitWithArtPlaysItsOwnMoves()
        {
            UnitLibrary.Use(new Lent());
            yield return OpenBanner();
            var menu = UnityEngine.Object.FindObjectsByType<SceneFrame>(FindObjectsSortMode.None).Single().Menu;
            VisualElement? Figure() => menu.Q("Stage/Ground")?.Q("Figure of the unit");
            yield return Go("Next", () => Figure() != null);
            var seen = new HashSet<Sprite>();
            yield return Until(() =>
            {
                if (Figure() is { } figure && figure[0].style.backgroundImage.value.sprite is { } sprite) seen.Add(sprite);
                return seen.Count > 5;
            }, At("the figure moves"));
            yield return Go("Next", () => Finger.Part("Stage/Level")?.Text != null);
            yield return Until(() => Figure() == null, At("the figure has left"));
            yield return Go("Back", () => Finger.Part("Banner/ba_lim") != null);
            yield return Until(() => seen.All(s => s == null), At("the pictures are free again"));
        }

        /// <summary>The menus stand where the player left them, also after a new start of the scene: so Home first, then the tab.</summary>
        private static IEnumerator OpenList()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("Top/Gold")?.Text == "184,250" && Finger.Part("title") == null, At("the start"));
            yield return Until(() =>
            {
                if (Finger.Part("Figure") != null) return true;
                if (!Finger.Tap("Close")) Finger.Tap("Tabs/Home");
                return false;
            }, At("home"));
            yield return Go("Tabs/Summon", () => Finger.Part("Banner/ba_lim") != null);
        }

        private static IEnumerator OpenBanner()
        {
            yield return OpenList();
            yield return Go("Banner/ba_lim", () => Finger.Part("Dots") != null);
        }

        private static IEnumerator After(string tap, string part)
        {
            yield return OpenBanner();
            yield return Go(tap, () => Finger.Part(part) != null);
        }

        private static IEnumerator OpenPortal()
        {
            yield return After("Single", "Yes");
            yield return Go("Yes", () => Finger.Part("Open") != null);
        }

        /// <summary>
        /// As a player does it: again, if nothing happened. When a page is drawn anew, the old picture stands there for one more frame
        /// and is deaf already (Menu/Logic/Layer.cs). Not with every frame: an arrow would turn on and on, and nothing would ever stand.
        /// </summary>
        private static IEnumerator Go(string button, Func<bool> there)
        {
            var again = 0f;
            return Until(() =>
            {
                if (there()) return true;
                if (Time.realtimeSinceStartup >= again && Finger.Tap(button)) again = Time.realtimeSinceStartup + 1;
                return false;
            }, At("after " + button));
        }

        private static Func<string> At(string step) => () => step + ": " + Finger.Everything();

        private static IEnumerator Until(Func<bool> done, Func<string> what)
        {
            var end = Time.realtimeSinceStartup + 20;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("20 seconds: " + what());
                yield return null;
            }
        }

        /// <summary>The drawn puppet of the frame player, lent to the first unit.</summary>
        private sealed class Lent : IUnitSource
        {
            private readonly DrawnSource _drawn = new DrawnSource();

            public IReadOnlyList<string> Names => new[] { "u01" };

            /// <summary>The drawn unit under the name of one that the banner is about: its only part has the name of its unit.</summary>
            public UnitArt? Load(string unit)
            {
                if (unit != "u01") return null;
                var art = _drawn.Load(DrawnUnits.Unit)!;
                art.Parts.Single().Set = unit;
                return art;
            }

            public void Free(UnitArt art) => _drawn.Free(art);
        }
    }
}
