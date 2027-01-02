using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game.App;
using Game.BattleView;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Game.Sim;
using Game.Sim.FromConfig;
using Grpc.Core;
using MagicOnion;
using GameConfig = Game.Config.GameConfig;

namespace Game.Quests
{
    /// <summary>
    /// From Battle to the fight. The server fixes the team, the dice and the config, the app only builds what he says and looks whether
    /// it comes to the same. If not, it gives the fight back at once: nothing is lost then.
    /// </summary>
    public static class QuestFight
    {
        /// <summary>Opens the Battle scene. False: one is loading already. QuestsFeature sets it, a test its own.</summary>
        public static Func<FightOrder, bool> Open { get; set; } = _ => false;

        /// <summary>
        /// The page of a fight that ended on this phone and whose answer is not here yet, by its token, or whichever it is for null. Results
        /// sets it. Null: there is none. Giving such a fight up, or going on with it, would throw a win away.
        /// </summary>
        public static Func<Guid?, MenuPage?>? Result { get; set; }

        /// <summary>
        /// Brings a fight that was begun before to where it stood on this phone. Resume sets it. The order is null when this app would play another
        /// fight. The answer: what to open, or what to say instead when it cannot go on. Null: every fight begins at its start.
        /// </summary>
        public static Func<MenuDesk, BattleInfo, FightOrder?, Task<(FightOrder? Order, MenuPopUp? Instead)>>? GoOn { get; set; }

        /// <summary>The server has heard how the fight with this token ended. What the phone kept of it can go. Resume sets it.</summary>
        public static Action<Guid>? Over { get; set; }

        /// <summary>How the units of the player play on Auto. Whoever keeps that sets it (README.md). Null: each unit fights as a new one does.</summary>
        public static IAutoSettings? Settings { get; set; }

        private static BattleInfo? _now;
        private static Guid _whose;

        /// <summary>The fight that was opened last, as the server gave it. Whoever sends the end needs its Token. Another player on this phone has none.</summary>
        public static BattleInfo? Now
        {
            get => _whose == SignIn.Player ? _now : null;
            private set => (_now, _whose) = (value, SignIn.Player);
        }

        /// <summary>Until then the server takes the end of Now, by his clock.</summary>
        public static long UntilMs { get; private set; }

        /// <summary>Older fights were closed, and the player has not read of them yet, the first one first. As long as the app runs. Another player has another way.</summary>
        private static readonly ConditionalWeakTable<MenuWay, Unread> News = new ConditionalWeakTable<MenuWay, Unread>();

        private sealed class Unread
        {
            public List<ClosedBattle> Closed { get; } = new List<ClosedBattle>();
        }

        /// <summary>
        /// Says it to who was somewhere else when the answer came. The page with Battle and every list of stages call it with each picture; it waits until
        /// nothing is in front and no answer is on its way. The new fight does not begin with it: the next tap on Battle asks about that one.
        /// </summary>
        internal static void TellOfTheOld(MenuDesk desk, MenuPage page)
        {
            if (!News.TryGetValue(desk.Way, out var news) || news.Closed.Count == 0 || desk.PopUp != null || desk.Busy || !desk.Stands(page)) return;
            Tell(desk, news.Closed, news.Closed[0]);
        }

        // Apart, so that a picture in which nothing is told makes nothing: whatever a lambda needs is made where its method begins.
        private static void Tell(MenuDesk desk, List<ClosedBattle> closed, ClosedBattle old)
        {
            var (title, text) = AboutTheOld(desk, old);
            desk.Open(new MessagePopUp(title, text, desk.Words.Text(TextIds.Ok), back: () => closed.Remove(old)));
        }

        private static (string Title, string Text) AboutTheOld(MenuDesk desk, ClosedBattle old) => (desk.Words.Text(TextIds.ClosedTitle),
            desk.Words.Text(old.CostBack > 0 ? TextIds.ClosedOldBack : TextIds.ClosedOld, ("stage", Stages.Name(desk, old.Stage)), ("energy", old.CostBack)));

        /// <summary>All that has to be there before a fight can begin, for LoadAsync of the page with the button. The answer: the config that the server plays with, for Start.</summary>
        public static async Task<string> BeforeAsync(MenuDesk desk)
        {
            var version = desk.Server.Service<IPlayerService>().GetConfigVersion().ResponseAsync;
            await Task.WhenAll(version, Settings?.LoadAsync(desk) ?? Task.CompletedTask);
            return version.Result.ContentHash;
        }

        /// <param name="auto">False: nothing happens by itself. True: each unit as Settings says, else as a new one is.</param>
        /// <param name="otherConfig">The server plays with another config by now than the one that was named.</param>
        /// <param name="run">The fight is one of many that follow by themselves (ByItself). Null: it stands alone.</param>
        public static void Start(MenuDesk desk, string stage, long[] units, bool auto, string configHash, Action otherConfig, ByItselfRun? run = null)
        {
            // One that never came to a fight, as when the first one was refused after another page had come.
            if (run == null && ByItself.Now is { Fights: 0 } empty) ByItself.Forget(empty);
            // The later ones of a run have a page of their own for how it ended, so no window opens over it.
            var later = run?.Fights > 0;
            var request = new StartBattleRequest
            {
                RequestId = Guid.NewGuid(),
                Stage = stage,
                Units = units,
                Auto = !auto ? units.Select(_ => (BattleAuto?)Off()).ToArray() : Settings is { } his ? units.Select(his.Of).ToArray() : Array.Empty<BattleAuto?>(),
                ConfigHash = configHash,
                SimVersion = SimInfo.Version,
            };
            var (from, news) = (desk.Page!, News.GetOrCreateValue(desk.Way));
            // Kept as soon as it is here: when another scene came meanwhile, nobody below hears of the answer.
            async UnaryResult<BattleInfo> Call(GameConnection server, StartBattleRequest r)
            {
                BattleInfo battle;
                try { battle = await server.Service<IBattleService>().StartBattle(r); }
                catch (RpcException fault)
                {
                    ByItself.NotBegun(run, fault);
                    throw;
                }
                if (battle.Closed != null) news.Closed.Add(battle.Closed);
                if (run != null)
                {
                    run.Began(battle);
                    ByItself.Keep(run);
                }
                return battle;
            }
            _ = desk.ChangeAsync(request, Call, battle =>
            {
                TakeEnergy(desk, battle.Energy);
                if (!desk.Stands(from)) // he has gone on: it stays open, and the next tap on Battle asks about it
                {
                    ByItself.Drop(run, TextIds.StopLeft);
                    return;
                }
                var until = desk.Now.ToUnixTimeMilliseconds() + battle.FinishWithinMs;
                if (battle.Closed == null) Enter(desk, battle, until);
                else
                {
                    var (title, text) = AboutTheOld(desk, battle.Closed);
                    desk.Open(new MessagePopUp(title, text, null, desk.Words.Text(TextIds.Ok), () =>
                    {
                        news.Closed.Remove(battle.Closed);
                        Enter(desk, battle, until);
                    }));
                }
            }, refusal =>
            {
                if (!later) ByItself.Drop(run, TextIds.StopNotBegun);
                if (!desk.Stands(from)) return false;
                switch (ServerFaults.CodeOf(refusal))
                {
                    case BattleErrorCodes.StillOpen when later:
                        return true;
                    case BattleErrorCodes.StillOpen:
                        desk.Open(new OpenBattlePopUp());
                        return true;
                    case DailyErrorCodes.NotEnoughEnergy:
                        if (!later) desk.Open(new EnergyPopUp(stage, desk.Player.Daily.Energy));
                        desk.Refresh(); // the server counts another number than was shown
                        return true;
                    case BattleErrorCodes.OtherConfig:
                        otherConfig();
                        return false;
                    default:
                        return false;
                }
            }, () => ByItself.Drop(run, TextIds.StopNotBegun));
        }

        /// <summary>Also a fight that was begun before and is still open.</summary>
        /// <param name="untilMs">When the time to finish it is over, by the clock of the server.</param>
        /// <param name="goesOn">It was begun before, so it goes on where it stood.</param>
        public static void Enter(MenuDesk desk, BattleInfo battle, long untilMs, bool goesOn = false)
        {
            if (Now?.Token != battle.Token) Now = null; // only one can be open, so that one is over
            var order = new FightOrder(battle.Stage, battle.Units.Select(ToSim).ToArray(), battle.Seed) { FollowsByItself = ByItself.Of(battle.Token) is { Fights: > 0 } };
            var goOn = goesOn ? GoOn : null;
            var same = IsTheSame(desk.Config, order, battle.StartHash);
            if (!same && goOn == null)
            {
                ByItself.Drop(ByItself.Of(battle.Token), TextIds.StopNotBegun);
                GiveUp(desk, battle, true);
                return;
            }
            // First the sheet that takes the taps. Where none can come up the menus are gone, or another fight is loading.
            var leaving = new LeavingPopUp();
            if (!desk.Open(leaving))
            {
                ByItself.Drop(ByItself.Of(battle.Token), TextIds.StopNotBegun);
                return;
            }
            if (goOn == null) Begin(desk, battle, untilMs, order, leaving);
            else _ = GoOnAsync(desk, battle, untilMs, goOn(desk, battle, same ? order : null), leaving);
        }

        private static void Begin(MenuDesk desk, BattleInfo battle, long untilMs, FightOrder order, LeavingPopUp leaving)
        {
            if (Open(order)) (Now, UntilMs) = (battle, untilMs);
            else
            {
                ByItself.Drop(ByItself.Of(battle.Token), TextIds.StopNotBegun);
                desk.Close(leaving);
            }
        }

        private static async Task GoOnAsync(MenuDesk desk, BattleInfo battle, long untilMs, Task<(FightOrder? Order, MenuPopUp? Instead)> asked, LeavingPopUp leaving)
        {
            var player = SignIn.Player;
            var (order, instead) = await asked;
            if (!desk.Stands(leaving) || player != SignIn.Player) desk.Close(leaving);
            else if (order != null) Begin(desk, battle, untilMs, order, leaving);
            else
            {
                desk.Close(leaving);
                if (instead != null) desk.Open(instead);
            }
        }

        /// <summary>The server has heard how this one ended, or will not hear of it any more.</summary>
        /// <param name="isSure">False: nobody knows whether it is over.</param>
        public static void Ended(Guid token, bool isSure = true)
        {
            if (Now?.Token == token) Now = null;
            if (isSure) Over?.Invoke(token);
        }

        /// <param name="otherVersion">Not the player wants it: this app would play it in another way.</param>
        public static void GiveUp(MenuDesk desk, BattleInfo battle, bool otherVersion = false) => GiveUp(desk, battle, otherVersion, desk.Page!);

        private static void GiveUp(MenuDesk desk, BattleInfo battle, bool otherVersion, MenuPage from) => _ = desk.ChangeAsync(new GiveUpBattleRequest { RequestId = Guid.NewGuid(), Token = battle.Token }, (s, r) => s.Service<IBattleService>().GiveUpBattle(r), reply =>
        {
            Ended(battle.Token);
            TakeEnergy(desk, reply.Energy);
            if (!desk.Stands(from)) return;
            var back = reply.CostBack > 0;
            var says = otherVersion ? back ? TextIds.OtherVersionBack : TextIds.OtherVersion : back ? TextIds.GaveUpBack : TextIds.GaveUp;
            desk.Open(new MessagePopUp(desk.Words.Text(otherVersion ? TextIds.OtherVersionTitle : TextIds.GaveUpTitle), desk.Words.Text(says, ("energy", reply.CostBack)), desk.Words.Text(TextIds.Ok)));
        }, null, () => Ended(battle.Token, false)); // perhaps it is over. If not, Battle finds it and goes on with it

        /// <summary>The same few lines as in Game.Server/Battles/Fighters.cs. Nothing is worked out here.</summary>
        public static PlayerUnit ToSim(BattleUnit unit) => new PlayerUnit
        {
            UnitId = unit.Unit,
            Tier = (Tier)unit.Tier,
            MaxHealth = unit.MaxHealth,
            Attack = unit.Attack,
            Defense = unit.Defense,
            Equipment = unit.Items,
            Worn = unit.Worn.Select(i => i == null ? (ItemPower?)null : new ItemPower(i.StrengthBp, i.PowerBp, i.CooldownMs)).ToArray(),
            PlayerSlot = unit.PlayerSlot,
            UnitSlot = unit.UnitSlot,
            Auto = unit.Auto == null ? new AutoSetup() : new AutoSetup
            {
                Modes = unit.Auto.Modes.Select(m => (AutoMode)m).ToArray(),
                Arts = (Game.Sim.AutoArts?)unit.Auto.Arts,
                Rules = unit.Auto.Rules.Select(r => new AutoRule { Condition = (Game.Sim.AutoCondition)r.Condition, Value = r.Value, Action = (ActionSlot)r.Action }).ToArray(),
            },
        };

        internal static BattleAuto Off() => new BattleAuto { Modes = Enum.GetValues(typeof(AutoSlot)).Cast<AutoSlot>().Select(_ => (int)AutoMode.Off).ToArray() };

        private static bool IsTheSame(GameConfig config, FightOrder order, ulong hash)
        {
            try { return BattleFingerprint.Of(RulesFromConfig.Make(config), SetupFromConfig.Make(config, order.Stage, order.Party), order.Seed) == hash; }
            catch (ConfigToSimException) { return false; } // the server knows a stage, a unit or an item that this app does not
        }

        private static void TakeEnergy(MenuDesk desk, EnergyInfo? energy)
        {
            if (energy == null) return;
            var daily = desk.Player.Daily;
            daily.Energy = energy;
            desk.Player.Take(daily);
        }
    }
}
