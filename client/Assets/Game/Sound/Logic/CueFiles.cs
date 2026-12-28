using System;
using Game.App;

namespace Game.Audio
{
    /// <summary>
    /// Where the sound of each cue comes from. A real file with the right name always wins, without a change in code. Without one it is silent, for the stand-ins made by
    /// our own code are off in the app (ruling R112): they stay for tests and for whoever wants to hear that something is said at the right moment.
    /// </summary>
    public static class CueFiles
    {
        /// <summary>The one switch. True: every cue without a file has its stand-in. Set it here, before the app starts, and never commit it as true (SoundTests.TheStandInsAreOff).</summary>
        public static bool StandInsAreOn { get; set; } = false;

        /// <summary>In a folder Resources, such as Cues/chest_open.</summary>
        public static string Of(Cue cue) => "Cues/" + Name(cue);

        /// <summary>In small letters, with _ between the words and before a number.</summary>
        internal static string Name(Enum it)
        {
            var name = "";
            foreach (var c in it.ToString()) name += (char.IsUpper(c) || char.IsDigit(c)) && name != "" ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString();
            return name;
        }

        /// <summary>The stand-ins that are needed. Null: there is a file, or it is silent. Slow, so beside the main thread.</summary>
        public static float[]?[] StandIns(bool[] hasFile, bool areOn) => Array.ConvertAll((Cue[])Enum.GetValues(typeof(Cue)), cue => areOn && !hasFile[(int)cue] ? CueSounds.Make(cue) : null);
    }
}
