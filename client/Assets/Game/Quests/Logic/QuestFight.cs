using System;
using System.Linq;
using System.Threading.Tasks;
using Game.BattleView;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Game.Sim;
using Game.Sim.FromConfig;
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

        /// <summary>The fight that was opened last, as the server gave it. Whoever sends the end needs its Token.</summary>
        public static BattleInfo? Now { get; private set; }

        /// <param name="auto">False: nothing happens by itself. True: each unit as its owner set it, or as a new one is.</param>
        public static void Start(MenuDesk desk, string stage, long[] units, bool auto, string configHash)
        {
            var request = new StartBattleRequest
            {
                RequestId = Guid.NewGuid(),
                Stage = stage,
                Units = units,
                Auto = auto ? Array.Empty<BattleAuto?>() : units.Select(_ => (BattleAuto?)Off()).ToArray(),
                ConfigHash = configHash,
            };
            _ = desk.ChangeAsync(request, (s, r) => s.Service<IBattleService>().StartBattle(r), battle =>
            {
                TakeEnergy(desk, battle.Energy);
                if (battle.Closed == null) Enter(desk, battle);
                else desk.Open(new MessagePopUp(desk.Words.Text(TextIds.OpenTitle), desk.Words.Text(TextIds.ClosedOld, ("stage", Stages.Name(desk, battle.Closed.Stage)), ("energy", battle.Closed.CostBack)),
                    null, desk.Words.Text(TextIds.Ok), () => Enter(desk, battle)));
            }, refusal =>
            {
                switch (Game.Net.ServerFaults.CodeOf(refusal))
                {
                    case BattleErrorCodes.StillOpen:
                        desk.Open(new OpenBattlePopUp());
                        return true;
                    case DailyErrorCodes.NotEnoughEnergy:
                        desk.Open(new EnergyPopUp());
                        desk.Refresh(); // the server counts another number than was shown
                        return true;
                    default:
                        return false;
                }
            });
        }

        /// <summary>Also a fight that was begun before and is still open.</summary>
        public static void Enter(MenuDesk desk, BattleInfo battle)
        {
            var order = new FightOrder(battle.Stage, battle.Units.Select(ToSim).ToArray(), battle.Seed);
            if (!IsTheSame(desk.Config, order, battle.StartHash))
            {
                GiveUp(desk, battle, TextIds.OtherVersion);
                return;
            }
            Now = battle;
            Open(order);
        }

        /// <summary>says: a text id for afterwards. Null: only how much energy came back.</summary>
        public static void GiveUp(MenuDesk desk, BattleInfo battle, string? says = null) => _ = desk.ChangeAsync(new GiveUpBattleRequest { RequestId = Guid.NewGuid(), Token = battle.Token }, (s, r) => s.Service<IBattleService>().GiveUpBattle(r), reply =>
        {
            if (Now?.Token == battle.Token) Now = null;
            TakeEnergy(desk, reply.Energy);
            desk.Open(new MessagePopUp(desk.Words.Text(TextIds.OpenTitle),
                says != null ? desk.Words.Text(says) : reply.CostBack > 0 ? desk.Words.Text(TextIds.GaveUpBack, ("energy", reply.CostBack)) : desk.Words.Text(TextIds.GaveUp), desk.Words.Text(TextIds.Ok)));
        });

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
