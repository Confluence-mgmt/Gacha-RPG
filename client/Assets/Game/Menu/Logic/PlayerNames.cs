using System;
using System.Globalization;
using System.Linq;
using System.Text;
using Game.Contracts;
using Game.Strings;
using Game.UiKit;

namespace Game.Menu
{
    /// <summary>
    /// How players are called, on every screen. A name is text of somebody else: nothing in it styles or steers what stands around it, and
    /// each sign can be seen. Two can have the same one, so the six digits stand near it. Whoever has none is "Player" and the digits.
    /// In the headings' font many letters are missing: write a name only in a role that Role gives, or in body.
    /// </summary>
    public static class PlayerNames
    {
        /// <summary>The place that opens the window for the own name: PlayerNameScreen.</summary>
        public const string Place = "PlayerName";

        /// <summary>Digits are six, also 004242.</summary>
        public static string Digits(int tag) => tag.ToString("000000", CultureInfo.InvariantCulture);

        /// <summary>Luna, or Player 004242.</summary>
        public static string Short(StringTable words, string name, int tag) => name == "" ? words.Text(TextIds.PlayerNobody, ("tag", Digits(tag))) : Plain(name);

        /// <summary>For one line alone, as in a question: Luna #004242.</summary>
        public static string Full(StringTable words, string name, int tag) => name == "" ? Short(words, name, tag) : words.Text(TextIds.PlayerFull, ("name", Plain(name)), ("tag", Digits(tag)));

        /// <summary>The line below Short, with the digits behind it when they do not stand in the name already.</summary>
        public static string Line(StringTable words, string line, string name, int tag) => name == "" ? line : words.Text(TextIds.PlayerLine, ("line", line), ("tag", Digits(tag)));

        /// <summary>
        /// The same words in signs that our fonts have. What nobody sees or what turns the writing becomes a question mark, and so does what
        /// has no picture. A letter with an accent that is missing loses only that.
        /// </summary>
        public static string Plain(string name)
        {
            var plain = new StringBuilder(name.Length);
            for (var i = 0; i < name.Length; i++)
            {
                if (char.IsHighSurrogate(name[i]) && i + 1 < name.Length && char.IsLowSurrogate(name[i + 1])) i++;
                if (Has(name[i])) plain.Append(name[i]);
                else if (IsAccent(name[i])) { }
                else if (!char.IsSurrogate(name[i]) && name[i] < 0xFFFE && name[i].ToString().Normalize(NormalizationForm.FormD)[0] is var letter && Has(letter)) plain.Append(letter);
                else plain.Append('?');
            }
            return plain.ToString();
        }

        /// <summary>The largest of the roles in which these words surely fit, or the smallest one.</summary>
        public static string Role(Look look, string text, float width, params string[] roles) =>
            roles.FirstOrDefault(role => Wide(text) * look.Role(role).Size <= width) ?? roles[roles.Length - 1];

        /// <summary>For a narrow place with two lines: a word that is too long for one of them goes on in the next.</summary>
        public static string Broken(Look look, string text, float width, string role) => string.Join(" ", text.Split(' ').Select(word =>
        {
            if (Wide(word) * look.Role(role).Size <= width) return word;
            var middle = word.Length / 2;
            while (middle < word.Length && IsAccent(word[middle])) middle++;
            return word.Substring(0, middle) + "\n" + word.Substring(middle);
        }));

        /// <summary>The rule, and the day of the next change when the player has to wait for it. Null: there are no names in this version.</summary>
        public static string? Rule(MenuDesk desk)
        {
            if (!(desk.Config.PlayerNames is { } rules)) return null;
            var rule = desk.Words.Text(TextIds.PlayerRule, ("most", rules.Name.MaxLetters), ("days", rules.ChangeDays));
            return Waits(desk) is { } next ? rule + "\n" + next : rule;
        }

        /// <summary>Another name can be chosen now, as far as the last answer of the server says.</summary>
        public static bool CanChoose(MenuDesk desk) => desk.Player.Loaded && (desk.Player.Name.Refused == null || desk.Player.Name.Refused == PlayerNamesErrorCodes.TooSoon && Waits(desk) == null);

        /// <summary>Such as "Next change on 12 January 2027". On the last day before it the hours, since nobody knows by the date alone when it begins. Null: no waiting.</summary>
        private static string? Waits(MenuDesk desk)
        {
            var next = desk.Player.Name.Refused == PlayerNamesErrorCodes.TooSoon ? desk.Player.Name.NextChangeAtMs : 0;
            var left = next - desk.Now.ToUnixTimeMilliseconds();
            if (left <= 0) return null;
            var time = desk.Left(next); // also so that the page is written anew when it is over
            if (left < 86_400_000) return desk.Words.Text(TextIds.PlayerNextIn, ("time", time));
            var day = DateTimeOffset.FromUnixTimeMilliseconds(next);
            return desk.Words.Text(TextIds.PlayerNextOn, ("day", day.Day), ("month", desk.Words.Text(TextIds.PlayerMonth + day.Month)), ("year", day.Year));
        }

        /// <summary>The letters that names can have and that all fonts for words and numbers have (LettersTests knows the files). The rest of these pages is missing there.</summary>
        private static bool Has(char sign) => sign >= ' ' && sign <= '~' || sign >= '\u00A1' && sign <= '\u017E' && sign != '\u00AD' && Missing.IndexOf(sign) < 0
            || sign >= '\u1EA0' && sign <= '\u1EF9' || sign >= '\u1E80' && sign <= '\u1E85' || Others.IndexOf(sign) >= 0;

        private const string Missing = "\u0114\u0115\u012C\u0132\u0133\u0138\u013F\u0140\u0149\u014E\u014F", Others = "\u01A0\u01A1\u01AF\u01B0\u01CD\u01CE\u01D3\u01D4\u0218\u0219\u021A\u021B\u2018\u2019";

        private static bool IsAccent(char sign) => CharUnicodeInfo.GetUnicodeCategory(sign) == UnicodeCategory.NonSpacingMark;

        /// <summary>At most so wide, in heights of the letters. By kinds of letters, since only Unity knows the font: its widest one of each kind, and 6 of 100 more as Unity measures them.</summary>
        private static float Wide(string text) => text.Sum(sign =>
            "WŴẀẂẄÆŒæœm".IndexOf(sign) >= 0 ? .86f : "MwŵẁẃẅƏ#".IndexOf(sign) >= 0 ? .7f : char.IsUpper(sign) ? .6f : sign == ' ' ? .2f : sign <= '~' || char.IsLetter(sign) ? .52f : 1) * 1.06f;
    }
}
