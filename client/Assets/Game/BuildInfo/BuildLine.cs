using System.Threading.Tasks;
using Game.App;
using UnityEngine;
#if !UNITY_EDITOR
using System.IO;
#endif

namespace Game.BuildInfo
{
    /// <summary>What Editor/CommitIntoTheBuild.cs wrote into this app. In the editor git says it.</summary>
    public static class BuildLine
    {
        public static async Task<string> ReadAsync() => BuildStamp.Line(Application.version, await NumberAsync(), await CommitAsync());

        internal static Task<string> CommitAsync() =>
#if UNITY_EDITOR
            Task.FromResult(GitCommit.Read(Application.dataPath, Debug.LogWarning));
#else
            FileAsync(GitCommit.File);
#endif

        private static Task<string> NumberAsync() =>
#if UNITY_EDITOR
            Task.FromResult("");
#else
            FileAsync(BuildStamp.NumberFile);

        /// <summary>Empty when it is not there: no small line may stop the app.</summary>
        private static async Task<string> FileAsync(string path)
        {
            try { return await PackedFiles.TextAsync(path); }
            catch (IOException e) { Debug.LogWarning(e.Message); }
            return "";
        }
#endif
    }
}
