using System.IO;
using Game.App;
using Game.Quests;
using UnityEngine;

namespace Game.Story
{
    /// <summary>Lets the pages of the quests open the scenes of config/story.json.</summary>
    public static class StoryFeature
    {
        /// <summary>It belongs to the account, and Boot takes it away with it (AccountPlaces).</summary>
        private static string Folder => Path.Combine(Application.persistentDataPath, "story");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            AccountPlaces.Add("Story", () => Folder);
            Use(Folder);
        }

        /// <summary>Where KitArt finds those that no other look brings.</summary>
        private static bool HasPicture(string id) => Resources.Load<Texture2D>("Looks/Plain/Pictures/" + id) != null;

        /// <summary>A test brings a folder of its own.</summary>
        public static void Use(string folder)
        {
            var scenes = new StageScenes(() => PackedFiles.TextAsync(StoryFile.Path), new StoryMemory(folder, () => SignIn.Player, text => Debug.LogWarning("Story: " + text)), HasPicture, Debug.LogException);
            (QuestPlaces.Scenes, QuestPlaces.ReadAgain) = (scenes.Tick, scenes.ReadAgain);
        }
    }
}
