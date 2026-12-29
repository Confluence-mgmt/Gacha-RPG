using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Game.Contracts;
using Game.Net.Tests;

namespace Game.MenuPages.Tests
{
    /// <summary>Age, export, deletion, automatic sale and login rewards as the real server has them, in small.</summary>
    public sealed class MenuCalls
    {
        private const long Day = 86_400_000;
        private readonly FakePlayer _player;

        public MenuCalls(FakePlayer player)
        {
            _player = player;
            player.Login = new LoginInfo
            {
                CanClaim = true,
                Tracks = new[]
                {
                    new LoginTrackInfo { Id = "start", Claimed = 2, Days = Enumerable.Range(1, 7).Select(d => new LoginDayInfo { Rewards = FakePlayer.Goods(("crystals", 10 * d)) }).ToArray() },
                    new LoginTrackInfo { Id = "week", Claimed = 9, Repeats = true, Days = Enumerable.Range(1, 28).Select(d => new LoginDayInfo { Rewards = d % 7 == 0 ? FakePlayer.Goods(("soul", 1), ("gold", 5000)) : FakePlayer.Goods(("gold", 1000 * d)) }).ToArray() },
                },
            };
            player.Server
                .Read("IPrivacyService/GetPrivacy", Privacy)
                .Change<AnswerAgeRequest, PrivacyInfo>("IPrivacyService/AnswerAge", Answer)
                .Read<GetDeletionWarningRequest, DeletionWarningInfo>("IPrivacyService/GetDeletionWarning", r => Warning(r.Choice))
                .Change<DeleteAccountRequest, DeletionInfo>("IPrivacyService/DeleteAccount", Delete)
                .Change<KeepAccountRequest, DeletionInfo>("IPrivacyService/KeepAccount", _ => Deletion = new DeletionInfo())
                .Change<ExportDataRequest, ExportInfo>("IPrivacyService/ExportData", _ => Export = new ExportInfo { Id = Guid.NewGuid(), MadeAtMs = _player.Server.TimeMs, Bytes = File.Length, Parts = 3, NextAtMs = _player.Server.TimeMs + 7 * Day })
                .Read<GetExportPartRequest, ExportPart>("IPrivacyService/GetExportPart", r => r.Id == Export?.Id ? new ExportPart { Content = File.Skip(r.Part * PartSize).Take(PartSize).ToArray() } : throw FakeServer.Refused(ErrorCodes.NotFound))
                .Read("ISellingService/GetSelling", () => new GetSellingReply { Auto = Auto, Prices = new[] { new SellPrice { Stars = 3, Gold = 300 }, new SellPrice { Stars = 4, Gold = 1200 }, new SellPrice { Stars = 5, Gold = 9000 } } })
                .Change<ChooseAutoSellRequest, AutoSell>("ISellingService/ChooseAutoSell", r => Auto = r.Auto)
                .Change<ClaimLoginRequest, DailyReply>("IDailyService/ClaimLogin", ClaimLogin)
                .Change<HereRequest, HereReply>("IFriendService/SayHere", _ => HereRefused != null ? throw FakeServer.Refused(HereRefused) : new HereReply { Code = "ABCDEFGHJ", RepeatAfterMs = 120_000 });
        }

        private const int PartSize = 20;
        private static readonly byte[] File = Encoding.UTF8.GetBytes("{\"player\": \"all that is kept, in three parts\"}");
        public static string Whole => Encoding.UTF8.GetString(File);

        public bool AgeAnswered { get; set; } = true;
        public DoorReason Friends { get; set; }
        public DoorReason Guild { get; set; }
        public DeletionInfo Deletion { get; set; } = new DeletionInfo();

        /// <summary>DeletionInfo.LiveLinks and EndsWithCode. Null: nothing is linked.</summary>
        public Func<(LoginProvider[] Live, LoginProvider[] WithCode)>? Links { get; set; }

        private DeletionInfo Linked(DeletionInfo deletion)
        {
            if (Links != null) (deletion.LiveLinks, deletion.EndsWithCode) = Links();
            return deletion;
        }
        public ExportInfo? Export { get; set; }
        public AutoSell Auto { get; private set; } = new AutoSell();
        public LoginInfo Login => _player.Login;
        public long PaidCrystals { get; set; } = 460;
        public int CardDays { get; set; }
        public bool Ticket { get; set; }
        public int OpenPayments { get; set; }
        public string? HereRefused { get; set; }
        public AnswerAgeRequest? Answered { get; private set; }

        public PrivacyInfo Privacy() => new PrivacyInfo
        {
            NowMs = _player.Server.TimeMs,
            AgeAnswered = AgeAnswered,
            Doors = new[] { Door(PrivacyDoor.Friends, Friends), Door(PrivacyDoor.Guild, Guild) },
            Deletion = Linked(Deletion),
            Export = Export,
            ExportRefused = Export == null ? null : PrivacyErrorCodes.ExportTooSoon,
        };

        private static DoorInfo Door(PrivacyDoor door, DoorReason why) => new DoorInfo { Door = door, IsOpen = why == DoorReason.None, Why = why };

        private PrivacyInfo Answer(AnswerAgeRequest r)
        {
            Exception No(string code) => FakeServer.Refused(code, PrivacyRefused.Trailer, new PrivacyRefused { Now = Privacy() });
            if (r.Salt.Length != 32) throw FakeServer.Refused(ErrorCodes.BadRequest);
            if (AgeAnswered) throw No(PrivacyErrorCodes.AnsweredBefore);
            if (r.Year < 1900) throw No(PrivacyErrorCodes.TooLongAgo);
            if (r.Year > 2026) throw No(PrivacyErrorCodes.NotBornYet);
            (Answered, AgeAnswered) = (r, true);
            return Privacy();
        }

        private DeletionWarningInfo Warning(DeletionChoice choice) => new DeletionWarningInfo
        {
            Choice = choice,
            PaidCrystals = PaidCrystals,
            FreeCrystals = 1000,
            LeadsGuild = true,
            CardDays = CardDays,
            Ticket = Ticket,
            OpenPayments = OpenPayments,
            WaitMs = choice == DeletionChoice.AfterWait ? 7 * Day : 0,
            Running = Linked(Deletion),
            Refused = Deletion.IsRunning ? PrivacyErrorCodes.DeletionRuns : null,
        };

        private DeletionInfo Delete(DeleteAccountRequest r)
        {
            Exception No(string code) => FakeServer.Refused(code, PrivacyRefused.Trailer, new PrivacyRefused { Now = Privacy(), Warning = Warning(r.Choice) });
            if (r.Seen == null) throw No(PrivacyErrorCodes.NotWarned);
            if (r.Seen.PaidCrystals != PaidCrystals || r.Seen.Choice != r.Choice) throw No(PrivacyErrorCodes.WarningChanged);
            if (r.Choice == DeletionChoice.Now)
            {
                _player.Server.Erase();
                return new DeletionInfo { IsDone = true };
            }
            var ends = _player.Server.TimeMs + 7 * Day;
            return Linked(Deletion = new DeletionInfo { IsRunning = true, CanTakeBack = true, EndsAtMs = ends, LatestAtMs = ends + 3 * Day });
        }

        private DailyReply ClaimLogin(ClaimLoginRequest _)
        {
            if (!Login.CanClaim) throw FakeServer.Refused(DailyErrorCodes.LoginClaimed);
            var got = new List<ItemCount>();
            foreach (var track in Login.Tracks) got.AddRange(track.Days[track.Claimed++].Rewards);
            (Login.CanClaim, Login.NextAtMs) = (false, _player.Server.TimeMs + 3 * 3_600_000 + 60_000);
            return new DailyReply { Received = _player.Got(got.ToArray()), Daily = _player.Server.Daily() };
        }
    }

    /// <summary>Friends and guilds, in small.</summary>
    public sealed class SocialCalls
    {
        private readonly FakePlayer _player;

        public SocialCalls(FakePlayer player)
        {
            Here.Forget();
            _player = player;
            var now = player.Server.TimeMs;
            Friends = new GetFriendsReply
            {
                Code = "ABCDEFGHJ",
                MostFriends = 50,
                MostSent = 20,
                Friends = new[] { Friend(111111, 42, true), Friend(4242, 17, false) },
                Waiting = new[] { new WaitingInfo { Id = Guid.NewGuid(), Tag = 222222, Rank = 9 } },
                Met = new[] { new MetInfo { Id = Guid.NewGuid(), Tag = 333333, AtMs = now }, new MetInfo { Id = Guid.NewGuid(), Tag = 111111, AtMs = now, IsFriend = true } },
            };
            Found = new List<GuildInfo> { Guild("Night Lanterns", true, 12), Guild("Quiet Harbor", false, 30) };
            var s = player.Server;
            s.Read("IFriendService/GetFriends", () => Refused != null ? throw FakeServer.Refused(Refused) : Friends)
                .Change<AskFriendRequest, AskFriendReply>("IFriendService/AskFriend", Ask)
                .Change<FriendEntryRequest, FriendDoneReply>("IFriendService/TakeBack", r => Gone(r, () => Friends.Sent = Friends.Sent.Where(x => x.Id != r.EntryId).ToArray(), Friends.Sent.Any(x => x.Id == r.EntryId)))
                .Change<FriendEntryRequest, FriendInfo>("IFriendService/AcceptFriend", r =>
                {
                    var asks = Friends.Waiting.FirstOrDefault(x => x.Id == r.EntryId) ?? throw FakeServer.Refused(ErrorCodes.NotFound);
                    Friends.Waiting = Friends.Waiting.Where(x => x != asks).ToArray();
                    var friend = Friend(asks.Tag, asks.Rank, true);
                    Friends.Friends = Friends.Friends.Append(friend).ToArray();
                    return friend;
                })
                .Change<FriendEntryRequest, FriendDoneReply>("IFriendService/DeclineFriend", r => Gone(r, () => Friends.Waiting = Friends.Waiting.Where(x => x.Id != r.EntryId).ToArray(), Friends.Waiting.Any(x => x.Id == r.EntryId)))
                .Change<FriendEntryRequest, FriendDoneReply>("IFriendService/Unfriend", r => Gone(r, () => Friends.Friends = Friends.Friends.Where(x => x.Id != r.EntryId).ToArray(), Friends.Friends.Any(x => x.Id == r.EntryId)))
                .Change<FriendEntryRequest, BlockedInfo>("IFriendService/Block", Block)
                .Change<FriendEntryRequest, FriendDoneReply>("IFriendService/Unblock", r => Gone(r, () => Friends.Blocked = Friends.Blocked.Where(x => x.Id != r.EntryId).ToArray(), Friends.Blocked.Any(x => x.Id == r.EntryId)))
                .Change<ChangeFriendCodeRequest, HereReply>("IFriendService/ChangeFriendCode", r => new HereReply { Code = Friends.Code = r.SeenCode == Friends.Code ? "ZZZYYYXXX" : throw FakeServer.Refused(SocialErrorCodes.CodeChanged) });
            s.Read("IGuildService/GetGuild", () => Refused != null ? throw FakeServer.Refused(Refused) : new GetGuildReply { Guild = Mine, Invites = Invites.ToArray(), Asked = Asked.ToArray(), WaitUntilMs = WaitUntilMs, NowMs = _player.Server.TimeMs })
                .Read<ListGuildsRequest, ListGuildsReply>("IGuildService/ListGuilds", r => new ListGuildsReply { Guilds = Found.Where(g => g.Name.StartsWith(r.Search, StringComparison.OrdinalIgnoreCase)).ToArray() })
                .Change<FoundGuildRequest, GuildDoneReply>("IGuildService/FoundGuild", r =>
                {
                    if (Found.Any(g => g.Name == r.Name)) throw FakeServer.Refused(SocialErrorCodes.NameTaken);
                    return In(new GuildInfo { Id = Guid.NewGuid(), Mark = Guid.NewGuid(), Name = r.Name, About = r.About, Open = r.Open, Members = 1, MostMembers = 30 }, GuildPlace.Leader);
                })
                .Change<JoinGuildRequest, JoinGuildReply>("IGuildService/JoinGuild", Join)
                .Change<GuildEntryRequest, GuildDoneReply>("IGuildService/TakeBackGuildRequest", r => Done(Asked.RemoveAll(a => a.Id == r.EntryId)))
                .Change<GuildEntryRequest, GuildDoneReply>("IGuildService/DeclineGuildInvite", r => Done(Invites.RemoveAll(i => i.Id == r.EntryId)))
                .Change<InviteToGuildRequest, InviteToGuildReply>("IGuildService/InviteToGuild", r =>
                {
                    var invited = new GuildInvitedInfo { Id = Guid.NewGuid(), Code = r.Code, EndsAtMs = _player.Server.TimeMs + 7 * 86_400_000 };
                    Mine!.Invited = Mine.Invited.Append(invited).ToArray();
                    return new InviteToGuildReply { Invited = invited };
                })
                .Change<GuildEntryRequest, GuildDoneReply>("IGuildService/AcceptMember", r =>
                {
                    var asks = Mine!.Asking.FirstOrDefault(a => a.Id == r.EntryId) ?? throw FakeServer.Refused(ErrorCodes.NotFound);
                    Mine.Asking = Mine.Asking.Where(a => a != asks).ToArray();
                    Mine.Members = Mine.Members.Append(new GuildMemberInfo { Id = Guid.NewGuid(), Tag = asks.Tag, Rank = asks.Rank }).ToArray();
                    return Done(1);
                })
                .Change<GuildEntryRequest, GuildDoneReply>("IGuildService/DeclineMember", r => Done(Remove(ref Mine!, m => m.Asking = m.Asking.Where(a => a.Id != r.EntryId).ToArray())))
                .Change<GuildEntryRequest, GuildDoneReply>("IGuildService/RemoveMember", r => Done(Remove(ref Mine!, m => m.Members = m.Members.Where(a => a.Id != r.EntryId).ToArray())))
                .Change<SetOfficerRequest, GuildDoneReply>("IGuildService/SetOfficer", r => Done(Remove(ref Mine!, m => m.Members.Single(a => a.Id == r.EntryId).Role = r.Officer ? GuildPlace.Officer : GuildPlace.Member)))
                .Change<GuildEntryRequest, GuildDoneReply>("IGuildService/HandOverGuild", r => Done(Remove(ref Mine!, m =>
                {
                    m.Members.Single(a => a.IsMe).Role = m.MyRole = GuildPlace.Officer;
                    m.Members.Single(a => a.Id == r.EntryId).Role = GuildPlace.Leader;
                })))
                .Change<EditGuildRequest, GuildDoneReply>("IGuildService/EditGuild", r => Done(Remove(ref Mine!, m => (m.Info.Name, m.Info.About, m.Info.Open, m.Info.Mark) = r.Mark == m.Info.Mark ? (r.Name, r.About, r.Open, Guid.NewGuid()) : throw FakeServer.Refused(SocialErrorCodes.GuildChanged))))
                .Change<LeaveGuildRequest, GuildDoneReply>("IGuildService/LeaveGuild", r =>
                {
                    if (r.SeenRole != Mine!.MyRole || r.Closes != (Mine.Members.Length == 1)) throw FakeServer.Refused(SocialErrorCodes.GuildChanged);
                    (Mine, WaitUntilMs) = (null, _player.Server.TimeMs + 86_400_000);
                    return Done(1);
                })
                .Change<ReportGuildRequest, GuildDoneReply>("IGuildService/ReportGuild", r =>
                {
                    Reports.Add(r.Reason);
                    return Done(1);
                });
        }

        public GetFriendsReply Friends { get; }
        public List<GuildInfo> Found { get; }
        public List<GuildInviteInfo> Invites { get; } = new List<GuildInviteInfo>();
        public List<GuildAskInfo> Asked { get; } = new List<GuildAskInfo>();
        public List<GuildReportReason> Reports { get; } = new List<GuildReportReason>();
        public GuildPage? Mine;
        public long WaitUntilMs { get; set; }

        /// <summary>The code with which the server refuses everything about friends and guilds.</summary>
        public string? Refused { get; set; }

        public static GuildInfo Guild(string name, bool open, int members) => new GuildInfo { Id = Guid.NewGuid(), Mark = Guid.NewGuid(), Name = name, About = "We play in the evening.", Open = open, Members = members, MostMembers = 30 };

        public GuildDoneReply In(GuildInfo info, GuildPlace role, params GuildMemberInfo[] others)
        {
            info.Members = others.Length + 1;
            Mine = new GuildPage
            {
                Info = info,
                MyRole = role,
                Members = others.Append(new GuildMemberInfo { Id = Guid.NewGuid(), Tag = 999999, Rank = 42, Role = role, Wins = 3, IsMe = true }).OrderByDescending(m => m.Role).ToArray(),
                Goal = new GuildGoalInfo
                {
                    Wins = 61,
                    OwnWinsNeeded = 5,
                    EndsAtMs = _player.Server.TimeMs + 3 * 86_400_000 + 60_000,
                    Steps = new[]
                    {
                        new GuildStepInfo { Wins = 50, Reached = true, Gives = FakePlayer.Goods(("guild_mark", 100)) },
                        new GuildStepInfo { Wins = 150, Gives = FakePlayer.Goods(("guild_mark", 200), ("gold", 50_000)) },
                    },
                },
            };
            return new GuildDoneReply { GuildId = info.Id };
        }

        public static GuildMemberInfo Member(int tag, GuildPlace role) => new GuildMemberInfo { Id = Guid.NewGuid(), Tag = tag, Rank = 30, Role = role, Wins = 8 };

        private FriendInfo Friend(int tag, int rank, bool online) => new FriendInfo { Id = Guid.NewGuid(), Tag = tag, Rank = rank, Online = online, SinceMs = _player.Server.TimeMs - 40 * 86_400_000L };

        private static int Remove(ref GuildPage mine, Action<GuildPage> change)
        {
            change(mine);
            return 1;
        }

        private GuildDoneReply Done(int found) => found > 0 ? new GuildDoneReply { GuildId = Mine?.Info.Id ?? Guid.Empty } : throw FakeServer.Refused(ErrorCodes.NotFound);

        private static FriendDoneReply Gone(FriendEntryRequest r, Action change, bool there)
        {
            if (!there) throw FakeServer.Refused(ErrorCodes.NotFound);
            change();
            return new FriendDoneReply { EntryId = r.EntryId };
        }

        private AskFriendReply Ask(AskFriendRequest r)
        {
            if (r.Code == "" && Friends.Met.All(m => m.Id != r.MetId)) throw FakeServer.Refused(ErrorCodes.NotFound);
            if (r.Code != "" && r.Code.Replace(" ", "").Length != 9) throw FakeServer.Refused(SocialErrorCodes.CodeWrong);
            var sent = new SentInfo { Id = Guid.NewGuid(), Code = r.Code.Replace(" ", "").ToUpperInvariant(), Tag = r.Code == "" ? Friends.Met.Single(m => m.Id == r.MetId).Tag : 0, AtMs = _player.Server.TimeMs, EndsAtMs = _player.Server.TimeMs + 7 * 86_400_000 };
            Friends.Sent = Friends.Sent.Append(sent).ToArray();
            return new AskFriendReply { Sent = sent };
        }

        private BlockedInfo Block(FriendEntryRequest r)
        {
            var tag = Friends.Friends.Where(f => f.Id == r.EntryId).Select(f => f.Tag).Concat(Friends.Waiting.Where(f => f.Id == r.EntryId).Select(f => f.Tag)).Concat(Friends.Met.Where(f => f.Id == r.EntryId).Select(f => f.Tag)).DefaultIfEmpty(-1).First();
            if (tag < 0) throw FakeServer.Refused(ErrorCodes.NotFound);
            Friends.Friends = Friends.Friends.Where(f => f.Tag != tag).ToArray();
            Friends.Waiting = Friends.Waiting.Where(f => f.Tag != tag).ToArray();
            Friends.Met = Friends.Met.Where(f => f.Tag != tag).ToArray();
            var blocked = new BlockedInfo { Id = Guid.NewGuid(), Tag = tag, AtMs = _player.Server.TimeMs };
            Friends.Blocked = Friends.Blocked.Append(blocked).ToArray();
            return blocked;
        }

        private JoinGuildReply Join(JoinGuildRequest r)
        {
            var guild = Found.Concat(Invites.Select(i => i.Guild)).FirstOrDefault(g => g.Id == r.GuildId) ?? throw FakeServer.Refused(ErrorCodes.NotFound);
            if (guild.Mark != r.Mark) throw FakeServer.Refused(SocialErrorCodes.GuildChanged);
            if (guild.Open || Invites.Any(i => i.Guild.Id == guild.Id))
            {
                In(guild, GuildPlace.Member, Member(555555, GuildPlace.Leader), Member(666666, GuildPlace.Officer));
                return new JoinGuildReply { Joined = true };
            }
            var asked = new GuildAskInfo { Id = Guid.NewGuid(), Guild = guild, EndsAtMs = _player.Server.TimeMs + 7 * 86_400_000 };
            Asked.Add(asked);
            return new JoinGuildReply { EndsAtMs = asked.EndsAtMs };
        }
    }

    public static class MenuPlayer
    {
        public static MenuCalls WithMenuPages(this FakePlayer player) => new MenuCalls(player);
        public static SocialCalls WithSocial(this FakePlayer player) => new SocialCalls(player);
    }

    /// <summary>A keyboard that a test types on.</summary>
    public sealed class PaperKeyboard : ITyping, IDisposable
    {
        private readonly Func<string, string, int, TypingKind, ITyping?> _before = Typing.Start;

        public PaperKeyboard() => Typing.Start = (text, asks, most, kind) =>
        {
            (Text, Asks, Most, Kind, Open) = (text, asks, most, kind, true);
            return this;
        };

        public string Text { get; private set; } = "";
        public string Asks { get; private set; } = "";
        public int Most { get; private set; }
        public TypingKind Kind { get; private set; }
        public bool Open { get; private set; }
        public void Close() => Open = false;

        /// <summary>Types it and does not end yet.</summary>
        public void Press(string text) => Text = Open ? text : throw new InvalidOperationException("no keyboard is open");

        /// <summary>Types it and ends.</summary>
        public void Type(string text)
        {
            if (!Open) throw new InvalidOperationException("no keyboard is open");
            (Text, Open) = (text, false);
        }

        public void Dispose() => Typing.Start = _before;
    }
}
