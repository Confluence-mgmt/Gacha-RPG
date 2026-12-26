using System;
using Game.UiKit;

namespace Game.Menu
{
    /// <summary>Short ways to write down parts in code. at: see Placing in UiKit.</summary>
    public static class Make
    {
        public static Element Part(string id, string part, string at, float x, float y, float width, float height, Action<Element>? more = null)
        {
            var e = new Element { Id = id, Part = part, At = at, Numbers = new[] { x, y, width, height } };
            more?.Invoke(e);
            return e;
        }

        public static Element Text(string id, string at, float x, float y, float width, float height, string? text, string role = "body", string align = "left", bool lines = false) =>
            Part(id, "text", at, x, y, width, height, e => (e.Text, e.Role, e.Align, e.On) = (text, role, align, lines));

        /// <summary>Nothing to see. It ends the window of a list, or keeps the last row clear of what lies over it.</summary>
        public static Element Room(string id, string at, float y, float height = 1) => Part(id, "text", at, 0, y, 1, height);
    }
}
