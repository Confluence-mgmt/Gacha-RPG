using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Game.UiKit;
using Grpc.Core;

namespace Game.Units
{
    /// <summary>
    /// How strong the team is, in one number: what the server says of each of them and of what he wears, weighed as the Arena does (power in config/arena.json). So a team has the same number
    /// everywhere. Nothing is decided by it.
    /// </summary>
    public sealed class TeamPower
    {
        private const string Chip = "Power";
        private int _asked;
        private long? _is;
        private long[] _of = Array.Empty<long>();

        /// <summary>Of these units, or null while nobody knows.</summary>
        private long? For(IEnumerable<long> team) => _of.SequenceEqual(team) ? _is : null;

        public static long Of(Config.GameConfig config, IEnumerable<StatsInfo> team, IEnumerable<UnitSlotsLook> worn)
        {
            if (!(config.Arena?.Rules.Power is { } weigh)) return 0;
            long One(long hp, long atk, long def) => hp * weigh.HpBp + atk * weigh.AtkBp + def * weigh.DefBp;
            return (team.Sum(s => One(s.Hp, s.Atk, s.Def)) + worn.SelectMany(w => w.Slots).Where(s => s.Item != null).Sum(s => One(s.Item!.Numbers.Hp, s.Item.Numbers.Atk, s.Item.Numbers.Def))) / 10_000;
        }

        /// <summary>
        /// Asks for it. Without an answer the page does not say it: the number of before may be wrong by now. When the line is gone the desk has to hear of it, or its Retry would not ask for this
        /// again (T-242). A refusal is only a number less.
        /// </summary>
        public async Task AskAsync(MenuDesk desk, IEnumerable<UnitInfo?> team)
        {
            var asked = ++_asked;
            var ids = team.Where(u => u != null).Select(u => u!.Id).ToArray();
            if (!_of.SequenceEqual(ids)) _is = null;
            _of = ids;
            if (team.Any(u => u != null && UnitCards.Row(desk, u.Unit) == null)) return; // newer than this app: it cannot say what the team is worth
            try
            {
                var stats = ids.Select(u => desk.Server.Service<IGrowthService>().GetGrowth(new GetGrowthRequest { UnitId = u }).ResponseAsync).ToArray();
                // Only of those who wear something.
                var worn = ids.Where(u => desk.Player.Items.Any(i => i.WornBy == u)).Select(u => desk.Server.Service<IEquipmentService>().GetUnitEquipment(new GetUnitEquipmentRequest { UnitId = u }).ResponseAsync).ToArray();
                await Task.WhenAll(stats.Cast<Task>().Concat(worn));
                if (asked == _asked) _is = Of(desk.Config, stats.Select(s => s.Result.Stats), worn.Select(w => w.Result.Unit));
            }
            catch (RpcException fault)
            {
                if (asked != _asked) return;
                _is = null;
                if (ServerFaults.Of(fault) == ServerFault.NoAnswer) throw;
            }
        }

        /// <summary>For a page that asks by itself and got no answer.</summary>
        public void Forget() => (_asked, _is) = (_asked + 1, null);

        /// <summary>For a page that knows the numbers already.</summary>
        public void Set(long[] ids, long power) => (_asked, _of, _is) = (_asked + 1, ids, power);

        /// <summary>Which team it is, between the title and that number. A number of two digits has smaller letters, or it would lie on the title.</summary>
        public static Element Name(MenuDesk desk, int number) =>
            Make.Text("Team", "top", 638, 400, 158, 52, desk.Words.Text(TextIds.Team, ("number", number)), number < 10 ? "section" : "button", "right");

        /// <summary>The number beside the title. A tap says in one line what it is.</summary>
        public IEnumerable<Element> Parts(MenuDesk desk, IEnumerable<UnitInfo?> team)
        {
            if (!(For(team.Where(u => u != null).Select(u => u!.Id)) is { } power) || power == 0) yield break;
            yield return Make.Part(Chip, "currency-chip", "top", 806, 396, 248, 60, e => (e.Form, e.Icon, e.Text, e.On) = ("info", "blade", Written.Number(power), true));
        }

        /// <summary>True: the tap was for it.</summary>
        public static bool Tapped(MenuDesk desk, string id)
        {
            if (id != Chip) return false;
            desk.Open(new MessagePopUp(desk.Words.Text(TextIds.Power), desk.Words.Text(TextIds.PowerIs), desk.Words.Text(TextIds.Shut)));
            return true;
        }
    }
}
