using System;
using System.Collections.Generic;

namespace Game.UiKit
{
    /// <summary>Breaks words into lines, once for both UI systems, so that a text never breaks differently in one of them.</summary>
    public static class Wrap
    {
        /// <summary>From one line to the next, in heights of the letters.</summary>
        public const float Lead = 1.2f;

        public static IReadOnlyList<string> Lines(string text, float width, Func<string, float> measure)
        {
            var lines = new List<string>();
            foreach (var part in text.Split('\n'))
            {
                var line = "";
                foreach (var word in part.Split(' '))
                {
                    var longer = line == "" ? word : line + " " + word;
                    if (line != "" && measure(longer) > width)
                    {
                        lines.Add(line);
                        line = word;
                    }
                    else line = longer;
                }
                lines.Add(line);
            }
            return lines;
        }

        /// <summary>The place of one line in the box of the text.</summary>
        public static Box Row(Box box, float size, int index) => new Box(box.X, box.Y + index * size * Lead, box.Width, size * Lead);
    }
}
