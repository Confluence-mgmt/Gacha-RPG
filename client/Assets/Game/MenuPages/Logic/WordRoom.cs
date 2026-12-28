using System.Linq;
using Game.UiKit;

namespace Game.MenuPages
{
    /// <summary>How high a place for many words has to be, without asking the letters: a little more than they need. HelpTests and LicencePageTests hold it against the font.</summary>
    internal static class WordRoom
    {
        /// <summary>size: of the letters, as the look has them for the role.</summary>
        public static float High(string text, float width, float size) => Wrap.Lines(text, width, line => Wide(line) * size).Count * size * Wrap.Lead + 8;

        /// <summary>In shares of the size. Capitals and digits are wider.</summary>
        private static float Wide(string line) => line.Sum(c => c is >= 'a' and <= 'z' ? .47f : c == ' ' ? .26f : .62f);
    }
}
