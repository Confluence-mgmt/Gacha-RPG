using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Net;
using Game.Net.Tests;

namespace Game.MoveAccount.Tests
{
    /// <summary>
    /// Links, two accounts and the end of a link as the real server has them (server/Game.Server/Linking, AccountChoice, LinkEnding), in small: numbers that are good
    /// once, proofs of a linked login, and a look before going on.
    /// </summary>
    public sealed class LinkCalls
    {
        private const long Day = 86_400_000;

        private readonly FakeServer _server;
        private readonly Dictionary<string, (LoginProvider Provider, Guid Player)> _numbers = new Dictionary<string, (LoginProvider, Guid)>();
        private readonly Dictionary<Guid, (Guid Mine, Guid Other)> _choices = new Dictionary<Guid, (Guid, Guid)>();
        private long _id = 10;

        public LinkCalls(FakePlayer player)
        {
            _server = player.Server;
            _server
                .Read("ILinkingService/GetLinks", Links)
                .Change<BeginProofRequest, SignInNumber>("ILinkingService/BeginProof", r =>
                {
                    var number = "number-" + r.RequestId;
                    _numbers[number] = (r.Provider, _server.Playing);
                    return new SignInNumber { Number = number, Nonce = new string('a', 64), EndsAtMs = _server.TimeMs + 600_000 };
                })
                .Change<LinkRequest, LinksInfo>("ILinkingService/Link", r =>
                {
                    Linked.Add(r);
                    var login = Prove(r.Login);
                    var confirm = r.Confirm == null ? ((LoginProvider Provider, string Who)?)null : Prove(r.Confirm);
                    if (Refused != null) throw FakeServer.Refused(Refused);
                    var own = Logins.Where(l => l.Player == _server.Playing).ToArray();
                    if (own.FirstOrDefault(l => l.Is(login)) is { } back)
                    {
                        back.KeptUntilMs = null;
                        return Links();
                    }
                    var kept = own.Where(l => l.KeptUntilMs != null).ToArray();
                    if (kept.Length > 1 || kept.Any(l => confirm == null || !l.Is(confirm.Value))) throw FakeServer.Refused(LinkingErrorCodes.KeptLogin);
                    if (kept.Length == 0 && own.Length > 0 && own.All(l => confirm == null || !l.Is(confirm.Value))) throw FakeServer.Refused(LinkingErrorCodes.NeedsConfirm);
                    if (own.Any(l => l.KeptUntilMs == null && l.Provider == login.Provider)) throw FakeServer.Refused(LinkingErrorCodes.OtherLogin);
                    if (Logins.Any(l => l.Is(login))) throw FakeServer.Refused(LinkingErrorCodes.LoginTaken);
                    Add(_server.Playing, login.Provider, login.Who);
                    return Links();
                })
                .Change<UnlinkRequest, LinksInfo>("ILinkingService/Unlink", r =>
                {
                    var confirm = Prove(r.Confirm);
                    var own = Logins.Where(l => l.Player == _server.Playing && l.KeptUntilMs == null).ToArray();
                    if (own.All(l => !l.Is(confirm))) throw FakeServer.Refused(LinkingErrorCodes.NeedsConfirm);
                    var goes = own.FirstOrDefault(l => l.Provider == r.Provider && l.Id == r.LoginId) ?? throw FakeServer.Refused(LinkingErrorCodes.NotLinked);
                    goes.KeptUntilMs = _server.TimeMs + 14 * Day;
                    return Links();
                })
                .Change<SignOutOthersRequest, LinksInfo>("ILinkingService/SignOutOthers", _ =>
                {
                    Phones.Clear();
                    return Links();
                })
                .Change<SeeNewsRequest, LinksInfo>("ILinkingService/SeeNews", r =>
                {
                    News.RemoveAll(n => n.Id <= r.UpTo);
                    return Links();
                })
                .Change<ChoiceLookRequest, ChoiceReply>("IAccountChoiceService/Look", r =>
                {
                    var login = Prove(r.Login);
                    var owner = Logins.FirstOrDefault(l => l.Is(login))?.Player;
                    if (owner == null || owner == _server.Playing) return new ChoiceReply { Opens = owner == null ? LoginOpens.Nothing : LoginOpens.ThisAccount };
                    var id = Guid.NewGuid();
                    _choices[id] = (_server.Playing, owner.Value);
                    return new ChoiceReply { Opens = LoginOpens.OtherAccount, ChoiceId = id, EndsAtMs = _server.TimeMs + 600_000, Mine = Mine, Other = Other, MakesOtherYounger = Younger };
                })
                .Change<ChoiceGoOnRequest, LoginReply>("IAccountChoiceService/GoOn", r =>
                {
                    Went.Add(r);
                    if (GoOnRefused != null) throw FakeServer.Refused(GoOnRefused);
                    // A key that the server knows already may be remembered as a teenager's, and would always be refused (T-117).
                    if (_server.Opens(r.DeviceSecret) != null || !Fresh.Add(Convert.ToBase64String(r.DeviceSecret))) throw FakeServer.Refused(AccountChoiceErrorCodes.Changed);
                    if (!_choices.Remove(r.ChoiceId, out var choice) || choice.Mine != _server.Playing) throw FakeServer.Refused(AccountChoiceErrorCodes.Over);
                    _server.LetIn(r.DeviceSecret, choice.Other);
                    return new LoginReply { PlayerId = choice.Other, SessionToken = "of the other" };
                })
                .Change<EndLoginRequest, DeletionInfo>("ILinkEndingService/EndLogin", r =>
                {
                    if (r.Code != "code-of-apple") throw FakeServer.Refused(LinkingErrorCodes.NotProven);
                    Live.Remove(r.Provider);
                    return Deletion();
                });
        }

        public sealed class Login
        {
            public long Id;
            public Guid Player;
            public LoginProvider Provider;
            public string Who = "";
            public long? KeptUntilMs;

            public bool Is((LoginProvider Provider, string Who) login) => Provider == login.Provider && Who == login.Who;
        }

        public List<Login> Logins { get; } = new List<Login>();
        public List<OtherPhone> Phones { get; } = new List<OtherPhone>();
        public List<LinkNews> News { get; } = new List<LinkNews>();
        public List<LinkRequest> Linked { get; } = new List<LinkRequest>();
        public List<ChoiceGoOnRequest> Went { get; } = new List<ChoiceGoOnRequest>();
        public HashSet<string> Fresh { get; } = new HashSet<string>();
        public List<LoginProvider> Open { get; } = new List<LoginProvider> { LoginProvider.Apple, LoginProvider.Google };
        public List<LoginProvider> Live { get; } = new List<LoginProvider>();

        /// <summary>LinksInfo.LinkRefused.</summary>
        public string? Closed { get; set; }

        /// <summary>The next Link is refused with it.</summary>
        public string? Refused { get; set; }

        public string? GoOnRefused { get; set; }
        public bool Younger { get; set; }

        public AccountCard Mine { get; set; } = new AccountCard { Tag = 111111, Rank = 7, CrystalsPaid = 460, CrystalsFree = 1000, HasBought = true, Units = Units("u05", "u08"), LastPlayedMs = 1_798_200_000_000 };
        public AccountCard Other { get; set; } = new AccountCard { Tag = 4242, Name = "Luna", Rank = 42, CrystalsPaid = 0, CrystalsFree = 12_340, Units = Units("u01", "u02", "u04"), LastPlayedMs = 1_797_000_000_000, Linked = new[] { LoginProvider.Apple } };

        public static AccountUnit[] Units(params string[] ids) => ids.Select(id => new AccountUnit { Unit = id, Tier = 4, Level = 60 }).ToArray();

        public Login Add(Guid player, LoginProvider provider, string who = "me", long? keptUntilMs = null)
        {
            var login = new Login { Id = ++_id, Player = player, Provider = provider, Who = who, KeptUntilMs = keptUntilMs };
            Logins.Add(login);
            return login;
        }

        public DeletionInfo Deletion() => new DeletionInfo { IsRunning = true, CanTakeBack = true, EndsAtMs = _server.TimeMs + 14 * Day, LatestAtMs = _server.TimeMs + 17 * Day, LiveLinks = Live.ToArray(), EndsWithCode = Live.Where(l => l == LoginProvider.Apple).ToArray() };

        public LinksInfo Links()
        {
            var own = Logins.Where(l => l.Player == _server.Playing).ToArray();
            var ends = own.Select(l => l.KeptUntilMs).OfType<long>().OrderByDescending(e => e).ToArray();
            return new LinksInfo
            {
                Providers = LoginWindows.Both.Where(p => Open.Contains(p) || own.Any(l => l.Provider == p)).Select(p => new LinkInfo { Provider = p, IsOpen = Open.Contains(p), IsLinked = own.Any(l => l.Provider == p && l.KeptUntilMs == null) }).ToArray(),
                LinkRefused = Closed,
                OtherPhones = Phones.ToArray(),
                News = News.ToArray(),
                Logins = own.Select(l => new LinkedLogin { Id = l.Id, Provider = l.Provider, IsLinked = l.KeptUntilMs == null, KeptUntilMs = l.KeptUntilMs ?? _server.TimeMs + 14 * Day }).ToArray(),
                LinkWaitsUntilMs = ends.Length == 0 ? (long?)null : ends[Math.Min(1, ends.Length - 1)],
                OnlyThisPhone = Phones.Count == 0 && own.All(l => l.KeptUntilMs != null),
            };
        }

        private (LoginProvider Provider, string Who) Prove(LoginProof proof)
        {
            if (!_numbers.Remove(proof.Number, out var made) || made != (proof.Provider, _server.Playing)) throw FakeServer.Refused(LinkingErrorCodes.NumberOver);
            return (proof.Provider, proof.Token.Substring("token of ".Length));
        }
    }
}
