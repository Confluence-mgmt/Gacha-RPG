using System.Collections.Generic;

namespace Game.App
{
    /// <summary>The four scenes, in the order of the build list. A new screen is a feature, never a fifth scene.</summary>
    public static class SceneNames
    {
        public const string Boot = "Boot";
        public const string Home = "Home";
        public const string Battle = "Battle";
        public const string ArtLab = "ArtLab";

        public static readonly IReadOnlyList<string> All = new[] { Boot, Home, Battle, ArtLab };
    }
}
