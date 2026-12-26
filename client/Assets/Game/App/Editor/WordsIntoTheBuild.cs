using System.IO;
using UnityEditor.Build;
using UnityEngine;

namespace Game.App.Editor
{
    /// <summary>
    /// Takes every file of words along into every build, and a list of them. No copy lies in the project that could grow old: this is
    /// Unity's own way for files outside of it (manual, BuildPlayerProcessor.PrepareForBuild). A missing file stops the build.
    /// A feature with files of another kind does the same in its own folder, with the path from the root of the repo as the name.
    /// </summary>
    public sealed class WordsIntoTheBuild : BuildPlayerProcessor
    {
        public override void PrepareForBuild(BuildPlayerContext buildPlayerContext)
        {
            var files = WordFiles.In(PackedFiles.Repo);
            foreach (var file in files) buildPlayerContext.AddAdditionalPathToStreamingAssets(Path.Combine(PackedFiles.Repo, file), file);
            // Library is never committed, so a build changes nothing in the project.
            var list = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/word-files.txt"));
            File.WriteAllText(list, string.Join("\n", files));
            buildPlayerContext.AddAdditionalPathToStreamingAssets(list, WordFiles.ListFile);
        }
    }
}
