using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Game.UiKit
{
    /// <summary>
    /// Every part in every state, on pages that fit on the smallest phone. It is laid out here and not by hand, so that a new part in
    /// Parts needs one line in gallery.json and nothing else.
    /// </summary>
    public static class Gallery
    {
        public const string Next = "Next", Back = "Back";
        private const float Left = 32, Wide = Placing.DrawnWidth - 2 * Left, Top = 376, End = 1820, Gap = 28, Head = 76, Caption = 44;
        private static readonly State[] States = (State[])Enum.GetValues(typeof(State));

        public static IReadOnlyList<ScreenLayout> Pages(string json, Func<string, string, string> words)
        {
            var pages = new List<ScreenLayout>();
            var page = new List<Element>();
            var y = Top;
            foreach (var sample in (JArray)JObject.Parse(json)["samples"]!)
            {
                var size = sample["size"]!.ToObject<float[]>()!;
                var perRow = Math.Min(States.Length, (int)((Wide + Gap) / (Math.Max(size[0], 150) + Gap)));
                var rows = (States.Length + perRow - 1) / perRow;
                var rowHeight = Math.Max(size[1], 124) + Caption + Gap;
                void Turn()
                {
                    pages.Add(Finish(page, pages.Count));
                    page = new List<Element>();
                    y = Top;
                }

                // A part stays on one page if it can. A very high one goes on on the next.
                if (page.Count > 0 && y + Head + rows * rowHeight > End) Turn();
                var name = Name(sample);
                for (var row = 0; row < rows; row++)
                {
                    if (row > 0 && y + rowHeight > End) Turn();
                    if (row == 0 || page.Count == 0)
                    {
                        page.Add(Text(name + (row == 0 ? "/Name" : "/Name again"), new Box(Left, y, Wide, 56), name, "section", "left"));
                        y += Head;
                    }
                    for (var i = row * perRow; i < Math.Min(States.Length, (row + 1) * perRow); i++)
                    {
                        var cell = Wide / perRow;
                        var left = Left + cell * (i % perRow);
                        var e = ScreenLayout.Parse(new JObject { ["screen"] = "", ["elements"] = new JArray(Bare(sample)) }.ToString(), words).Elements[0];
                        e.Id = name + " " + States[i];
                        e.State = States[i];
                        e.Numbers = new[] { left + (cell - size[0]) / 2, y + (rowHeight - Caption - Gap - size[1]) / 2, size[0], size[1] };
                        page.Add(e);
                        page.Add(Text(e.Id + "/State", new Box(left, y + rowHeight - Caption - Gap + 14, cell, Caption), States[i].ToString(), "quiet", "center"));
                    }
                    y += rowHeight;
                }
            }
            pages.Add(Finish(page, pages.Count));
            return pages;
        }

        private static JObject Bare(JToken sample)
        {
            var e = (JObject)sample.DeepClone();
            e.Remove("size");
            e["id"] = "x";
            e["rect"] = new JArray(0, 0, 1, 1);
            return e;
        }

        /// <summary>"unit-card" in the form "battle" is "Unit card, battle".</summary>
        private static string Name(JToken sample)
        {
            var name = ((string)sample["part"]!).Replace('-', ' ');
            var form = (string?)sample["form"];
            return char.ToUpperInvariant(name[0]) + name.Substring(1) + (form == null ? "" : ", " + form);
        }

        private static Element Text(string id, Box box, string text, string role, string align) => new Element
        {
            Id = id,
            Part = "text",
            Numbers = new[] { box.X, box.Y, box.Width, box.Height },
            Text = text,
            Role = role,
            Align = align,
        };

        private static ScreenLayout Finish(List<Element> page, int number)
        {
            page.Insert(0, new Element { Id = "Ground", Part = "art", At = "fill", Art = "ground", Tint = "night", Numbers = new float[4] });
            page.Insert(1, new Element { Id = "Title", Part = "title-plate", Numbers = new float[] { 0, 260, 700, 92 }, Text = "Parts", Text2 = "Page " + (number + 1) });
            page.Add(new Element { Id = Back, Part = "second-button", Form = "back", At = "bottom", Numbers = new float[] { 16, 2096, 300, 130 }, Text = "Back" });
            page.Add(new Element { Id = Next, Part = "main-button", At = "bottom", Numbers = new float[] { 764, 2096, 300, 130 }, Text = "Next" });
            return new ScreenLayout("parts-" + (number + 1), page);
        }
    }
}
