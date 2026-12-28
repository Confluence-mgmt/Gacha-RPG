using System;
using System.Collections;
using System.IO;
using Game.App;
using Game.Boot.Tests;
using Game.Comfort;
using Game.Contracts;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.MenuPages.Tests
{
    /// <summary>Needs Unity: play mode. The real Home scene with a stand-in for the network. The rules are tested without Unity in Logic.</summary>
    public sealed class MenuPagesSceneTests
    {
        private TestPhone _phone = null!;
        private string _comfort = "";

        [SetUp]
        public void NewPhone()
        {
            _comfort = Path.Combine(Application.temporaryCachePath, "comfort-" + Guid.NewGuid().ToString("N") + ".json");
            _phone = new TestPhone();
            _phone.Player.WithMenuPages();
            _phone.Player.WithSocial();
            _phone.Player.Name = new MyNameReply { Name = "WWWWWWWWWWWW", Tag = 4242 }; // the widest one, in the bar of every picture
        }

        [TearDown]
        public void RealPhoneAgain()
        {
            _phone.Dispose();
            GameComfort.Use(null);
            if (File.Exists(_comfort)) File.Delete(_comfort);
        }

        [UnityTest, Category(Captures.Category)]
        public IEnumerator MenuPicture() => Captures.Of("menu", () => Open("Column/Options", "Tabs/Menu"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator OptionsPicture() => Captures.Of("options", () => Open("Volume/music", "Tabs/Menu", "Column/Options"));

        /// <summary>The same page with the largest words and the shapes of the elements, as the player has set them on it.</summary>
        [UnityTest, Category(Captures.Category)]
        public IEnumerator LargeOptionsPicture()
        {
            GameComfort.Use(new ComfortSettings(_comfort, Debug.LogWarning) { TextSize = TextSize.VeryLarge, ElementShapes = true });
            return Captures.Of("options-large", () => Open("Volume/music", "Tabs/Menu", "Column/Options"),
                exceptions: "[{ \"check\": \"token\", \"id\": \"*\", \"reason\": \"larger than the tokens say, because the player wants it\" }]");
        }

        [UnityTest, Category(Captures.Category)]
        public IEnumerator HelpPicture() => Captures.Of("help", () => Open("Words/elements", "Tabs/Menu", "Column/Help"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator LicencesPicture() => Captures.Of("licences", () => Open("Text/0/0", "Tabs/Menu", "Column/Licences", "Licence/0"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator LoginRewardsPicture() => Captures.Of("login-rewards", () => Open("Day/login_new/0", "Tabs/Menu", "Column/LoginRewards"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator FriendsPicture() => Captures.Of("friends", () => Open("Person/0", "Tabs/Menu", "Column/Friends"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator PersonalDataPicture() => Captures.Of("personal-data", () => Open("Delete", "Tabs/Menu", "Column/PersonalData"));

        /// <summary>The window of PlayerNameScreen. It stands here because an assembly of its own costs one more start of Unity.</summary>
        [UnityTest, Category(Captures.Category)]
        public IEnumerator NamePicture() => Captures.Of("player-name", () => Open("Field", "Tabs/Menu", "Column/Player", "PlayerName"));

        /// <summary>Signed in and at Home, then through these buttons, and there when the last one is. The menus stand where the glass before left them.</summary>
        private static IEnumerator Open(string there, params string[] taps)
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("Tabs/Home") != null && Finger.Part("title") == null, "the menus");
            yield return Go("Tabs/Home", "Figure");
            yield return Until(() => Finger.Part("Top/Gold")?.Text == "184,250", "the player");
            for (var i = 0; i < taps.Length; i++) yield return Go(taps[i], i + 1 < taps.Length ? taps[i + 1] : there);
        }

        /// <summary>
        /// As a player does it: again, if nothing happened, because a page that is drawn anew is deaf for one frame. Not with every
        /// frame: an arrow would turn on and on, and a switch back again.
        /// </summary>
        private static IEnumerator Go(string button, string there)
        {
            var again = 0f;
            return Until(() =>
            {
                if (Finger.Part(there) != null) return true;
                if (Time.realtimeSinceStartup >= again && Finger.Tap(button)) again = Time.realtimeSinceStartup + 1;
                return false;
            }, there + " after " + button);
        }

        private static IEnumerator Until(Func<bool> done, string step)
        {
            var end = Time.realtimeSinceStartup + 20;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail(step + " did not come in 20 seconds: " + Finger.Everything());
                yield return null;
            }
        }
    }
}
