using System.Linq;
using Game.Menu;
using Game.Strings;

namespace Game.Home
{
    /// <summary>What a gift or a mission brings, in words that fit beside a button.</summary>
    internal static class Contents
    {
        /// <summary>"Gold x5,000, Fury Seed x3". When there are more than most of them: "Gold x5,000 and 2 more".</summary>
        public static string Of(StringTable words, int most, params (string Id, long Count)[] things)
        {
            var shown = things.Length <= most ? things.Length : 1;
            var named = string.Join(", ", things.Take(shown).Select(t => words.Text(TextIds.Thing, ("name", Things.Name(words, t.Id)), ("count", Written.Number(t.Count)))));
            return things.Length == shown ? named : words.Text(TextIds.ThingsMore, ("things", named), ("count", things.Length - shown));
        }
    }
}
