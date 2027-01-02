using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;
using Grpc.Core;

namespace Game.MenuPages
{
    /// <summary>
    /// The month and the year of birth. It starts empty, says nothing about what depends on it, and shows both once more before they
    /// go. The app keeps neither: when the answer is there, they are forgotten.
    /// </summary>
    public sealed class AgePopUp : MenuPopUp
    {
        private const string Month = "Month/";

        private readonly Action<PrivacyInfo> _done;
        private readonly Field _year = new Field(4, TypingKind.Number);
        private int _month;
        private bool _again;

        public AgePopUp(Action<PrivacyInfo> done) => _done = done;

        private int? Year => _year.Text.Length == 4 && int.TryParse(_year.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var year) ? year : (int?)null;

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part("Box", "pop-up", "middle", 60, 480, 960, 1220, e => (e.Text, e.Text2) = (words.Text(TextIds.Age), words.Text(_again ? TextIds.AgeAgain : TextIds.AgeAsk)));
            if (_again)
            {
                yield return Make.Text("Chosen", "middle", 110, 960, 860, 110, words.Text(TextIds.AgeChosen, ("month", words.Text(TextIds.Months + _month)), ("year", _year.Text)), "title", "center");
                yield return Make.Part("Change", "second-button", "middle", 110, 1530, 410, 130, e => e.Text = words.Text(TextIds.Change));
                yield return Make.Part("Send", "main-button", "middle", 560, 1530, 410, 130, e => e.Text = words.Text(TextIds.Send));
                yield break;
            }
            for (var i = 0; i < 12; i++)
            {
                var month = i + 1;
                yield return Make.Part(Month + month, "tab", "middle", 104 + 292 * (i % 3), 734 + 144 * (i / 3), 284, 126, e =>
                {
                    (e.Means, e.Text) = (month.ToString(), words.Text(TextIds.Months + month));
                    if (month == _month) e.State = State.Selected;
                });
            }
            yield return Make.Part("Year", "list-row", "middle", 104, 1310, 872, 140, e => (e.Icon, e.Text, e.Text2) = ("clock", _year.Text == "" ? words.Text(TextIds.YearEmpty) : _year.Text, words.Text(TextIds.Year)));
            yield return Make.Part("Close", "second-button", "middle", 110, 1530, 410, 130, e => e.Text = words.Text(Menu.TextIds.Close));
            yield return Make.Part("Next", "main-button", "middle", 560, 1530, 410, 130, e =>
            {
                e.Text = words.Text(TextIds.Next);
                if (_month == 0 || Year == null) e.Tint = "off";
            });
        }

        public override void Tick(float milliseconds)
        {
            if (_year.Tick()) Show();
        }

        public override void Left() => _year.End();

        public override void Tapped(string id)
        {
            if (id == "Close") Desk.Close(this);
            else if (id.StartsWith(Month, StringComparison.Ordinal)) _month = int.Parse(id.Substring(Month.Length), CultureInfo.InvariantCulture);
            else if (id == "Year") _year.Begin(Desk.Words.Text(TextIds.Year));
            else if (id == "Next" && _month > 0 && Year != null) _again = true;
            else if (id == "Change") _again = false;
            else if (id == "Send" && _again) Send();
            Show();
        }

        private void Send()
        {
            var salt = new byte[32];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(salt);
            _ = Desk.ChangeAsync(new AnswerAgeRequest { RequestId = Guid.NewGuid(), Year = Year!.Value, Month = _month, Salt = salt }, (s, r) => s.Service<IPrivacyService>().AnswerAge(r), reply =>
            {
                _month = 0;
                _year.Set("");
                Desk.Close(this);
                Here.Again();
                _done(reply);
            }, Refused);
        }

        /// <summary>A mistake in typing is put right here. One that was answered before closes the question.</summary>
        private bool Refused(RpcException refusal)
        {
            _again = false;
            if (PrivacyRefused.Of(refusal)?.Now is { AgeAnswered: true } now)
            {
                Desk.Close(this);
                _done(now);
            }
            else Show();
            return false;
        }
    }
}
