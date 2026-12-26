using System;
using System.Collections;
using Game.App;
using Game.Contracts;
using Game.Net;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Boot.Tests
{
    /// <summary>Needs Unity: play mode. The real scenes, views and buttons, with a stand-in for the network and the secure storage.</summary>
    public sealed class BootSceneTests
    {
        private TestPhone _phone = null!;

        [SetUp]
        public void NewPhone() => (_phone, _asks, _deletes) = (new TestPhone(), false, false);

        [TearDown]
        public void RealPhoneAgain() => _phone.Dispose();

        [UnityTest]
        public IEnumerator ShowsServerValue()
        {
            _phone.Player.Rank.Rank = 12;
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return Until(() => Shown("Top/Rank") == "Rank 12");
            Assert.AreEqual(SceneNames.Home, SceneManager.GetActiveScene().name);
            Assert.IsTrue(SignIn.IsIn);
            StringAssert.StartsWith("2026-12-25 15:03:", SignIn.Now.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture));
            yield return Until(() => Shown("title") == null);
            Assert.IsNull(Shown("status"), "the start screen is gone");
        }

        [UnityTest]
        public IEnumerator OfflineThenRetry()
        {
            _phone.Server.Offline = true;
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return Until(() => Shown("box") == "No connection");
            Assert.AreEqual(SceneNames.Boot, SceneManager.GetActiveScene().name);
            Assert.AreEqual("Retry", Shown("retry"));
            Assert.IsNull(Shown("start-new"));

            _phone.Server.Offline = false;
            Press("retry");
            yield return Until(() => Shown("Top/Rank") == "Rank 42");
        }

        [UnityTest]
        public IEnumerator ALostSecretAsksThePlayer()
        {
            _phone.Store.Trouble = SecretState.Lost;
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return Until(() => Shown("start-new") != null);
            Assert.IsEmpty(_phone.Server.Arrived);
            Press("start-new");
            yield return Until(() => Shown("Top/Rank")?.StartsWith("Rank", StringComparison.Ordinal) == true);
        }

        /// <summary>A developer presses Play in the Home scene.</summary>
        [UnityTest]
        public IEnumerator HomeSignsInByItself()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Shown("Top/Rank") == "Rank 42");
        }

        /// <summary>The month, the year and both once more, with real taps. Then Home comes.</summary>
        [UnityTest]
        public IEnumerator TheFirstStartAsksForTheMonthAndYearOfBirth()
        {
            Asks();
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return Until(() => Shown("month-5") == "May", "the question");
            Assert.IsFalse(SignIn.IsIn);
            yield return Go("month-5", () => Finger.Part("month-5")?.State == State.Selected, "May is chosen");
            yield return Go("next", () => Shown("year") == "----", "the year");
            var year = "";
            foreach (var digit in "1998")
            {
                year += digit;
                yield return Go("year-" + digit, () => Shown("year") == year.PadRight(4, '-'), year);
            }
            yield return Go("next", () => Shown("chosen") == "May 1998", "both once more");
            yield return Go("send", () => Shown("Top/Rank") == "Rank 42", "Home");
            yield return Until(() => Shown("title") == null, "the start screen to go");
            Assert.IsTrue(SignIn.IsIn);
        }

        /// <summary>The first page comes over Home, and is there again when the app is started once more. Only Start leads on.</summary>
        [UnityTest]
        public IEnumerator ADeletedAccountStaysDeleted()
        {
            Deletes();
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Shown("Top/Rank") == "Rank 42" && Shown("title") == null, "Home");
            Delete();
            yield return Until(() => Shown("start") == "Start", "the first page over Home");
            yield return Until(() => Shown("Top/Rank") == null, "the menus to go");
            Assert.IsFalse(SignIn.IsIn);
            _phone.CloseTheApp();
            var calls = _phone.Server.Calls.Length;
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return Until(() => Shown("start") == "Start", "the first page after a new start");
            Assert.AreEqual(SceneNames.Boot, SceneManager.GetActiveScene().name);
            Assert.AreEqual((calls, 0), (_phone.Server.Calls.Length, _phone.Server.Players));
            _phone.Player.Rank.Rank = 1;
            yield return Go("start", () => Shown("Top/Rank") == "Rank 1", "Home of the new player");
            Assert.AreEqual(1, _phone.Server.Players);
        }

        /// <summary>No menus are there, and the first page comes all the same. Start leads Home, not back into the fight.</summary>
        [UnityTest]
        public IEnumerator ItComesInFrontOfAFightToo()
        {
            Deletes();
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Shown("Top/Rank") == "Rank 42" && Shown("title") == null, "Home");
            yield return SceneManager.LoadSceneAsync(SceneNames.Battle, LoadSceneMode.Single);
            for (var i = 0; i < 5; i++) yield return null;
            Assert.IsNull(Shown("title"), "a fight is not disturbed");
            Delete();
            yield return Until(() => Shown("start") == "Start", "the first page over the fight");
            var frame = UnityEngine.Object.FindFirstObjectByType<SceneFrame>();
            Assert.Greater(((UnityEngine.UIElements.IRuntimePanel)frame.Menu.panel).panelSettings.sortingOrder, frame.GetComponentInChildren<Canvas>().sortingOrder, "and over its buttons");
            _phone.Player.Rank.Rank = 1;
            yield return Go("start", () => Shown("Top/Rank") == "Rank 1", "Home of the new player");
            Assert.AreEqual(SceneNames.Home, SceneManager.GetActiveScene().name);
        }

        [UnityTest, Category(Captures.Category)]
        public IEnumerator AgeMonthPicture() => Captures.Of("start-age-month", () => OpenAge(() => Shown("month-5") != null));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator AgeYearPicture() => Captures.Of("start-age-year", () => OpenAge(() => Shown("year") != null, "month-5", "next"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator AccountGonePicture() => Captures.Of("start-gone", OpenGone);

        /// <summary>For each glass a new start. The taps are said to the flow: here only the picture counts.</summary>
        private IEnumerator OpenAge(Func<bool> there, params string[] taps)
        {
            if (!_asks) Asks();
            _phone.CloseTheApp();
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return Until(() => Shown("month-5") != null, "the question");
            foreach (var tap in taps) _ = BootFeature.Flow.TapAgeAsync(tap);
            yield return Until(there, "the page of the question");
        }

        private IEnumerator OpenGone()
        {
            if (!_deletes)
            {
                Deletes();
                yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
                yield return Until(() => Shown("Top/Rank") == "Rank 42" && Shown("title") == null, "Home");
                Delete();
            }
            _phone.CloseTheApp();
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return Until(() => Shown("start") == "Start", "the first page");
        }

        private bool _asks, _deletes;

        private void Asks()
        {
            _asks = true;
            var answered = false;
            PrivacyInfo Now() => new PrivacyInfo { AgeAnswered = answered, Band = answered ? PlayerAgeBand.Adult : (PlayerAgeBand?)null };
            _phone.Server.Read("IPrivacyService/GetPrivacy", Now).Change<AnswerAgeRequest, PrivacyInfo>("IPrivacyService/AnswerAge", _ =>
            {
                answered = true;
                return Now();
            });
        }

        private void Deletes()
        {
            _deletes = true;
            _phone.Server.Change<DeleteAccountRequest, DeletionInfo>("IPrivacyService/DeleteAccount", _ =>
            {
                _phone.Server.Erase();
                return new DeletionInfo { IsDone = true };
            });
        }

        private static async void Delete()
        {
            try { await GameNet.Server.Service<IPrivacyService>().DeleteAccount(new DeleteAccountRequest { RequestId = Guid.NewGuid(), Choice = DeletionChoice.Now, Seen = new DeletionWarningInfo() }); }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>As a player does it: again only after a second without any effect, because a page that is drawn anew is deaf for one frame.</summary>
        private static IEnumerator Go(string button, Func<bool> done, string step)
        {
            var again = 0f;
            return Until(() =>
            {
                if (done()) return true;
                if (Time.realtimeSinceStartup >= again && Finger.Tap(button)) again = Time.realtimeSinceStartup + 1;
                return false;
            }, step + " after " + button);
        }

        /// <summary>The words of a part, or null when it is not there.</summary>
        private static string? Shown(string id) => Finger.Part(id)?.Text;

        private static void Press(string id) => Assert.IsTrue(Finger.Tap(id), id + " takes no tap");

        private static IEnumerator Until(Func<bool> done, string step = "it")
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
