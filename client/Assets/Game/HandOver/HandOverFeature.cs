using System;
using Game.App;
using UnityEngine;

namespace Game.HandOver
{
    /// <summary>Has the one FileHandOver of the app, gives it the time in every scene, and lets it clear up at the start.</summary>
    public sealed class HandOverFeature : IFeature
    {
        private static FileHandOver? _files;
        private static IPhoneWindow? _phone;
        private static bool _asked;

        public string Id => "HandOver";
        public int Order => 0;

        /// <summary>Null: nobody here can ask the player for a place, as on a computer without the editor.</summary>
        public static FileHandOver? Files
        {
            get
            {
                if (Phone is { } phone) _files ??= new FileHandOver(phone, () => SignIn.IsIn ? SignIn.Player : (Guid?)null, problem => Debug.LogWarning(problem));
                return _files;
            }
        }

        /// <summary>Where the file lies while it is handed over. Boot takes it away with the account (AccountPlaces). Empty: nowhere.</summary>
        public static string Folder => Phone?.Folder ?? "";

        /// <summary>For tests: another phone, as after a new start of the app. Null: the real one again.</summary>
        public static void Use(IPhoneWindow? phone) => (_files, _phone, _asked) = (null, phone, phone != null);

        private static IPhoneWindow? Phone
        {
            get
            {
                if (_asked) return _phone;
                _asked = true;
                try
                {
#if UNITY_EDITOR
                    _phone = new EditorOnlyWindow();
#elif UNITY_ANDROID
                    _phone = new AndroidWindow();
#elif UNITY_IOS
                    _phone = new AppleWindow();
#endif
                }
                catch (Exception e) { Debug.LogException(e); }
                return _phone;
            }
        }

        public void OnScene(SceneFrame frame)
        {
            if (Files != null) frame.gameObject.AddComponent<HandOverKeeper>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            Use(null);
            AccountPlaces.Add("HandOver", () => Folder);
            Features.Add(new HandOverFeature());
        }
    }

    [DisallowMultipleComponent]
    internal sealed class HandOverKeeper : MonoBehaviour
    {
        private void Update() => HandOverFeature.Files?.Tick();
    }
}
