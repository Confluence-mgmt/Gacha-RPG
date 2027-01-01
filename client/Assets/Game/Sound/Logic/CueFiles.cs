using System;
using Game.App;

namespace Game.Audio
{
    /// <summary>Where the sound of each cue comes from: Resources/Cues. Another file under the same name takes its place, without a change in code. Without one it is silent.</summary>
    public static class CueFiles
    {
        /// <summary>At most so many versions of one.</summary>
        public const int Most = 4;

        /// <summary>In a folder Resources, such as Cues/chest_open. Its other versions are Cues/chest_open_2 to _4.</summary>
        public static string Of(Cue cue, int version = 0) => "Cues/" + Name(cue) + (version == 0 ? "" : "_" + (version + 1));

        /// <summary>A great moment: the music steps back a little.</summary>
        public static bool NeedsRoom(Cue cue) => cue is Cue.Claim or Cue.ChestOpen or Cue.Swipe or Cue.GrowWord or Cue.LevelUp or Cue.Defeat or Cue.Warning or Cue.Roar;

        /// <summary>In small letters, with _ between the words and before a number.</summary>
        internal static string Name(Enum it)
        {
            var name = "";
            foreach (var c in it.ToString()) name += (char.IsUpper(c) || char.IsDigit(c)) && name != "" ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString();
            return name;
        }
    }
}
