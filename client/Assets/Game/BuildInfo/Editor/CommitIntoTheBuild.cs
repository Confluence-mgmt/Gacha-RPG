using System.IO;
using UnityEditor.Build;
using UnityEngine;

namespace Game.BuildInfo.Editor
{
    /// <summary>
    /// Writes the commit into every build. The file is made in Library, which is never committed, so a build changes nothing in the
    /// project. The same way as the texts: Boot/Editor/TextsIntoTheBuild.cs. Without git the build goes on and shows "?".
    /// </summary>
    public sealed class CommitIntoTheBuild : BuildPlayerProcessor
    {
        public override void PrepareForBuild(BuildPlayerContext buildPlayerContext)
        {
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/BuildInfo"));
            Directory.CreateDirectory(folder);
            var file = Path.Combine(folder, "commit.txt");
            File.WriteAllText(file, GitCommit.Read(Application.dataPath, Debug.LogWarning));
            buildPlayerContext.AddAdditionalPathToStreamingAssets(file, GitCommit.File);
        }
    }
}
