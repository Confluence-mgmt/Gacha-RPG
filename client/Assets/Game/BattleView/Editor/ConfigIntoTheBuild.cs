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
            var config = Path.GetFullPath(Path.Combine(Application.dataPath, "../..", GameConfigText.Folder));
            var names = ConfigFiles.NamesIn(config);
            foreach (var name in names)
                buildPlayerContext.AddAdditionalPathToStreamingAssets(Path.Combine(config, name + ".json"), GameConfigText.Folder + "/" + name + ".json");
            // A phone cannot look into a folder. Made in Library, as BuildInfo/Editor/CommitIntoTheBuild.cs does.
            var made = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ConfigNames"));
            Directory.CreateDirectory(made);
            var list = Path.Combine(made, GameConfigText.NameList);
            File.WriteAllText(list, string.Join("\n", names));
            buildPlayerContext.AddAdditionalPathToStreamingAssets(list, GameConfigText.Folder + "/" + GameConfigText.NameList);
        }
    }
}
