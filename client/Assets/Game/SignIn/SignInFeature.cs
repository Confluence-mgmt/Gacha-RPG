using System;
using System.Collections.Generic;
using System.Diagnostics;
using Game.App;
using Game.Contracts;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Game.PhoneSignIn
{
    /// <summary>Has the one SignInWindows of the app, with the windows that this phone and this build have, and gives it the time in every scene.</summary>
    public sealed class SignInFeature : IFeature
    {
        private static SignInWindows? _windows;

        public string Id => "SignIn";
        public int Order => 0;

        public static SignInWindows Windows => _windows ??= Make(Phones());

        /// <summary>For tests of other features: their own windows. Null: the real ones again.</summary>
        public static void Use(IReadOnlyDictionary<LoginProvider, ISignInPhone>? phones)
        {
            _windows?.Cancel();
            _windows = phones == null ? null : Make(phones);
        }

        private static SignInWindows Make(IReadOnlyDictionary<LoginProvider, ISignInPhone> phones)
        {
            var watch = Stopwatch.StartNew();
            return new SignInWindows(phones, () => Application.internetReachability != NetworkReachability.NotReachable, () => watch.Elapsed);
        }

        /// <summary>A fault in here means "not available", never an app that does not start.</summary>
        private static Dictionary<LoginProvider, ISignInPhone> Phones()
        {
            var phones = new Dictionary<LoginProvider, ISignInPhone>();
            try
            {
                var file = Resources.Load<TextAsset>("sign-in-settings");
                var settings = file == null ? SignInSettings.Nothing : SignInSettings.Read(file.text);
#if UNITY_EDITOR
                foreach (var provider in new[] { LoginProvider.Apple, LoginProvider.Google }) phones[provider] = new EditorOnlySignIn(provider);
#elif UNITY_ANDROID
                if (settings.GoogleServerClientId.Length > 0 && new AndroidGoogle(settings.GoogleServerClientId) is { IsInTheBuild: true } google) phones[LoginProvider.Google] = google;
#elif UNITY_IOS
                if (settings.AppleIsSetUp) phones[LoginProvider.Apple] = new AppleSignIn();
                if (settings.GoogleIphoneClientId.Length > 0) phones[LoginProvider.Google] = new GoogleOnIphone(settings.GoogleIphoneClientId, new AppleWebWindow(), new WebPost());
#endif
            }
            catch (Exception e)
            {
                phones.Clear();
                Debug.LogWarning("sign-in is not available: " + (e is FormatException ? e.Message : e.GetType().Name));
            }
            return phones;
        }

        public void OnScene(SceneFrame frame) => frame.gameObject.AddComponent<SignInKeeper>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            _windows = null;
            Features.Add(new SignInFeature());
        }
    }

    [DisallowMultipleComponent]
    internal sealed class SignInKeeper : MonoBehaviour
    {
        private void Update() => SignInFeature.Windows.Tick();
    }
}
