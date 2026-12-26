using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Game.Config;
using UnityEngine;
using UnityEngine.Networking;

namespace Game.BattleView
{
    /// <summary>
    /// The shipped /config on the phone. In the editor it is read from there. A build takes the files along as streaming assets:
    /// BattleView/Editor/ConfigIntoTheBuild.cs. The server never trusts it: a fight that was played with another config has another end.
    /// </summary>
    public static class GameConfigText
    {
        public const string Folder = "config";
        /// <summary>The names of the files, one in a line. Only a build has it.</summary>
        public const string NameList = "files.txt";

        private static Task<GameConfig>? _config;

        /// <summary>Read once for the whole run of the app. After a failure the next call tries again.</summary>
        public static Task<GameConfig> LoadAsync() =>
            _config == null || _config.IsFaulted || _config.IsCanceled ? _config = ReadAsync() : _config;

        private static async Task<GameConfig> ReadAsync()
        {
            var texts = new Dictionary<string, string>();
#if UNITY_EDITOR
            var names = ConfigFiles.NamesIn(Path.Combine(Application.dataPath, "../..", Folder));
#else
            var names = (await ReadFileAsync(NameList)).Split('\n');
#endif
            foreach (var name in names) texts.Add(name, await ReadFileAsync(name + ".json"));
            // Turning it into tables takes a moment. Nothing in there knows Unity.
            return await Task.Run(() => ConfigLoader.Load(new ConfigFiles(texts)));
        }

        private static async Task<string> ReadFileAsync(string name)
        {
#if UNITY_EDITOR
            await Task.CompletedTask;
            return File.ReadAllText(Path.Combine(Application.dataPath, "../..", Folder, name));
#else
            // As Boot/GameTexts: on Android the files lie inside the packed app, and iOS wants a scheme.
            var place = Application.streamingAssetsPath + "/" + Folder + "/" + name;
            using var request = UnityWebRequest.Get(place.Contains("://") ? place : "file://" + place);
            var work = request.SendWebRequest();
            while (!work.isDone) await Task.Yield();
            return request.result == UnityWebRequest.Result.Success ? request.downloadHandler.text : throw new IOException(name + ": " + request.error);
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget() => _config = null;
    }
}
