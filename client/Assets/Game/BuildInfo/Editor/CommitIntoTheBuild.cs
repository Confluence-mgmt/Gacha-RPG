using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Game.BuildInfo.Editor
{
    /// <summary>
    /// Writes the commit and the number of the build into every build. The files are made in Library, which is never committed, so a build changes nothing in the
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
            var number = Path.Combine(folder, "number.txt");
            File.WriteAllText(number, PlayerSettings.Android.bundleVersionCode.ToString(CultureInfo.InvariantCulture));
            buildPlayerContext.AddAdditionalPathToStreamingAssets(number, BuildStamp.NumberFile);
        }
    }
}
