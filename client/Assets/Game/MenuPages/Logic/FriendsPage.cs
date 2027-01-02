using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.MenuPages
{
    /// <summary>Friends, who asked, whom the player asked, whom he met in battle and whom he blocked. A tap on somebody says what can be done.</summary>
    public sealed class FriendsPage : SocialPage
    {
        private const float First = 846;
        private readonly LongList _list = new LongList("Person", 1, new Box(60, First, 960, 150), 0, 166);
        private GetFriendsReply? _friends;
        private string _tab = "friends";

        private protected override PrivacyDoor Door => PrivacyDoor.Friends;

        public override string? Title => Desk.Words.Text(TextIds.Friends);
        public override string? LeadsTo => "Join";
        public override string? TitleCount => _friends == null || Closed ? null : Desk.Words.Text(TextIds.Of, ("done", _friends.Friends.Length), ("goal", _friends.MostFriends));
        public override string? Main => Closed ? null : Desk.Words.Text(TextIds.AskFriend);
        public override bool MainReady => _friends != null && _friends.NextSendMs <= Desk.Now.ToUnixTimeMilliseconds();

        private int Count => _friends is not { } f ? 0 : _tab switch
        {
            "waiting" => f.Waiting.Length,
            "sent" => f.Sent.Length,
            "met" => f.Met.Length,
            "blocked" => f.Blocked.Length,
            _ => f.Friends.Length,
        };

        private protected override IEnumerable<Element> Lists()
        {
            var words = Desk.Words;
            foreach (var e in Tabs(new[] { ("friends", null), ("waiting", Many(_friends?.Waiting.Length ?? 0)), ("sent", null), ("met", null), ("blocked", (string?)null) }, _tab)) yield return e;
            yield return Make.Part("Mine", "name-plate", "top", 60, 716, 640, 100, e => (e.Text, e.Role) = (_friends == null || _friends.Code == "" ? null : words.Text(TextIds.MyCode, ("code", Said.Code(_friends.Code))), "section"));
            yield return Make.Part("NewCode", "second-button", "top", 720, 704, 300, 124, e =>
            {
                e.Text = words.Text(TextIds.NewCode);
                if (_friends == null || _friends.Code == "") e.State = State.Disabled;
            });
            if (_friends == null)
            {
                foreach (var e in Coming(First)) yield return e;
                yield break;
            }
            if (Count == 0) yield return Nobody(First, TextIds.None + _tab);
            foreach (var e in _list.Parts(Count, Row, Pushed)) yield return e;
            if (_tab != "friends" || Count == 0 || MenuFrame.LeadPlace(Desk, LeadsTo!) != null) yield break;
            // Places that wait for a friend, as in the lists of heroes (T-280). They only show.
            var free = (int)(MenuFrame.Under(Desk, this, _list.Bottom(Count)) / (166 * MostStretch));
            for (var i = 0; i < free; i++) yield return Make.Part("Free/" + i, "art", "list", 60, _list.Bottom(Count) + 166 * i, 960, 150, e => (e.Art, e.Form) = ("row-off", "plate"));
        }

        private Element Row(int index)
        {
            var words = Desk.Words;
            var f = _friends!;
            var e = new Element { Part = "list-row", Icon = "friend" };
            switch (_tab)
            {
                case "waiting":
                    var waits = f.Waiting[index];
                    Called(waits.Name, waits.Tag, words.Text(Menu.TextIds.Rank, ("rank", waits.Rank)));
                    break;
                case "sent":
                    var sent = f.Sent[index];
                    var until = words.Text(TextIds.SentUntil, ("time", Desk.Left(sent.EndsAtMs)));
                    if (sent.Code == "") Called(sent.Name, sent.Tag, until);
                    else (e.Text, e.Text2) = (Said.Code(sent.Code), until);
                    break;
                case "met":
                    var met = f.Met[index];
                    Called(met.Name, met.Tag, words.Text(met.IsFriend ? TextIds.MetFriend : TextIds.MetInBattle));
                    break;
                case "blocked":
                    var blocked = f.Blocked[index];
                    e.Icon = "close";
                    Called(blocked.Name, blocked.Tag, words.Text(TextIds.BlockedOn, ("day", Said.Day(blocked.AtMs))));
                    break;
                default:
                    var friend = f.Friends[index];
                    Called(friend.Name, friend.Tag, words.Text(friend.Online ? TextIds.RankOnline : TextIds.RankAway, ("rank", friend.Rank)));
                    break;
            }
            return e;

            void Called(string name, int tag, string line) => (e.Text, e.Text2) = (PlayerNames.Short(words, name, tag), PlayerNames.Line(words, line, name, tag));
        }

        private string Asked(SentInfo sent) => sent.Code != "" ? Said.Code(sent.Code) : PlayerNames.Full(Desk.Words, sent.Name, sent.Tag);

        private protected override async Task LoadListsAsync()
        {
            _friends = await Desk.Server.Service<IFriendService>().GetFriends();
            Here.Heard(_friends);
            EndAt(_friends.Sent.Select(s => s.EndsAtMs).Append(_friends.NextSendMs));
        }

        public override void Tick(float milliseconds)
        {
            base.Tick(milliseconds);
            foreach (var e in _list.Walked(Pushed)) Change(e);
        }

        private protected override void ListTapped(string id)
        {
            if (!(_friends is { } f)) return;
            var words = Desk.Words;
            if (id.StartsWith(Tab, StringComparison.Ordinal))
            {
                _tab = id.Substring(Tab.Length);
                Desk.ToTop(this);
                Show();
            }
            else if (id == "NewCode")
                Desk.Open(new SurePopUp(words.Text(TextIds.NewCode), words.Text(TextIds.NewCodeAsk), words.Text(TextIds.NewCodeYes), () => Do(new ChangeFriendCodeRequest { RequestId = Guid.NewGuid(), SeenCode = f.Code }, (s, r) => s.Service<IFriendService>().ChangeFriendCode(r))));
            else if (id == MenuFrame.Main && !MainReady) Desk.Open(new MessagePopUp(words.Text(TextIds.AskFriend), words.Text(TextIds.AskLater, ("time", Desk.Left(f.NextSendMs))), words.Text(Menu.TextIds.Close)));
            else if (id == MenuFrame.Main) Desk.Open(new CodePopUp(words.Text(TextIds.AskFriend), words.Text(TextIds.AskFriendAbout), (code, popUp) => Ask(new AskFriendRequest { RequestId = Guid.NewGuid(), Code = code }, popUp)));
            else if (_list.IndexOf(id) is { } index && index < Count) Open(f, index);
        }

        private void Open(GetFriendsReply f, int index)
        {
            var words = Desk.Words;
            switch (_tab)
            {
                case "waiting":
                    var asks = f.Waiting[index];
                    Choose(PlayerNames.Full(words, asks.Name, asks.Tag), Report(asks.Id, asks.Name, asks.Tag), words.Text(TextIds.AsksYou),
                        ("Accept", words.Text(TextIds.Accept), "main-button", () => Entry(asks.Id, (s, r) => s.Service<IFriendService>().AcceptFriend(r))),
                        ("Decline", words.Text(TextIds.Decline), "second-button", () => Entry(asks.Id, (s, r) => s.Service<IFriendService>().DeclineFriend(r))),
                        ("Block", words.Text(TextIds.Block), "danger-button", () => Block(asks.Id, asks.Name, asks.Tag)));
                    break;
                case "sent":
                    var sent = f.Sent[index];
                    Choose(Asked(sent), Report(sent.Id, sent.Name, sent.Tag), words.Text(TextIds.TakeBackAbout), ("TakeBack", words.Text(TextIds.TakeBack), "second-button", () => Entry(sent.Id, (s, r) => s.Service<IFriendService>().TakeBack(r))));
                    break;
                case "met":
                    var met = f.Met[index];
                    var block = ("Block", words.Text(TextIds.Block), "danger-button", (Action)(() => Block(met.Id, met.Name, met.Tag)));
                    if (met.IsFriend) Choose(PlayerNames.Full(words, met.Name, met.Tag), Report(met.Id, met.Name, met.Tag), words.Text(TextIds.MetFriend), block);
                    else Choose(PlayerNames.Full(words, met.Name, met.Tag), Report(met.Id, met.Name, met.Tag), words.Text(TextIds.MetInBattle), ("Ask", words.Text(TextIds.AskFriend), "main-button", () => Ask(new AskFriendRequest { RequestId = Guid.NewGuid(), MetId = met.Id }, null)), block);
                    break;
                case "blocked":
                    var blocked = f.Blocked[index];
                    Choose(PlayerNames.Full(words, blocked.Name, blocked.Tag), Report(blocked.Id, blocked.Name, blocked.Tag), words.Text(TextIds.UnblockAbout), ("Unblock", words.Text(TextIds.Unblock), "second-button", () => Entry(blocked.Id, (s, r) => s.Service<IFriendService>().Unblock(r))));
                    break;
                default:
                    var friend = f.Friends[index];
                    Choose(PlayerNames.Full(words, friend.Name, friend.Tag), Report(friend.Id, friend.Name, friend.Tag), words.Text(TextIds.FriendSince, ("day", Said.Day(friend.SinceMs))),
                        ("Unfriend", words.Text(TextIds.Unfriend), "danger-button", () => Desk.Open(new SurePopUp(words.Text(TextIds.Unfriend), words.Text(TextIds.UnfriendAsk, ("player", PlayerNames.Full(words, friend.Name, friend.Tag))), words.Text(TextIds.Unfriend), () => Entry(friend.Id, (s, r) => s.Service<IFriendService>().Unfriend(r))))),
                        ("Block", words.Text(TextIds.Block), "danger-button", () => Block(friend.Id, friend.Name, friend.Tag)));
                    break;
            }
        }

        private void Choose(string title, NameReport report, string text, params (string, string, string, Action)[] choices) => Desk.Open(new ChoicesPopUp(title, text, choices.Concat(report.Choice()).ToArray()) { OfAPlayer = true });

        private NameReport Report(Guid entry, string name, int tag) => new NameReport(Desk, NamePlace.Friends, entry, name, tag, () => Desk.Load(this));

        private void Entry<TReply>(Guid entry, Func<Game.Net.GameConnection, FriendEntryRequest, MagicOnion.UnaryResult<TReply>> call) => Do(new FriendEntryRequest { RequestId = Guid.NewGuid(), EntryId = entry }, call);

        private void Block(Guid entry, string name, int tag)
        {
            var words = Desk.Words;
            Desk.Open(new SurePopUp(words.Text(TextIds.Block), words.Text(TextIds.BlockAsk, ("player", PlayerNames.Full(words, name, tag))), words.Text(TextIds.Block), () => Entry(entry, (s, r) => s.Service<IFriendService>().Block(r))));
        }

        /// <summary>"Sent" never says whether somebody has that code: the server does not either.</summary>
        private void Ask(AskFriendRequest request, CodePopUp? popUp) => Do(request, (s, r) => s.Service<IFriendService>().AskFriend(r), reply =>
        {
            if (popUp != null) Desk.Close(popUp);
            if (!Stands) return;
            var words = Desk.Words;
            var text = reply.Friend is { } friend ? words.Text(TextIds.FriendsNow, ("player", PlayerNames.Full(words, friend.Name, friend.Tag))) : words.Text(TextIds.AskSent);
            Desk.Open(new MessagePopUp(words.Text(TextIds.AskFriend), text, words.Text(Menu.TextIds.Close)));
        });
    }
}
