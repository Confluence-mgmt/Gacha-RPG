using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace Game.App
{
    /// <summary>
    /// The one place that says where the app keeps its files: a folder that no other app, file manager or cable reaches and that is in no backup.
    /// Unity's own folder is public on Android and in the backup on iOS. The rules are in Logic/PrivateFolder.cs.
    /// </summary>
    public static class PhoneFolder
    {
        private static string? _path;

        /// <summary>The first call moves what an older version left in the old folder. From the main thread.</summary>
        public static string Path => _path ??= PrivateFolder.Open(Find, Old, Report);

        /// <summary>What an older version may have left of the account in the old folder. Boot takes it away with the account.</summary>
        public static string[] OldOfTheAccount() => PrivateFolder.OldOfTheAccount(Path, Old);

        /// <summary>The note of the player in the old folder, when it could not be moved and is not over. Null: there is none that counts.</summary>
        public static string? OldAccountNote() => PrivateFolder.OldAccountNote(Path, Old, Report);

        private static void Report(string text) => Debug.LogWarning("phone folder: " + text);

        private static string Old => Application.persistentDataPath;

#if UNITY_ANDROID && !UNITY_EDITOR
        /// <summary>https://developer.android.com/reference/android/content/Context#getNoBackupFilesDir()</summary>
        private static string? Find()
        {
            using var folder = AndroidApplication.currentContext.Call<AndroidJavaObject>("getNoBackupFilesDir");
            return folder?.Call<string>("getPath") is { } path ? path + "/kept" : null;
        }
#elif UNITY_IOS && !UNITY_EDITOR
        private static string? Find() => GamePhoneFolder();

        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern string? GamePhoneFolder();
#else
        /// <summary>On a computer it is the folder of whoever works there.</summary>
        private static string? Find() => Old;
#endif

        /// <summary>The editor can start the game twice without loading the code anew.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            _path = null;
            AccountPlaces.AddMemory("PhoneFolder", band => PrivateFolder.AccountIsGone(Path, Old, Report, band));
        }
    }
}
