using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.MenuPages;
using Game.Net;
using Game.Quests;
using Game.UiKit;
using Grpc.Core;

namespace Game.RoomScreens
{
    /// <summary>Into the room of somebody else, with one tap: an open room of the guild, a friend who is online, or a code that was copied. A code can be typed too.</summary>
    public sealed class JoinPage : DoorPage
    {
        /// <summary>Rooms open and close: so often the lists are asked for while the page stands there.</summary>
        public const float EveryMs = 15_000;

        private readonly LongList _list = new LongList("Row", 1, new Box(57, 850, 966, 128), 0, 142);
        private GuildRoomInfo[] _rooms = Array.Empty<GuildRoomInfo>();
        private FriendInfo[] _friends = Array.Empty<FriendInfo>();
        private Dictionary<Guid, FriendRoomInfo> _open = new Dictionary<Guid, FriendRoomInfo>(); // by the entry of the friend
        private ITyping? _typing;
        private string _code = "";
        private string? _stage; // of the room that he tapped
        private bool _loaded, _asksLists;
        private float _since;

        public override string? Title => Desk.Words.Text(TextIds.Join);

        /// <summary>Nobody waits: what else one does with others, and before that is open, what else there is. On a lower glass it would lie below the end, where nobody sees it.</summary>
        public override string? LeadsTo => !_loaded || Rows > 0 || Desk.GlassHigh < Placing.DrawnHeight - Placing.DrawnAbove - Placing.DrawnBelow ? null : MenuFrame.LeadPlace(Desk, "Raid") != null ? "Raid" : "Missions";

        private int Rows => _rooms.Length + _friends.Length;

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part("Typed/Plate", "panel", "top", 30, 520, 1020, 290, e => e.Text = words.Text(TextIds.Code));
            yield return Make.Part("Typed", "second-button", "top", 58, 646, 470, 120, e => e.Text = _code == "" ? words.Text(TextIds.TypeCode) : _code);
            yield return Make.Part("Paste", "second-button", "top", 546, 646, 220, 120, e => e.Text = words.Text(TextIds.Paste));
            yield return Make.Part("JoinCode", "main-button", "top", 784, 646, 238, 120, e =>
            {
                e.Text = words.Text(TextIds.JoinButton);
                if (Asks) e.State = State.Loading;
                else if (RoomPlaces.CodeIn(_code) == null) e.Tint = "off";
            });
            if (_loaded && Rows == 0)
                yield return Make.Part("None", "empty-state", "list", 57, 850, 966, 500, e => (e.Icon, e.Text, e.Text2) = ("friend", words.Text(TextIds.NoOpen), words.Text(TextIds.NoOpenAbout)));
            foreach (var e in _list.Parts(Rows, Row, Pushed)) yield return e;
        }

        private Element Row(int index)
        {
            var words = Desk.Words;
            var e = new Element { Part = "list-row" };
            if (Asks) e.State = State.Loading;
            if (index < _rooms.Length)
            {
                var room = _rooms[index];
                (e.Means, e.Icon, e.Text, e.Text2) = (room.Code, "guild", Stages.Name(Desk, room.Stage), words.Text(TextIds.GuildRoom, ("players", room.Players), ("most", room.MostPlayers)));
            }
            else if (index - _rooms.Length < _friends.Length)
            {
                var friend = _friends[index - _rooms.Length];
                var line = _open.TryGetValue(friend.Id, out var open) ? words.Text(TextIds.FriendRoom, ("stage", Stages.Name(Desk, open.Stage))) : words.Text(TextIds.FriendOnline, ("rank", friend.Rank));
                (e.Means, e.Icon, e.Text, e.Text2) = (friend.Id.ToString(), "friend", PlayerNames.Short(words, friend.Name, friend.Tag), PlayerNames.Line(words, line, friend.Name, friend.Tag));
                if (open != null) e.Text3 = words.Text(TextIds.Seats, ("players", open.Players), ("most", open.MostPlayers));
            }
            return e;
        }

        protected override async Task LoadListsAsync()
        {
            if (_asksLists) return;
            _asksLists = true;
            try
            {
                // Whoever may have no friends or is in no guild has an empty list, and the code still works.
                try
                {
                    var all = await Desk.Server.Service<IFriendService>().GetFriends();
                    _open = all.Rooms.ToDictionary(r => r.Friend);
                    _friends = all.Friends.Where(f => f.Online || _open.ContainsKey(f.Id)).OrderBy(f => !_open.ContainsKey(f.Id)).ToArray();
                }
                catch (RpcException e) when (ServerFaults.Of(e) == ServerFault.Refused) { (_friends, _open) = (Array.Empty<FriendInfo>(), new Dictionary<Guid, FriendRoomInfo>()); }
                try { _rooms = (await Desk.Server.Service<IGuildService>().GetGuild()).Guild?.Rooms.Where(r => r.Players < r.MostPlayers).ToArray() ?? Array.Empty<GuildRoomInfo>(); }
                catch (RpcException e) when (ServerFaults.Of(e) == ServerFault.Refused) { _rooms = Array.Empty<GuildRoomInfo>(); }
                _loaded = true;
            }
            finally { (_asksLists, _since) = (false, 0); }
            Show();
        }

        public override void Tick(float milliseconds)
        {
            base.Tick(milliseconds);
            foreach (var e in _list.Walked(Pushed)) Change(e);
            if (_typing != null)
            {
                var text = _typing.Text;
                if (!_typing.Open) _typing = null;
                if (text != _code)
                {
                    _code = text;
                    Show();
                }
            }
            _since += milliseconds;
            if (_since >= EveryMs && _loaded) _ = LookAgainAsync();
        }

        /// <summary>Nobody asked for it, so nobody is told when it does not work.</summary>
        private async Task LookAgainAsync()
        {
            _since = 0;
            try { await LoadListsAsync(); }
            catch (RpcException) { }
        }

        public override void Tapped(string id)
        {
            if (id == "Typed") _typing ??= Typing.Start(_code, Desk.Words.Text(TextIds.Code), 24, TypingKind.Code);
            else if (id == "Paste")
            {
                if (RoomPlaces.CodeIn(RoomPlaces.Paste()) is { } copied) Join(copied);
                else Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.Code), Desk.Words.Text(TextIds.PasteNone), Desk.Words.Text(Menu.TextIds.Close)));
            }
            else if (id == "JoinCode")
            {
                if (RoomPlaces.CodeIn(_code) is { } typed) Join(typed);
                else Tapped("Typed");
            }
            else if (_list.IndexOf(id) is { } index)
            {
                _stage = index < _rooms.Length ? _rooms[index].Stage : _open.TryGetValue(_friends[index - _rooms.Length].Id, out var his) ? his.Stage : null;
                if (index < _rooms.Length) Join(_rooms[index].Code, _stage);
                else
                {
                    var friend = _friends[index - _rooms.Length].Id;
                    Enter(session => session.JoinAsync(friend));
                }
            }
        }

        /// <summary>Full, begun or gone since the list was read: it says which, the list is asked for anew, and strangers for the same fight are one tap away.</summary>
        protected override bool LeadsOn(string code)
        {
            if (_stage is { } stage && (code == RoomsErrorCodes.Full || code == RoomsErrorCodes.NoRoom || code == RoomsErrorCodes.Started) && RoomPlaces.Why(Desk, code) is { } why)
            {
                _ = LookAgainAsync();
                var words = Desk.Words;
                return Desk.Open(new MessagePopUp(words.Text(Menu.TextIds.RefusedTitle), why + " " + words.Text(TextIds.OrAnyone), words.Text(Menu.TextIds.Close), words.Text(TextIds.Anyone), () => GoToStrangers(stage)));
            }
            return false;
        }

        private void Join(string code, string? stage = null)
        {
            _stage = stage;
            _typing?.Close();
            (_typing, _code) = (null, code);
            Enter(session => session.JoinAsync(code));
        }

        /// <summary>The keyboard would stay over the room.</summary>
        public override void Covered()
        {
            _typing?.Close();
            _typing = null;
        }
    }
}
