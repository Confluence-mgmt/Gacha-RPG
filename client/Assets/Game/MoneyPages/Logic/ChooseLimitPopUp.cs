using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.MenuPages;
using Game.UiKit;

namespace Game.MoneyPages
{
    /// <summary>The player types whole dollars, or takes the limit away. It says before that what a lower and a higher one mean.</summary>
    internal sealed class ChooseLimitPopUp : MenuPopUp
    {
        /// <summary>Up to 99,999 dollars. A digit can be two signs for the machine.</summary>
        private const int MostDigits = 5;

        private readonly SpendingInfo _now;
        private readonly Action<long?> _choose;
        private readonly Field _amount = new Field(MostDigits * 2, TypingKind.Number);

        public ChooseLimitPopUp(SpendingInfo now, Action<long?> choose) => (_now, _choose) = (now, choose);

        /// <summary>Null: nothing that is a number is typed.</summary>
        private long? Cents => Dollars(_amount.Text) is { } dollars ? dollars * 100 : (long?)null;

        /// <summary>
        /// The keyboard of an Arab, Persian or Indian phone brings digits of its own. Unicode knows what each of them is worth (category Nd). Anything
        /// else is no number, also a fraction or a small raised digit.
        /// </summary>
        internal static long? Dollars(string typed)
        {
            long all = 0;
            var digits = 0;
            for (var i = 0; i < typed.Length; i += char.IsSurrogatePair(typed, i) ? 2 : 1)
            {
                var worth = CharUnicodeInfo.GetUnicodeCategory(typed, i) == UnicodeCategory.DecimalDigitNumber ? (int)CharUnicodeInfo.GetNumericValue(typed, i) : -1;
                if (worth < 0 || ++digits > MostDigits) return null;
                all = all * 10 + worth;
            }
            return digits > 0 ? all : (long?)null;
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var text = _now.RaiseRefused != null ? words.Text(TextIds.ChooseOnlyLower) : words.Text(TextIds.ChooseAbout, ("days", Said.Days(Desk, _now.RaiseWaitMs)));
            if (_now.RaiseWaits) text += " " + words.Text(TextIds.ChooseAgain);
            var none = _now.LimitCents != null && _now.RaiseRefused == null && !(_now.RaiseWaits && _now.RaiseToCents == null);
            var high = Said.High(Desk, text, 840);
            var all = high + (none ? 690 : 540);
            var top = 1140 - all / 2;
            yield return Make.Part("Box", "pop-up", "middle", 60, top, 960, all, e => e.Text = words.Text(TextIds.ChooseTitle));
            yield return Make.Text("Words", "middle", 120, top + 146, 840, high, text, "body", "center", true);
            var y = top + 170 + high;
            yield return Make.Part("Amount", "list-row", "middle", 104, y, 872, 150, e =>
                (e.Text, e.Text2) = (Cents is { } cents ? Said.Dollars(cents) : _amount.Text == "" ? words.Text(TextIds.AmountEmpty) : _amount.Text, words.Text(TextIds.Amount)));
            y += 176;
            yield return Make.Part("Close", "second-button", "middle", 110, y, 410, 130, e => e.Text = words.Text(Menu.TextIds.Close));
            yield return Make.Part("Set", "main-button", "middle", 560, y, 410, 130, e =>
            {
                e.Text = words.Text(TextIds.Next);
                if (Cents == null) e.Tint = "off";
            });
            if (none) yield return Make.Part("None", "second-button", "middle", 190, y + 150, 700, 130, e => e.Text = words.Text(TextIds.ChooseNone));
        }

        public override void Tick(float milliseconds)
        {
            if (_amount.Tick()) Show();
        }

        public override void Left() => _amount.End();

        public override void Tapped(string id)
        {
            if (id == "Amount" || id == "Set" && Cents == null)
            {
                _amount.Begin(Desk.Words.Text(TextIds.Amount));
                return;
            }
            if (id != "Close" && id != "Set" && id != "None") return;
            var wanted = id == "Set" ? Cents : null;
            Desk.Close(this);
            if (id != "Close") _choose(wanted);
        }
    }
}
