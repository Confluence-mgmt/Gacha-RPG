using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game.App;
using Game.Contracts;
using Game.Menu;
using Game.MenuPages;
using Game.Net;
using Game.UiKit;
using Grpc.Core;

namespace Game.PlayerNameScreen
{
    /// <summary>
    /// The own name: one field, the rule, and what is wrong with the name right below it. It stays open with the words of the player until the server
    /// has taken them. Nothing opens it but the button on the player page, so nobody is asked for a name.
    /// </summary>
    public sealed class NamePopUp : MenuPopUp
    {
        private Field? _field;
        private string? _wrong;

        public static MenuPlace Place() => new MenuPlace(PlayerNames.Place, Open) { Feature = "PlayerNames" };

        /// <summary>The window, or why there is none now.</summary>
        private static void Open(MenuDesk desk)
        {
            if (!desk.Player.Loaded) return;
            var refused = desk.Player.Name.Refused;
            if (PlayerNames.CanChoose(desk)) desk.Open(new NamePopUp());
            else if (refused == PlayerNamesErrorCodes.TooSoon) desk.Open(new MessagePopUp(desk.Words.Text(TextIds.Title), PlayerNames.Rule(desk) ?? "", desk.Words.Text(Menu.TextIds.Close)));
            else desk.Say(refused!);
        }

        private int Most => Desk.Config.PlayerNames?.Name.MaxLetters ?? 0;

        /// <summary>It begins with the name that is there.</summary>
        private Field Typed
        {
            get
            {
                if (_field != null) return _field;
                _field = new Field(Most, TypingKind.Words);
                _field.Set(Desk.Player.Name.Name);
                return _field;
            }
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var typed = Typed.Text;
            yield return Make.Part("Box", "pop-up", "middle", 60, 680, 960, 860, e => (e.Text, e.Text2) = (words.Text(TextIds.Title), PlayerNames.Rule(Desk)));
            yield return Make.Part("Field", "list-row", "middle", 104, 960, 872, 150, e =>
                (e.Icon, e.Text, e.Text2) = ("friend", typed == "" ? words.Text(TextIds.Write) : PlayerNames.Plain(typed), words.Text(TextIds.Letters, ("count", typed.Length), ("most", Most))));
            if (_wrong != null) yield return Make.Text("Wrong", "middle", 110, 1128, 860, 210, _wrong, "low", "center", true);
            yield return Make.Part("Close", "second-button", "middle", 110, 1370, 410, 130, e => e.Text = words.Text(Menu.TextIds.Close));
            yield return Make.Part("Save", "main-button", "middle", 560, 1370, 410, 130, e =>
            {
                e.Text = words.Text(TextIds.Save);
                if (typed.Trim() == "") (e.Tint, e.Leads) = ("off", true); // to the field
            });
        }

        public override void Tick(float milliseconds)
        {
            if (!Typed.Tick()) return;
            _wrong = null; // it was about the words before
            Show();
        }

        public override void Left() => Typed.End();

        public override void Tapped(string id)
        {
            if (id == "Close") Desk.Close(this);
            else if (id == "Field" || id == "Save" && Typed.Text.Trim() == "") Typed.Begin(Desk.Words.Text(TextIds.Title));
            else if (id == "Save") Save();
        }

        private void Save()
        {
            Typed.End();
            _ = Desk.ChangeAsync(new ChooseNameRequest { RequestId = Guid.NewGuid(), Name = Typed.Text }, (s, r) => s.Service<IPlayerNameService>().ChooseName(r), reply =>
            {
                Desk.Close(this);
                Desk.Player.Take(reply);
            }, Refused);
        }

        /// <summary>What is about the name stands below the field. The rest the desk tells, as everywhere.</summary>
        private bool Refused(RpcException refusal)
        {
            var code = ServerFaults.CodeOf(refusal);
            if (!Stands) return false; // closed meanwhile: then the desk says it
            if (code == PrivacyErrorCodes.NotForThisAccount) Desk.Close(this); // the account is a child's since the page came up
            if (code == null || !code.StartsWith("player_names_", StringComparison.Ordinal) || !Desk.Words.HasText(Menu.TextIds.Refused + code)) return false;
            _wrong = Desk.Words.Text(Menu.TextIds.Refused + code);
            Cues.Say(Cue.Refused);
            Show();
            if (code == PlayerNamesErrorCodes.TooSoon) _ = LookAgainAsync();
            return true;
        }

        /// <summary>Another phone was faster: then the rule says the day.</summary>
        private async Task LookAgainAsync()
        {
            try { Desk.Player.Take(await Desk.Server.Service<IPlayerNameService>().GetMyName()); }
            catch (RpcException) { } // the words say it without the day too
        }
    }
}
