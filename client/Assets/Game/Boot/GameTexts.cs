using System;
using System.IO;
using System.Threading.Tasks;
using Game.Strings;
using UnityEngine;
using UnityEngine.Networking;

namespace Game.Boot
{
    /// <summary>
    /// Every word a player sees comes from /strings. In the editor it is read from there. A build takes the two files along as
    /// streaming assets: Boot/Editor/TextsIntoTheBuild.cs.
    /// </summary>
    public static class GameTexts
    {
        public const string Folder = "strings";

        public static readonly string[] Files = { "names.en.json", "text.en.json" };

        private static Task<StringTable>? _table;

        /// <summary>Never fails. Without the files every text shows as [[missing:id]], and the log says why.</summary>
        public static Task<StringTable> LoadAsync() => _table ??= ReadAsync();

        private static async Task<StringTable> ReadAsync()
        {
            try { return StringTable.Load(await ReadFileAsync(Files[0]), await ReadFileAsync(Files[1]), Debug.LogError); }
            catch (Exception e)
            {
                Debug.LogException(e);
                return StringTable.Load("{}", "{}");
            }
        }

        private static async Task<string> ReadFileAsync(string name)
        {
#if UNITY_EDITOR
            await Task.CompletedTask;
            return File.ReadAllText(Path.Combine(Application.dataPath, "../..", Folder, name));
#else
            // On Android the files lie inside the packed app, and only a web request can open them there. On iOS it wants a scheme.
            var place = Application.streamingAssetsPath + "/" + Folder + "/" + name;
            using var request = UnityWebRequest.Get(place.Contains("://") ? place : "file://" + place);
            var work = request.SendWebRequest();
            while (!work.isDone) await Task.Yield();
            return request.result == UnityWebRequest.Result.Success ? request.downloadHandler.text : throw new IOException(name + ": " + request.error);
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget() => _table = null;
    }
}
