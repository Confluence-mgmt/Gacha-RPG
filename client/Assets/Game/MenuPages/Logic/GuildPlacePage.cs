using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.MenuPages
{
    /// <summary>
    /// The guild of the player: who is in it, what it reached this week, who wants to come in. Without one: guilds to find, invitations,
    /// and whom the player asked. The server has no text chat, so there is none here.
    /// </summary>
    public sealed class GuildPlacePage : SocialPage
    {
        private const float WithoutFirst = 860, InsideFirst = 1174;
        private readonly LongList _without = new LongList("Guild", 1, new Box(60, WithoutFirst, 960, 150), 0, 166);
        private readonly LongList _inside = new LongList("Person", 1, new Box(60, InsideFirst, 960, 150), 0, 166);
        private readonly Field _search = new Field(24, TypingKind.Words);
        private GetGuildReply? _guild;
        private GuildInfo[]? _found;
        private string _foundFor = ""; // what was typed when the server was asked: while somebody types, the list is still that of before
        private string _tab = "";

        private protected override PrivacyDoor Door => PrivacyDoor.Guild;
        private Game.Contracts.GuildPage? Mine => _guild?.Guild;
        private bool Leads => Mine is { MyRole: GuildPlace.Leader };
        private bool Helps => Mine is { MyRole: GuildPlace.Leader } || Mine is { MyRole: GuildPlace.Officer };

        public override string? Title => Desk.Words.Text(TextIds.Guild);
        public override string? LeadsTo => "Join";
        public override string? TitleCount => Closed || !(Mine is { } mine) ? null : Desk.Words.Text(TextIds.Of, ("done", mine.Info.Members), ("goal", mine.Info.MostMembers));
        public override string? Main => Closed || _guild == null ? null : Mine == null ? Desk.Words.Text(TextIds.Found) : Helps ? Desk.Words.Text(TextIds.Invite) : null;
        public override bool MainReady => Mine != null || _guild == null || _guild.WaitUntilMs <= Desk.Now.ToUnixTimeMilliseconds();

        /// <summary>The list that is open, always one that there is: a guild can come or go while the page stands.</summary>
        private string Open
        {
            get
            {
                var tabs = Mine == null ? new[] { "find", "invites", "asked" } : Helps ? new[] { "members", "goal", "asking", "invited" } : new[] { "members", "goal" };
                return tabs.Contains(_tab) ? _tab : tabs[0];
            }
        }

        private int Count => Open switch
        {
            "find" => _found?.Length ?? 0,
            "invites" => _guild!.Invites.Length,
            "asked" => _guild!.Asked.Length,
            "members" => Mine!.Members.Length,
            "goal" => Mine!.Goal.Steps.Length,
            "asking" => Mine!.Asking.Length,
            _ => Mine!.Invited.Length,
        };

        private LongList List => Mine == null ? _without : _inside;

        private protected override IEnumerable<Element> Lists() => _guild == null ? Coming(WithoutFirst) : Mine is { } mine ? Inside(mine) : Without(_guild);

        private IEnumerable<Element> Without(GetGuildReply guild)
        {
            var words = Desk.Words;
            foreach (var e in Tabs(new[] { ("find", null), ("invites", Many(guild.Invites.Length)), ("asked", (string?)null) }, Open)) yield return e;
            if (Open == "find")
                yield return Make.Part("Search", "list-row", "top", 60, 704, 960, 136, e => (e.Icon, e.Text) = ("search", _search.Text == "" ? words.Text(TextIds.SearchGuild) : _search.Text));
            else yield return Make.Text("Wait", "top", 80, 704, 920, 136, guild.WaitUntilMs > Desk.Now.ToUnixTimeMilliseconds() ? words.Text(TextIds.GuildWait, ("time", Desk.Left(guild.WaitUntilMs))) : null, "quiet", "center", true);
            if (Open == "find" && _found == null)
            {
                foreach (var e in Coming(WithoutFirst)) yield return e;
                yield break;
            }
            if (Count == 0) yield return Nobody(WithoutFirst, Open == "find" && _foundFor == "" ? TextIds.NoGuildYet : TextIds.None + Open);
            foreach (var e in _without.Parts(Count, GuildRow, Pushed)) yield return e;
            if (Open == "find" && Count > 0)
                foreach (var e in More(_without.Bottom(Count), "guild", TextIds.MoreGuilds)) yield return e;
        }

        private (GuildInfo Guild, string Line) At(int index) => Open switch
        {
            "invites" => (_guild!.Invites[index].Guild, Desk.Words.Text(TextIds.InviteUntil, ("time", Desk.Left(_guild.Invites[index].EndsAtMs)))),
            "asked" => (_guild!.Asked[index].Guild, Desk.Words.Text(TextIds.SentUntil, ("time", Desk.Left(_guild.Asked[index].EndsAtMs)))),
            _ => (_found![index], Desk.Words.Text(_found[index].Open ? TextIds.GuildOpen : TextIds.GuildAsks)),
        };

        private Element GuildRow(int index)
        {
            var (guild, line) = At(index);
            var full = guild.Members >= guild.MostMembers;
            return new Element { Part = "list-row", Means = guild.Id.ToString(), Runs = true, Icon = "guild", Text = guild.Name, Text2 = line, Tint = full ? "off" : null, Text3 = full ? Desk.Words.Text(TextIds.GuildIsFull) : Desk.Words.Text(TextIds.Of, ("done", guild.Members), ("goal", guild.MostMembers)) };
        }

        private IEnumerable<Element> Inside(Game.Contracts.GuildPage mine)
        {
            var words = Desk.Words;
            var tabs = new List<(string, string?)> { ("members", null), ("goal", null) };
            if (Helps) tabs.AddRange(new[] { ("asking", Many(mine.Asking.Length)), ("invited", (string?)null) });
            foreach (var e in Tabs(tabs.ToArray(), Open)) yield return e;
            yield return Make.Part("Name", "name-plate", "top", 60, 704, 960, 76, e => (e.Text, e.Role) = (mine.Info.Name, "section"));
            yield return Make.Part("Ground", "panel", "top", 60, 783, 960, 232); // the words below lie on it
            if (Open == "goal") yield return Make.Text("Goal/State", "top", 96, 799, 888, 205, words.Text(TextIds.GoalState, ("wins", Written.Number(mine.Goal.Wins)), ("own", Written.Number(mine.Members.FirstOrDefault(m => m.IsMe)?.Wins ?? 0)), ("needed", mine.Goal.OwnWinsNeeded), ("time", Desk.Left(mine.Goal.EndsAtMs))), "body", "center", true);
            else yield return Make.Text("About", "top", 96, 799, 888, 205, mine.Info.About, "quiet", "center", true);
            yield return Make.Part("Leave", "second-button", "top", 60, 1019, 300, 126, e => e.Text = words.Text(TextIds.Leave));
            if (Leads) yield return Make.Part("Edit", "second-button", "top", 390, 1019, 300, 126, e =>
            {
                e.Text = words.Text(TextIds.Edit);
                if (mine.EditFromMs > Desk.Now.ToUnixTimeMilliseconds()) e.Tint = "off";
            });
            else yield return Make.Part("Report", "second-button", "top", 390, 1019, 300, 126, e => e.Text = words.Text(TextIds.Report));
            if (Count == 0) yield return Nobody(InsideFirst, TextIds.None + Open);
            foreach (var e in _inside.Parts(Count, InsideRow, Pushed)) yield return e;
        }

        private Element InsideRow(int index)
        {
            var words = Desk.Words;
            var mine = Mine!;
            var e = new Element { Part = "list-row", Icon = "friend" };
            switch (Open)
            {
                case "goal":
                    var step = mine.Goal.Steps[index];
                    (e.Icon, e.Form, e.Text) = (step.Reached ? "check" : "chest", "button", string.Join(", ", step.Gives.Select(g => words.Text(TextIds.Thing, ("name", Things.Name(words, g.Item)), ("count", Written.Number(g.Count))))));
                    e.Text2 = words.Text(step.Mine ? TextIds.StepMine : step.Reached ? TextIds.StepReached : TextIds.StepNeeds, ("wins", Written.Number(step.Wins)));
                    break;
                case "asking":
                    var asks = mine.Asking[index];
                    Called(asks.Name, asks.Tag, words.Text(Menu.TextIds.Rank, ("rank", asks.Rank)));
                    break;
                case "invited":
                    var invited = mine.Invited[index];
                    var until = words.Text(TextIds.SentUntil, ("time", Desk.Left(invited.EndsAtMs)));
                    if (invited.Name == "") e.Form = "button"; // nothing to do with it
                    if (invited.Code == "") Called(invited.Name, invited.Tag, until);
                    else (e.Means, e.Text, e.Text2) = (invited.Code, Said.Code(invited.Code), until);
                    e.Runs = true;
                    break;
                default:
                    var member = mine.Members[index];
                    var line = words.Text(TextIds.MemberLine, ("role", words.Text(TextIds.Role + member.Role.ToString().ToLowerInvariant())), ("rank", member.Rank), ("wins", Written.Number(member.Wins)));
                    if (member.IsMe) (e.Form, e.Text, e.Text2) = ("button", words.Text(TextIds.Me), line); // nothing to do with oneself but to leave
                    else Called(member.Name, member.Tag, line);
                    e.Icon = member.Role == GuildPlace.Leader ? "star" : member.Role == GuildPlace.Officer ? "shield" : "friend";
                    break;
            }
            return e;

            void Called(string name, int tag, string line) => (e.Means, e.Text, e.Text2) = (tag.ToString(), PlayerNames.Short(words, name, tag), PlayerNames.Line(words, line, name, tag));
        }

        private protected override async Task LoadListsAsync()
        {
            var guild = await Desk.Server.Service<IGuildService>().GetGuild();
            if (guild.Guild == null)
            {
                var search = _search.Text;
                (_found, _foundFor) = ((await Desk.Server.Service<IGuildService>().ListGuilds(new ListGuildsRequest { Search = search })).Guilds, search.Trim());
            }
            _guild = guild;
            EndAt(guild.Invites.Select(i => i.EndsAtMs).Concat(guild.Asked.Select(a => a.EndsAtMs)).Append(guild.WaitUntilMs)
                .Concat(guild.Guild == null ? Array.Empty<long>() : guild.Guild.Invited.Select(i => i.EndsAtMs).Append(guild.Guild.EditFromMs).Append(guild.Guild.Goal.EndsAtMs)));
        }

        public override void Tick(float milliseconds)
        {
            base.Tick(milliseconds);
            if (_search.Tick())
            {
                if (!_search.IsOpen)
                {
                    _found = null;
                    Desk.ToTop(this);
                    Desk.Load(this);
                }
                Show();
            }
            if (_guild == null) return;
            foreach (var e in List.Walked(Pushed)) Change(e);
        }

        public override void Covered() => _search.End();

        private protected override void ListTapped(string id)
        {
            if (_guild == null) return;
            if (id.StartsWith(Tab, StringComparison.Ordinal))
            {
                _tab = id.Substring(Tab.Length);
                Desk.ToTop(this);
                Show();
            }
            else if (id == "Search") _search.Begin(Desk.Words.Text(TextIds.SearchGuild));
            else if (id == MenuFrame.Main) MainTapped(_guild);
            else if (id == "Leave" && Mine is { } left) Leave(left);
            else if (id == "Edit" && Mine is { } mine)
            {
                if (mine.EditFromMs > Desk.Now.ToUnixTimeMilliseconds()) Desk.Say(SocialErrorCodes.EditWait);
                else
                    Desk.Open(new GuildWordsPopUp(mine.Info, (name, about, open, popUp) => Do(new EditGuildRequest { RequestId = Guid.NewGuid(), GuildId = mine.Info.Id, Mark = mine.Info.Mark, Name = name, About = about, Open = open },
                        (s, r) => s.Service<IGuildService>().EditGuild(r), _ => Desk.Close(popUp))));
            }
            else if (id == "Report" && Mine is { } reported) Report(reported.Info);
            else if (List.IndexOf(id) is { } index && index < Count)
            {
                if (Mine is { } inside) PersonTapped(inside, index);
                else GuildTapped(index);
            }
        }

        private void MainTapped(GetGuildReply guild)
        {
            var words = Desk.Words;
            if (Mine is { } mine)
                Desk.Open(new CodePopUp(words.Text(TextIds.Invite), words.Text(TextIds.InviteAbout), (code, popUp) => Do(new InviteToGuildRequest { RequestId = Guid.NewGuid(), Code = code, GuildId = mine.Info.Id },
                    (s, r) => s.Service<IGuildService>().InviteToGuild(r), reply =>
                    {
                        Desk.Close(popUp);
                        Tell(TextIds.Invite, reply.Joined ? TextIds.InviteJoined : TextIds.InviteSent);
                    })));
            else if (!MainReady) Desk.Open(new MessagePopUp(words.Text(TextIds.Found), words.Text(TextIds.GuildWait, ("time", Desk.Left(guild.WaitUntilMs))), words.Text(Menu.TextIds.Close)));
            else
                Desk.Open(new GuildWordsPopUp(null, (name, about, open, popUp) => Do(new FoundGuildRequest { RequestId = Guid.NewGuid(), Name = name, About = about, Open = open },
                    (s, r) => s.Service<IGuildService>().FoundGuild(r), _ => Desk.Close(popUp))));
        }

        private void GuildTapped(int index)
        {
            var words = Desk.Words;
            var (guild, line) = At(index);
            var (open, entry) = (Open, Open == "invites" ? _guild!.Invites[index].Id : Open == "asked" ? _guild!.Asked[index].Id : Guid.Empty);
            var choices = new List<(string, string, string, Action)>();
            if (open != "asked")
                choices.Add(("Join", words.Text(open == "invites" || guild.Open ? TextIds.Join : TextIds.AskGuild), "main-button", () => Do(new JoinGuildRequest { RequestId = Guid.NewGuid(), GuildId = guild.Id, Mark = guild.Mark },
                    (s, r) => s.Service<IGuildService>().JoinGuild(r), reply =>
                    {
                        if (!reply.Joined) Tell(TextIds.AskGuild, TextIds.GuildAsked);
                    })));
            if (open == "invites") choices.Add(("Decline", words.Text(TextIds.Decline), "second-button", () => Entry(entry, (s, r) => s.Service<IGuildService>().DeclineGuildInvite(r))));
            if (open == "asked") choices.Add(("TakeBack", words.Text(TextIds.TakeBack), "second-button", () => Entry(entry, (s, r) => s.Service<IGuildService>().TakeBackGuildRequest(r))));
            choices.Add(("Report", words.Text(TextIds.Report), "second-button", () => Report(guild)));
            Desk.Open(new ChoicesPopUp(guild.Name, guild.About == "" ? line : guild.About, choices.ToArray()));
        }

        /// <summary>What the own role allows. The server decides it once more.</summary>
        private void PersonTapped(Game.Contracts.GuildPage mine, int index)
        {
            var words = Desk.Words;
            if (Open == "asking")
            {
                var asks = mine.Asking[index];
                Choose(PlayerNames.Full(words, asks.Name, asks.Tag), words.Text(TextIds.AsksGuild), ReportOf(asks.Id, asks.Name, asks.Tag),
                    ("Accept", words.Text(TextIds.Accept), "main-button", () => Entry(asks.Id, (s, r) => s.Service<IGuildService>().AcceptMember(r))),
                    ("Decline", words.Text(TextIds.Decline), "second-button", () => Entry(asks.Id, (s, r) => s.Service<IGuildService>().DeclineMember(r))));
                return;
            }
            if (Open == "invited" && mine.Invited[index] is { Name: { Length: > 0 } } invited)
                ReportOf(invited.Id, invited.Name, invited.Tag).Open(words.Text(TextIds.SentUntil, ("time", Desk.Left(invited.EndsAtMs))));
            if (Open != "members") return;
            var member = mine.Members[index];
            if (member.IsMe) return;
            var player = PlayerNames.Full(words, member.Name, member.Tag);
            var choices = new List<(string, string, string, Action)>();
            if (Leads)
            {
                var officer = member.Role != GuildPlace.Officer;
                choices.Add(("Officer", words.Text(officer ? TextIds.MakeOfficer : TextIds.MakeMember), "second-button", () => Do(new SetOfficerRequest { RequestId = Guid.NewGuid(), EntryId = member.Id, Officer = officer }, (s, r) => s.Service<IGuildService>().SetOfficer(r))));
                choices.Add(("HandOver", words.Text(TextIds.HandOver), "danger-button", () => Sure(TextIds.HandOver, TextIds.HandOverAsk, player, () => Entry(member.Id, (s, r) => s.Service<IGuildService>().HandOverGuild(r)))));
            }
            if (Helps && member.Role < mine.MyRole) choices.Add(("Remove", words.Text(TextIds.Remove), "danger-button", () => Sure(TextIds.Remove, TextIds.RemoveAsk, player, () => Entry(member.Id, (s, r) => s.Service<IGuildService>().RemoveMember(r)))));
            Choose(player, words.Text(TextIds.MemberLine, ("role", words.Text(TextIds.Role + member.Role.ToString().ToLowerInvariant())), ("rank", member.Rank), ("wins", Written.Number(member.Wins))), ReportOf(member.Id, member.Name, member.Tag), choices.ToArray());
        }

        private void Choose(string title, string text, NameReport report, params (string, string, string, Action)[] choices) => Desk.Open(new ChoicesPopUp(title, text, choices.Concat(report.Choice()).ToArray()) { OfAPlayer = true });

        private NameReport ReportOf(Guid entry, string name, int tag) => new NameReport(Desk, NamePlace.Guild, entry, name, tag, () => Desk.Load(this));

        /// <summary>What it means depends on who leaves: a leader hands the guild on, and the last one closes it for good.</summary>
        private void Leave(Game.Contracts.GuildPage mine)
        {
            var words = Desk.Words;
            var last = mine.Members.Length <= 1;
            var text = words.Text(last ? TextIds.LeaveCloses : mine.MyRole == GuildPlace.Leader ? TextIds.LeaveLeader : TextIds.LeaveAsk, ("guild", mine.Info.Name));
            Desk.Open(new SurePopUp(words.Text(TextIds.Leave), text, words.Text(TextIds.LeaveYes), () => Do(new LeaveGuildRequest { RequestId = Guid.NewGuid(), GuildId = mine.Info.Id, SeenRole = mine.MyRole, Closes = last }, (s, r) => s.Service<IGuildService>().LeaveGuild(r))));
        }

        private void Report(GuildInfo guild)
        {
            var words = Desk.Words;
            void Send(GuildReportReason why) => Do(new ReportGuildRequest { RequestId = Guid.NewGuid(), GuildId = guild.Id, Mark = guild.Mark, Reason = why }, (s, r) => s.Service<IGuildService>().ReportGuild(r), _ => Tell(TextIds.Report, TextIds.Reported));
            Desk.Open(new ChoicesPopUp(words.Text(TextIds.Report), words.Text(TextIds.ReportAsk), ("Report/Name", words.Text(TextIds.ReportName), "second-button", () => Send(GuildReportReason.Name)), ("Report/About", words.Text(TextIds.ReportText), "second-button", () => Send(GuildReportReason.About))));
        }

        private void Sure(string title, string ask, string player, Action go) => Desk.Open(new SurePopUp(Desk.Words.Text(title), Desk.Words.Text(ask, ("player", player)), Desk.Words.Text(title), go));

        private void Entry(Guid entry, Func<Game.Net.GameConnection, GuildEntryRequest, MagicOnion.UnaryResult<GuildDoneReply>> call) => Do(new GuildEntryRequest { RequestId = Guid.NewGuid(), EntryId = entry }, call);

        /// <summary>What became of a step. Who has gone on meanwhile sees it in the lists.</summary>
        private void Tell(string title, string text) => _ = Stands && Desk.Open(new MessagePopUp(Desk.Words.Text(title), Desk.Words.Text(text), Desk.Words.Text(Menu.TextIds.Close)));
    }

    /// <summary>Name and words of a guild, and whether anybody may come in: to found one and to change it. It stays open until the server has taken it.</summary>
    internal sealed class GuildWordsPopUp : MenuPopUp
    {
        private readonly bool _new;
        private readonly Action<string, string, bool, GuildWordsPopUp> _send;

        /// <summary>The server counts the letters. This only ends a keyboard that nobody watches.</summary>
        private readonly Field _name = new Field(40, TypingKind.Words), _about = new Field(200, TypingKind.Words);
        private bool _open = true;

        public GuildWordsPopUp(GuildInfo? guild, Action<string, string, bool, GuildWordsPopUp> send)
        {
            (_new, _send) = (guild == null, send);
            if (guild == null) return;
            _name.Set(guild.Name);
            _about.Set(guild.About);
            _open = guild.Open;
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part("Box", "pop-up", "middle", 60, 590, 960, 1110, e => e.Text = words.Text(_new ? TextIds.Found : TextIds.Edit));
            yield return Make.Part("GuildName", "list-row", "middle", 104, 750, 872, 150, e => (e.Icon, e.Text, e.Text2) = ("guild", _name.Text == "" ? words.Text(TextIds.Write) : _name.Text, words.Text(TextIds.GuildName)));
            // All of it can be read while it is typed, so its words stand in lines.
            yield return Make.Part("GuildAbout", "list-row", "middle", 104, 916, 872, 374);
            yield return Make.Part("GuildAbout/Sign", "art", "middle", 128, 1048, 110, 110, e => e.Art = "icon_chat"); // that of the row would grow with it
            yield return Make.Text("GuildAbout/Words", "middle", 256, 932, 640, 290, _about.Text == "" ? words.Text(TextIds.Write) : _about.Text, "label", "left", true);
            yield return Make.Text("GuildAbout/Name", "middle", 256, 1228, 640, 50, words.Text(TextIds.GuildAbout), "quiet");
            yield return Make.Text("Open/Words", "middle", 130, 1325, 620, 110, words.Text(TextIds.GuildLetsIn), "body", "left", true);
            yield return Make.Part("Open", "switch", "middle", 790, 1340, 180, 80, e => e.On = _open);
            yield return Make.Part("Close", "second-button", "middle", 110, 1540, 410, 130, e => e.Text = words.Text(Menu.TextIds.Close));
            yield return Make.Part("Send", "main-button", "middle", 560, 1540, 410, 130, e =>
            {
                e.Text = words.Text(_new ? TextIds.FoundYes : TextIds.Send);
                if (_name.Text.Trim() == "") e.Tint = "off";
            });
        }

        public override void Tick(float milliseconds)
        {
            var name = _name.Tick();
            if (_about.Tick() || name) Show();
        }

        public override void Left()
        {
            _name.End();
            _about.End();
        }

        public override void Tapped(string id)
        {
            if (id == "Close") Desk.Close(this);
            else if (id == "GuildName" || id == "Send" && _name.Text.Trim() == "")
            {
                _about.End();
                _name.Begin(Desk.Words.Text(TextIds.GuildName));
            }
            else if (id == "GuildAbout")
            {
                _name.End();
                _about.Begin(Desk.Words.Text(TextIds.GuildAbout));
            }
            else if (id == "Open")
            {
                _open = !_open;
                Show();
            }
            else if (id == "Send") _send(_name.Text.Trim(), _about.Text.Trim(), _open, this);
        }
    }
}
