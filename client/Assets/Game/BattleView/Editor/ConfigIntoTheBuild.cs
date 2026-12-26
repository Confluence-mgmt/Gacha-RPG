using System.IO;
using Game.Config;
using UnityEditor.Build;
using UnityEngine;

namespace Game.BattleView.Editor
{
    /// <summary>Takes /config along into every build, as Boot/Editor/TextsIntoTheBuild.cs does with the texts. A missing file stops the build.</summary>
    public sealed class ConfigIntoTheBuild : BuildPlayerProcessor
    {
        public override void PrepareForBuild(BuildPlayerContext buildPlayerContext)
        {
            foreach (var name in ConfigFiles.Names)
                buildPlayerContext.AddAdditionalPathToStreamingAssets(
                    Path.GetFullPath(Path.Combine(Application.dataPath, "../..", GameConfigText.Folder, name + ".json")), GameConfigText.Folder + "/" + name + ".json");
        }
    }
}
