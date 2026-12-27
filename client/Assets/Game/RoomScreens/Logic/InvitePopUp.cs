using System.Collections.Generic;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.RoomScreens
{
    /// <summary>How the others find this room, and its code to send along.</summary>
    public sealed class InvitePopUp : MenuPopUp
    {
        private readonly string _code;
        private readonly RoomKind _kind;
        private bool _copied;

        public InvitePopUp(string code, RoomKind kind) => (_code, _kind) = (code, kind);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var about = _kind switch
            {
                RoomKind.Friends => TextIds.InviteFriends,
                RoomKind.Guild => TextIds.InviteGuild,
                RoomKind.Public => TextIds.InvitePublic,
                _ => TextIds.InviteCode,
            };
            yield return Make.Part("Box", "pop-up", "middle", 60, 740, 960, 780, e => (e.Text, e.Text2) = (words.Text(TextIds.Invite), words.Text(about)));
            yield return Make.Part("Share/Code", "name-plate", "middle", 240, 1100, 600, 130, e => (e.Text, e.Role) = (_code, "title"));
            yield return Make.Part("Close", "second-button", "middle", 110, 1350, 410, 130, e => e.Text = words.Text(Menu.TextIds.Close));
            yield return Make.Part("Copy", "main-button", "middle", 560, 1350, 410, 130, e => e.Text = words.Text(_copied ? TextIds.Copied : TextIds.Copy));
        }

        public override void Tapped(string id)
        {
            if (id == "Close") Desk.Close(this);
            if (id != "Copy") return;
            RoomPlaces.Copy(_code);
            _copied = true;
            Show();
        }
    }
}
