using System.IO;
using UnityEditor.Build;
using UnityEngine;

namespace Game.Boot.Editor
{
    /// <summary>
    /// Takes /strings along into every build, without a copy in the project that could grow old. This is Unity's own way for
    /// files outside of the project (manual, BuildPlayerProcessor.PrepareForBuild). A missing file stops the build.
    /// </summary>
    public sealed class TextsIntoTheBuild : BuildPlayerProcessor
    {
        public override void PrepareForBuild(BuildPlayerContext buildPlayerContext)
        {
            foreach (var name in GameTexts.Files)
                buildPlayerContext.AddAdditionalPathToStreamingAssets(
                    Path.GetFullPath(Path.Combine(Application.dataPath, "../..", GameTexts.Folder, name)), GameTexts.Folder + "/" + name);
        }
    }
}
