using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Strings;
using Game.UiKit;

namespace Game.Boot
{
    /// <summary>
    /// The month of birth, then the year, then both once more. It starts empty, takes every year, and says nothing about what depends
    /// on it: README.md has what Google and Apple ask. What is typed lies nowhere but here until the yes, and then waits with the requests until the server has it (WaitingRequests.AgeCall).
    /// </summary>
    public sealed class AgeQuestion
    {
        private const string MonthKey = "month-", YearKey = "year-";
        private const float Top = 640, Foot = Top + 960;

        private enum Ask { Month, Year, Both }

        private Ask _ask;
        private string _year = "";
        private string? _wrong;

        /// <summary>1 to 12. 0: none yet.</summary>
        public int Month { get; private set; }

        /// <summary>0: not typed to the end.</summary>
        public int Year => _year.Length == 4 ? int.Parse(_year, CultureInfo.InvariantCulture) : 0;

        /// <summary>The server says that nobody is born then. It is said where it is typed, and what was typed stays.</summary>
        /// <param name="code">One of PrivacyErrorCodes.</param>
        public void Wrong(string code) => (_ask, _wrong) = (Ask.Year, code);

        /// <summary>True: the player said yes to both, and they can go.</summary>
        public bool Tap(string id)
        {
            if (_ask == Ask.Month)
            {
                if (Number(id, MonthKey) is { } month) Month = month;
                else if (id == "next" && Month > 0) _ask = Ask.Year;
            }
            else if (_ask == Ask.Year)
            {
                if (Number(id, YearKey) is { } digit && _year.Length < 4) (_year, _wrong) = (_year + digit, null);
                else if (id == "erase" && _year.Length > 0) (_year, _wrong) = (_year.Substring(0, _year.Length - 1), null);
                else if (id == "back") _ask = Ask.Month;
                else if (id == "next" && _year.Length == 4) _ask = Ask.Both;
            }
            else if (id == "change") _ask = Ask.Month;
            else return id == "send";
            return false;
        }

        public IReadOnlyList<Element> Parts(StringTable texts)
        {
            var parts = new List<Element> { One("box", "pop-up", 60, Top, 960, 1130, texts.Text(TextIds.Age)) };
            void Say(string id, float y, float height, string role, string text) =>
                parts.Add(new Element { Id = id, Part = "text", At = "middle", Numbers = new[] { 110, y, 860, height }, Text = text, Role = role, Align = "center", On = role == "body" });
            void Next(float x, float width, bool ready)
            {
                var next = One("next", "main-button", x, Foot, width, 130, texts.Text(TextIds.Next));
                if (!ready) next.Tint = "off";
                parts.Add(next);
            }
            switch (_ask)
            {
                case Ask.Month:
                    Say("ask", Top + 140, 100, "body", texts.Text(TextIds.AgeMonth));
                    for (var i = 0; i < 12; i++)
                    {
                        var month = One(MonthKey + (i + 1), "tab", 104 + 292 * (i % 3), Top + 270 + 160 * (i / 3), 284, 140, texts.Text(TextIds.Months + (i + 1)));
                        if (i + 1 == Month) month.State = State.Selected;
                        parts.Add(month);
                    }
                    Next(330, 420, Month > 0);
                    break;
                case Ask.Year:
                    Say("ask", Top + 140, 100, "body", texts.Text(_wrong == null ? TextIds.AgeYear : TextIds.Refused + _wrong));
                    Say("year", Top + 250, 110, "title", _year.PadRight(4, '-'));
                    for (var i = 0; i < 11; i++)
                    {
                        // As on a phone: 1 to 9, then the 0 in the middle, and beside it the way to take one back.
                        var at = i < 9 ? i : i + 1;
                        var (id, words) = i < 10 ? (YearKey + (i + 1) % 10, ((i + 1) % 10).ToString(CultureInfo.InvariantCulture)) : ("erase", texts.Text(TextIds.AgeErase));
                        parts.Add(One(id, "tab", 104 + 292 * (at % 3), Top + 380 + 142 * (at / 3), 284, 130, words));
                    }
                    parts.Add(One("back", "second-button", 110, Foot, 410, 130, texts.Text(TextIds.Back)));
                    Next(560, 410, _year.Length == 4);
                    break;
                default:
                    Say("ask", Top + 140, 100, "body", texts.Text(TextIds.AgeBoth));
                    Say("chosen", Top + 440, 110, "title", texts.Text(TextIds.AgeChosen, ("month", texts.Text(TextIds.Months + Month)), ("year", _year)));
                    // Not under the finger that has just tapped "next": a second tap must not say yes.
                    parts.Add(One("send", "main-button", 110, Foot, 410, 130, texts.Text(TextIds.Send)));
                    parts.Add(One("change", "second-button", 560, Foot, 410, 130, texts.Text(TextIds.Change)));
                    break;
            }
            return parts;
        }

        private static Element One(string id, string part, float x, float y, float width, float height, string text) =>
            new Element { Id = id, Part = part, At = "middle", Numbers = new[] { x, y, width, height }, Text = text };

        private static int? Number(string id, string key) =>
            id.StartsWith(key, StringComparison.Ordinal) && int.TryParse(id.Substring(key.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : (int?)null;
    }
}
