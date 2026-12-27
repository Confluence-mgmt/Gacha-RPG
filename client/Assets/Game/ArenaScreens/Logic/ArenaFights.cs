using System;
using System.Linq;
using System.Threading.Tasks;
using Game.App;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Contracts;
using Game.Menu;
using Game.Quests;
using Game.Resume;
using Game.Sim;
using Game.Sim.FromConfig;
using GameConfig = Game.Config.GameConfig;

namespace Game.ArenaScreens
{
    /// <summary>What came out when a fight of the server was put together on this phone.</summary>
    public enum ArenaStart
    {
        Fights,
        /// <summary>Its taps reach the last blow: only the answer of the server is missing.</summary>
        IsOver,
        /// <summary>This app would play another fight than the server.</summary>
        OtherGame,
        /// <summary>The taps of this phone do not lead to where it stood.</summary>
        Broken,
        /// <summary>The disk has not let go of the taps yet.</summary>
        Busy,
    }

    /// <summary>A fight that can go into the Battle scene, or why not.</summary>
    public sealed class ArenaReady
    {
        internal ArenaReady(ArenaStart how) => How = how;

        public ArenaStart How { get; }
        internal ArenaFightInfo Info { get; set; } = null!;
        internal long UntilMs { get; set; }
        internal Fight? Fight { get; set; }
        public FightOrder? Order { get; set; }
        internal SavedFight? Saved { get; set; }
        internal Tally? Tally { get; set; }
    }

    /// <summary>How a fight ended on this phone. The same request goes out until the server has answered.</summary>
    public sealed class ArenaEnd
    {
        internal ArenaEnd(Guid player, ArenaFightInfo info, long untilMs, FinishArenaRequest request) => (Player, Info, UntilMs, Request) = (player, info, untilMs, request);

        internal Guid Player { get; }
        public ArenaFightInfo Info { get; }
        public long UntilMs { get; }
        public FinishArenaRequest Request { get; private set; }

        /// <summary>Nobody can find out any more what became of the old one. The server goes by the token, so nothing counts twice.</summary>
        internal void Renew() => Request = new FinishArenaRequest
        {
            RequestId = Guid.NewGuid(),
            Token = Request.Token,
            Taps = Request.Taps,
            Won = Request.Won,
            Ticks = Request.Ticks,
            EndHash = Request.EndHash,
            AppVersion = Request.AppVersion,
        };
    }

    /// <summary>
    /// Fights of the Arena on this phone: puts them together as the server does (ArenaSetup), opens the Battle scene, keeps the taps, and brings
    /// the end to its page. ArenaScreensFeature puts it into the seams of the others.
    /// </summary>
    public static class ArenaFights
    {
        private static ArenaReady? _now;
        private static ArenaEnd? _end;
        private static Guid _whose;
        private static bool _isNew;

        /// <summary>The taps of a fight, so that a closed app finds it where it stood. Null: nothing is kept.</summary>
        public static SavedFights? Files { get; set; }

        public static string AppVersion { get; set; } = "";
        public static Action<Exception> Report { get; set; } = _ => { };

        /// <summary>Catching up runs beside the game. A test does it at once.</summary>
        public static Func<Func<ArenaReady>, Task<ArenaReady>> Aside { get; set; } = Task.Run;

        /// <summary>The end that the server has not answered yet, or that the player still looks at.</summary>
        public static ArenaEnd? End => _end?.Player == SignIn.Player ? _end : null;

        /// <summary>A fight that the server has just begun, or one that is still open.</summary>
        public static void Enter(MenuDesk desk, ArenaFightInfo info, long untilMs, bool goesOn) => desk.Open(new EntrancePopUp(info, untilMs, goesOn));

        /// <summary>From the answer of the server and the config of this app alone.</summary>
        public static Task<ArenaReady> PrepareAsync(GameConfig config, ArenaFightInfo info, long untilMs, bool goesOn)
        {
            var name = NameOf(info);
            return Aside(() =>
            {
                var ready = Make(config, info, name, goesOn);
                (ready.Info, ready.UntilMs) = (info, untilMs);
                return ready;
            });
        }

        private static ArenaReady Make(GameConfig config, ArenaFightInfo info, FightName name, bool goesOn)
        {
            Fight fight;
            PlayerUnit[] mine;
            try
            {
                mine = info.Mine.Select(QuestFight.ToSim).ToArray();
                var (rules, setup) = ArenaSetup.Make(config, mine, info.Theirs.Select(QuestFight.ToSim).ToArray(), info.DamageBp, info.HealingBp);
                if (BattleFingerprint.Of(rules, setup, info.Seed) != info.StartHash) return new ArenaReady(ArenaStart.OtherGame);
                fight = new Fight(rules, setup, info.Seed, info.Mine.Concat(info.Theirs).Select(u => u.Unit).ToArray(), config.Combat.Auto.SoloSpeeds);
            }
            catch (ConfigToSimException e) // the server knows a unit or an item that this app does not
            {
                Report(e);
                return new ArenaReady(ArenaStart.OtherGame);
            }
            SavedFight? saved = null;
            Tally? tally = null;
            // No file: it never began on this phone, as when the answer to its start was lost.
            if (goesOn && Files is { } files && files.TryRead(name, out saved, out var isBusy))
            {
                if (isBusy) return new ArenaReady(ArenaStart.Busy);
                try { tally = saved == null ? null : CatchUp.Play(fight, saved); }
                catch (Exception e) { Report(e); } // taps that nobody can tap
                if (tally == null) return new ArenaReady(ArenaStart.Broken);
            }
            return new ArenaReady(fight.IsOver ? ArenaStart.IsOver : ArenaStart.Fights) { Fight = fight, Saved = saved, Tally = tally, Order = new FightOrder(ArenaSetup.StageId, mine, info.Seed, fight) };
        }

        /// <summary>To the Battle scene. False: one is loading already.</summary>
        public static bool Open(ArenaReady ready)
        {
            if (!QuestFight.Open(ready.Order!)) return false;
            (_now, _whose) = (ready, SignIn.Player);
            return true;
        }

        /// <summary>The fight stands on the screen. Null: it is none of the Arena.</summary>
        public static FightRecorder? Began(FightOrder? order, Fight fight) => Of(order) is { } now ? Files?.Record(fight, NameOf(now.Info), now.Saved) : null;

        /// <summary>For BattleOverlayFeature.TallyOf. Null: it is at its start, or none of the Arena.</summary>
        public static Tally? TallyOf(Fight fight) => _now?.Fight == fight ? _now!.Tally : null;

        /// <summary>For BattleOverlayFeature.Ended, before those who were there: they hear nothing of a fight of the Arena.</summary>
        public static Func<FightOrder, Overlay, EndPhase, bool> EndedBefore(Func<FightOrder, Overlay, EndPhase, bool>? others) => (order, overlay, phase) => Ended(order, overlay.Fight, phase) ?? others?.Invoke(order, overlay, phase) == true;

        /// <summary>In every phase after the last blow. Null: it is none of the Arena.</summary>
        public static bool? Ended(FightOrder order, Fight fight, EndPhase phase)
        {
            if (!(Of(order) is { } now)) return null;
            // A closed app finds the end in the taps, so the moment that leads to the page is early enough.
            if (fight.IsOver && phase == EndPhase.Results && End?.Request.Token != now.Info.Token)
            {
                Keep(now, fight);
                _isNew = true;
            }
            return true;
        }

        /// <summary>For MenuPlaces.First: the end of a fight comes before the page that it was begun from.</summary>
        public static Func<MenuDesk, MenuPage?> FirstAfter(Func<MenuDesk, MenuPage?>? others) => desk =>
        {
            if (others?.Invoke(desk) is { } first) return first;
            if (!_isNew || !(End is { } end)) return null; // whoever has put it off finds it in the Arena
            _isNew = false;
            return new ArenaEndPage(end);
        };

        internal static ArenaEnd Keep(ArenaReady ready, Fight fight) => _end = new ArenaEnd(SignIn.Player, ready.Info, ready.UntilMs, new FinishArenaRequest
        {
            RequestId = Guid.NewGuid(),
            Token = ready.Info.Token,
            Taps = fight.Inputs.Select(i => new BattleTap { Tick = i.Tick, UnitSlot = i.UnitSlot, Action = (int)i.Action, Target = i.TargetSlot }).ToArray(),
            Won = fight.State.Outcome == BattleOutcome.Victory,
            Ticks = fight.State.Tick,
            EndHash = fight.Hash,
            // For the log of the server, and he takes no more than this.
            AppVersion = new string(AppVersion.Where(c => c < 128 && char.IsLetterOrDigit(c) || c == '.' || c == '+' || c == '-').Take(32).ToArray()),
        });

        /// <summary>The player has read how it ended.</summary>
        internal static void Seen(ArenaEnd end)
        {
            if (_end == end) _end = null;
        }

        /// <summary>The server knows how this fight ended, so the taps can go.</summary>
        internal static void Over(Guid token) => Files?.Forget(SignIn.Player, token);

        /// <summary>The fight is lost at once. The page asked the player before.</summary>
        internal static void GiveUp(MenuDesk desk, Guid token) => _ = desk.ChangeAsync(new GiveUpArenaRequest { RequestId = Guid.NewGuid(), Token = token }, (s, r) => s.Service<IArenaService>().GiveUpArena(r), reply =>
        {
            ArenaPlaces.Take(reply.Now);
            Over(token);
            desk.Load(desk.Page!);
        }, refusal =>
        {
            ArenaPlaces.Refused(refusal);
            if (Net.ServerFaults.CodeOf(refusal) == ArenaErrorCodes.FightOver) Over(token);
            desk.Load(desk.Page!);
            return false;
        });

        /// <summary>For the start of the app and for tests: nothing of a player before stays.</summary>
        public static void Forget()
        {
            (_now, _end, _whose, _isNew) = (null, null, default, false);
            ArenaPlaces.Forget();
        }

        private static ArenaReady? Of(FightOrder? order) => order != null && _whose == SignIn.Player && _now?.Order == order ? _now : null;

        private static FightName NameOf(ArenaFightInfo info) => new FightName(SignIn.Player, info.Token, AppVersion, info.ConfigHash, info.StartHash);
    }
}
