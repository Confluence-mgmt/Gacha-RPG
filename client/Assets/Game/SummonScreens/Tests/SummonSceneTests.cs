using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.App;
using Game.Boot.Tests;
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
            _places = MenuPlaces.Only(SummonPlaces.All(new PullMemory(_folder, Assert.Fail)).Prepend(MenuPlaces.Find(MenuFrame.Home)!).ToArray());
        }

        [TearDown]
        public void RealPhoneAgain()
        {
            _places?.Dispose();
            _places = null;
            UnitLibrary.Use(null);
            _phone.Dispose();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [UnityTest, Category(Captures.Category)]
        public IEnumerator SummonPicture() => Captures.Of("summon", OpenList);

        [UnityTest, Category(Captures.Category)]
        public IEnumerator BannerPicture() => Captures.Of("banner", () => OpenBanner());

        [UnityTest, Category(Captures.Category)]
        public IEnumerator ChancesPicture() => Captures.Of("chances", () => After("Details", "Line/0"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator PricePicture() => Captures.Of("summon-price", () => After("Multi", "Yes"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator BellPicture() => Captures.Of("bell", OpenBell);

        /// <summary>The bell rings by a real finger's tap, skips and shows what came, in the real scene.</summary>
        [UnityTest]
        public IEnumerator FromTheTabToTheResult()
        {
            _summon.Next.Enqueue(FakeSummon.One("u02", SummonTier.Star4));
            yield return OpenBanner();
            yield return Until(() => Finger.Tap("Single"));
            yield return Until(() => Finger.Tap("Yes"));
            yield return Until(() => Finger.Tap("Ring"));
            yield return Until(() => Finger.Part("Card/1") != null);
            Assert.AreEqual(1, _summon.Done.Count);
            yield return Until(() => Finger.Tap("Close"));
            yield return Until(() => Finger.Part("Card/1") == null && Finger.Part("Single") != null);
            Assert.IsEmpty(Directory.GetFiles(_folder));
        }

        /// <summary>A unit that has its pictures plays its own Skill on the stage, frame by frame, and leaves nothing behind.</summary>
        [UnityTest]
        public IEnumerator AUnitWithArtPlaysItsOwnMoves()
        {
            UnitLibrary.Use(new Lent());
            yield return OpenBanner();
            yield return Until(() => Finger.Tap("Next"));
            var menu = UnityEngine.Object.FindObjectsByType<SceneFrame>(FindObjectsSortMode.None).Single().Menu;
            VisualElement? Figure() => menu.Q("Stage/Ground")?.Q("Figure of the unit");
            var seen = new HashSet<Sprite>();
            yield return Until(() =>
            {
                if (Figure() is { } figure && figure[0].style.backgroundImage.value.sprite is { } sprite) seen.Add(sprite);
                return seen.Count > 5;
            });
            yield return Until(() => Finger.Tap("Next"));
            yield return Until(() => Finger.Part("Stage/Level")?.Text != null);
            Assert.IsNull(Figure());
            yield return Until(() => Finger.Tap("Back"));
            yield return Until(() => Finger.Part("Banner/ba_lim") != null);
            Assert.IsTrue(seen.All(s => s == null), "the pictures are free again");
        }

        private static IEnumerator OpenList()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("Top/Gold")?.Text == "184,250" && Finger.Part("title") == null);
            yield return Until(() => Finger.Tap("Tabs/Summon"));
            yield return Until(() => Finger.Part("Banner/ba_lim") != null);
        }

        private static IEnumerator OpenBanner()
        {
            yield return OpenList();
            yield return Until(() => Finger.Tap("Banner/ba_lim"));
            yield return Until(() => Finger.Part("Dots") != null);
        }

        private static IEnumerator After(string tap, string part)
        {
            yield return OpenBanner();
            yield return Until(() => Finger.Tap(tap));
            yield return Until(() => Finger.Part(part) != null);
        }

        private static IEnumerator OpenBell()
        {
            yield return After("Single", "Yes");
            yield return Until(() => Finger.Tap("Yes"));
            yield return Until(() => Finger.Part("Ring") != null);
        }

        private static IEnumerator Until(Func<bool> done)
        {
            var end = Time.realtimeSinceStartup + 20;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("after 20 seconds: " + Finger.Everything());
                yield return null;
            }
        }

        /// <summary>The drawn puppet of the frame player, lent to the first unit.</summary>
        private sealed class Lent : IUnitSource
        {
            private readonly DrawnSource _drawn = new DrawnSource();

            public IReadOnlyList<string> Names => new[] { "u01" };
            public UnitArt? Load(string unit) => unit == "u01" ? _drawn.Load(DrawnUnits.Unit) : null;
            public void Free(UnitArt art) => _drawn.Free(art);
        }
    }
}
