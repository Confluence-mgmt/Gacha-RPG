using System;
using System.Linq;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Contracts;
using Game.Menu;
using Game.Quests;
using Game.Sim.FromConfig;
using GameConfig = Game.Config.GameConfig;

namespace Game.RoomScreens
{
    /// <summary>Opens the Battle scene for the fight of a room, and leads back to the room. RoomScreensFeature puts it into the seams of the others.</summary>
    public static class RoomFights
    {
        private static GameConfig? _config;
        private static Guid _tried, _broken;

        /// <summary>The one that stands on the screen, or did last. Null: none since the app began.</summary>
        public static ServerFight? Now { get; private set; }

        /// <summary>Leaves the Battle scene. RoomScreensFeature sets it, a test its own.</summary>
        public static Action Leave { get; set; } = () => { };

        /// <summary>A fault of ours that the player does not hear of.</summary>
        public static Action<Exception> Report { get; set; } = _ => { };

        /// <summary>This app cannot show it: it came to something else twice. The room says how it goes.</summary>
        public static bool IsBroken(Guid fight) => _broken == fight;

        /// <summary>For RoomPlaces.ShowFight. False: the room itself says how the fight goes.</summary>
        public static bool Show(MenuDesk desk, RoomSession session)
        {
            if (!(session.Fight is { } fight) || IsBroken(fight.Info.Fight)) return false;
            _config = desk.Config;
            if (Order(session, desk.Config) is { } order) return Open(order);
            _broken = fight.Info.Fight;
            desk.Open(new MessagePopUp(desk.Words.Text(TextIds.OtherView), desk.Words.Text(TextIds.OtherViewAbout), desk.Words.Text(Menu.TextIds.Close)));
            return false;
        }

        /// <summary>Ended, and for every other fight whoever was there before.</summary>
        public static Func<FightOrder, Overlay, EndPhase, bool> EndedBefore(Func<FightOrder, Overlay, EndPhase, bool>? others) =>
            (order, overlay, phase) => Ended(order) ?? others?.Invoke(order, overlay, phase) == true;

        /// <summary>
        /// For BattleOverlayFeature.Ended, before anybody else. The end of such a fight is the server's: the overlay shows no results of its own and
        /// leads back to the room, and whoever hears of the ends of other fights does not hear of this one.
        /// </summary>
        public static bool? Ended(FightOrder order) => order.Together?.Source is ServerFight ? true : (bool?)null;

        /// <summary>For BattleOverlayFeature.TallyOf. Null: not a fight of a room.</summary>
        public static Tally? TallyOf(Fight fight) => (fight.Source as ServerFight)?.Tally;

        /// <summary>The same fight as the server's, or null: this app would play another one.</summary>
        private static (FightOrder Order, ServerFight Source)? Order(RoomSession session, GameConfig config)
        {
            var info = session.Fight!.Info;
            var source = new ServerFight(session, e => Report(e));
            var order = new FightOrder(info.Stage, info.Units.Select(QuestFight.ToSim).ToArray(), info.Seed,
                new Together(source, session.Room?.You ?? 0, (info.ArtsChain.Ticks, info.ArtsChain.StepBp, info.ArtsChain.MostBp), info.Rules));
            try
            {
                if (order.Fingerprint(config) == info.StartHash) return (order, source);
                Report(new InvalidOperationException("The fight of a room on " + info.Stage + " begins in another way on this phone than at the server."));
            }
            catch (ConfigToSimException e) { Report(e); } // the server knows a stage, a unit or a rule that this app does not
            return null;
        }

        private static bool Open((FightOrder Order, ServerFight Source) next)
        {
            var (order, source) = next;
            var before = Now;
            source.Over += () => Leave();
            source.TruthCame += () => Again(source);
            if (!QuestFight.Open(order)) return false;
            before?.Stop();
            Now = source;
            return true;
        }

        /// <summary>The phone went wrong, and the truth is here. Once more with it. A second time would only go wrong again.</summary>
        private static void Again(ServerFight wrong)
        {
            var isSecond = _tried == wrong.Id;
            _tried = wrong.Id;
            if (!isSecond && _config != null && Order(wrong.Session, _config) is { } next && Open(next)) return;
            _broken = wrong.Id;
            Leave();
        }

        /// <summary>For the start of the app and for tests: nothing of a player before stays.</summary>
        public static void Forget()
        {
            Now?.Stop();
            (Now, _config, _tried, _broken) = (null, null, default, default);
        }
    }
}
