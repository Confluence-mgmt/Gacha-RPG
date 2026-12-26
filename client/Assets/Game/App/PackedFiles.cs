using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
#if !UNITY_EDITOR
using UnityEngine.Networking;
#endif

namespace Game.App
{
    /// <summary>
    /// Files of the repo that the game needs on the phone, such as strings/text.en.json. In the editor they are read where they lie.
    /// A build takes them along under the same path: see WordsIntoTheBuild for how a feature adds some.
    /// </summary>
    public static class PackedFiles
    {
        /// <summary>path: from the root of the repo.</summary>
        public static async Task<string> TextAsync(string path)
        {
#if UNITY_EDITOR
            await Task.CompletedTask;
            return File.ReadAllText(Path.Combine(Repo, path));
#else
            // On Android the files lie inside the packed app, and only a web request can open them there. On iOS it wants a scheme.
            var place = Application.streamingAssetsPath + "/" + path;
            using var request = UnityWebRequest.Get(place.Contains("://") ? place : "file://" + place);
            var work = request.SendWebRequest();
            while (!work.isDone) await Task.Yield();
            return request.result == UnityWebRequest.Result.Success ? request.downloadHandler.text : throw new IOException(path + ": " + request.error);
#endif
        }

#if UNITY_EDITOR
        public static string Repo => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));
#endif
    }
}
