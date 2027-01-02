using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Game.UiKit;
using Game.Units;
using Grpc.Core;

namespace Game.Equip
{
    /// <summary>
    /// What four units wear, in the four columns that the fight has them in. Every change is with the server at once; Reset puts back what was
    /// worn when the page opened. Desk.Go(UnitPlaces.Columns, number of the team).
    /// </summary>
    public sealed class ColumnsPage : MenuPage
    {
        public override bool HasScene => true;

        private const int Slots = 3;

        /// <summary>Everything that was somewhere else when the page opened: which unit, which slot, which item. 0: nothing.</summary>
        private readonly Dictionary<(long Unit, int Slot), long> _before = new Dictionary<(long, int), long>();

        /// <summary>The same slots now, as the server said it last. What the menus knew of the player's items may be older.</summary>
        private readonly Dictionary<(long Unit, int Slot), long> _is = new Dictionary<(long, int), long>();
        private readonly Dictionary<long, UnitSlotsLook> _worn = new Dictionary<long, UnitSlotsLook>();
        private readonly Dictionary<long, StatsInfo> _stats = new Dictionary<long, StatsInfo>();
        private Work? _work;

        /// <summary>Auto equip would do something. Null: the server is asked, and has not said it yet.</summary>
        private bool? _better;
        private int _asked;
        private readonly TeamPower _power = new TeamPower();
        private readonly TeamLife _life = new TeamLife();

        /// <summary>It ends where the columns begin. Lower than in the recording (T-245): the longest spear is 400 high and stood over the title, while under the columns was an empty band.</summary>
        private static readonly TeamStrip Strip = TeamStrip.StandingOn(1134, 351);

        public override string? Title => Desk.Words.Text(TextIds.Title);
        public override Way Way => Way.Fade;
        public override bool HasBack => false;

        private readonly int? _number;

        public ColumnsPage() { }

        /// <summary>The glowing button of Home leads here, before a hard fight: Auto equip is the main button, and then Finish, behind which the fight lies.</summary>
        public ColumnsPage(int beforeTheFight) => _number = beforeTheFight;

        private int Number => _number ?? (With is int number ? number : 1);

        /// <summary>Auto equip is what he came for, and it is not done yet.</summary>
        private bool Leads => _number != null && _better != false;
        private UnitInfo?[] Team => UnitsPage.TeamOf(Desk, Number);

        public override async Task LoadAsync()
        {
            var asked = ++_asked;
            // Something may have come off or in since. Until the server has answered, Auto equip is a button like any other.
            _better = null;
            Show();
            var team = Team.Where(u => u != null).Select(u => u!.Id).ToArray();
            // Also whoever lost something to the team.
            var units = team.Concat(_before.Keys.Select(b => b.Unit)).Distinct().Where(u => Desk.Player.Unit(u) != null).ToArray();
            var worn = units.Select(u => Desk.Server.Service<IEquipmentService>().GetUnitEquipment(new GetUnitEquipmentRequest { UnitId = u }).ResponseAsync).ToArray();
            var stats = team.Select(u => Desk.Server.Service<IGrowthService>().GetGrowth(new GetGrowthRequest { UnitId = u }).ResponseAsync).ToArray();
            try { await Task.WhenAll(worn.Cast<Task>().Concat(stats)); }
            catch (RpcException)
            {
                if (asked != _asked) throw;
                _power.Forget();
                Show();
                throw; // the desk tells it
            }
            if (asked != _asked) return;
            for (var i = 0; i < team.Length; i++)
            {
                _stats[team[i]] = stats[i].Result.Stats;
                for (var slot = 0; slot < worn[i].Result.Unit.Slots.Length; slot++) Remember(team[i], slot, worn[i].Result.Unit.Slots[slot].Item?.Item.Id ?? 0);
            }
            foreach (var look in worn) Know(look.Result.Unit);
            // The first step is one from here. When there is none, nothing changes, so there is no second one either.
            _power.Set(team, TeamPower.Of(Desk.Config, stats.Select(s => s.Result.Stats), worn.Take(team.Length).Select(w => w.Result.Unit)));
            _better = worn.Take(team.Length).Any(w => Enumerable.Range(0, Math.Min(Slots, w.Result.Unit.Slots.Length)).Any(slot => Best(w.Result, slot) != null));
            Show();
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var team = Team;
            foreach (var e in Strip.Ground(Desk, team, _life)) yield return e;
            // One dark ground for all four columns, down to the tabs and from where they begin: no landscape and no foot of the stage looks out between them.
            yield return Make.Part("Under", "art", "bottom", 0, 1226, 1080, 823, e => e.Art = "columns_ground");
            for (var i = 0; i < team.Length; i++)
            {
                var x = 11 + 267 * i;
                if (Desk.Player.Loaded) yield return Strip.Member(Desk, "Member/" + i, team, null, _life);
                if (!(team[i] is { } unit))
                {
                    if (Desk.Player.Loaded) yield return Make.Part("Free/" + i, "panel", "bottom", x, 1234, 257, 632);
                    continue;
                }
                yield return Make.Part("Column/" + i, "panel", "bottom", x, 1234, 257, 632);
                _worn.TryGetValue(unit.Id, out var worn);
                _stats.TryGetValue(unit.Id, out var stats);
                var rows = new[]
                {
                    (Units.TextIds.Hp, stats?.Hp, UnitPage.Sum(worn, n => n.Hp)), (Units.TextIds.Atk, stats?.Atk, UnitPage.Sum(worn, n => n.Atk)), (Units.TextIds.Def, stats?.Def, UnitPage.Sum(worn, n => n.Def)),
                };
                for (var row = 0; row < rows.Length; row++)
                {
                    var ((name, value, more), y) = (rows[row], 1254 + 52 * row);
                    var id = "Value/" + i + "/" + row;
                    yield return Make.Text(id + "/Name", "bottom", x + 18, y, 60, 46, words.Text(name), UnitPage.ValueRoles[row]);
                    yield return Make.Text(id, "bottom", x + 70, y, 100, 46, value is { } v ? Written.Number(v) : null, "number", "right");
                    yield return Make.Text(id + "/Worn", "bottom", x + 174, y, 74, 46, more > 0 ? "+" + Written.Number(more) : null, "gain");
                }
                for (var slot = 0; slot < Slots; slot++)
                {
                    var at = Make.Part("Slot/" + i + "/" + slot, "item-card", "bottom", x + 9, 1425 + 144 * slot, 239, 139);
                    at.Means = unit.Id + " free"; // whose column it is, and below which item he wears there
                    if (worn == null) at.State = State.Loading;
                    else if (slot >= worn.Slots.Length) continue;
                    else if (worn.Slots[slot].Item is { } item)
                    {
                        var card = ItemCards.Small(Desk, item.Item);
                        (at.Means, at.Art, at.Icon, at.Tint, at.Text, at.Count, at.On) = (unit.Id + " " + card.Means, card.Art, card.Icon, card.Tint, Things.Name(words, item.Item.Item), card.Count, card.On);
                    }
                    else
                    {
                        var free = worn.Slots[slot];
                        (at.Part, at.Icon, at.Tint) = ("icon-button", UnitPage.ItemIcon(free.Type), "tab"); // quiet, so that it does not look like one that is worn
                        at.Text = words.Text(TextIds.UpTo, ("stars", free.Stars));
                        if (SlotStars.Lock(Desk, unit, free, slot) is { } shut)
                        {
                            // What opens it needs two lines, and a button has one.
                            (at.Part, at.Icon, at.Text) = ("second-button", null, null);
                            yield return at;
                            yield return Make.Part(at.Id + "/Lock", "art", "bottom", x + 107, 1435 + 144 * slot, 44, 44, e => e.Art = "icon_lock");
                            yield return Make.Text(at.Id + "/Opens", "bottom", x + 19, 1478 + 144 * slot, 219, 80, shut.Short, "small", "center", true);
                            continue;
                        }
                    }
                    yield return at;
                }
            }
            // Over the weapons of the four.
            yield return TeamPower.Name(Desk, Number);
            foreach (var e in _power.Parts(Desk, team)) yield return e;
            yield return Make.Part("Auto", Leads ? "main-button" : "second-button", "bottom", 16, 1894, 300, 118, e =>
            {
                (e.Text, e.State) = (words.Text(TextIds.Auto), _work != null ? State.Loading : State.Normal);
                if (_work == null && _better == false) e.Tint = "off"; // a tap says why
            });
            yield return Make.Part("Finish", Leads ? "second-button" : "main-button", "bottom", 349, 1880, 382, 132, e => (e.Text, e.State) = (words.Text(TextIds.Finish), _work?.Leaves == true ? State.Loading : State.Normal));
            yield return Make.Part("Reset", "main-button", "bottom", 764, 1894, 300, 118, e =>
            {
                (e.Text, e.State) = (words.Text(TextIds.Reset), _work?.Resets == true ? State.Loading : State.Normal);
                if (!Changed().Any()) e.Tint = "off";
            });
        }

        public override void Tick(float milliseconds)
        {
            if (!_life.Tick(milliseconds)) return;
            foreach (var e in Strip.Living(Desk, _life, "Member/", Team, null)) Change(e);
        }

        public override void Tapped(string id)
        {
            var step = id.Split('/');
            if (step[0] == "Finish")
            {
                Desk.Back();
                return;
            }
            if (_work != null) return;
            switch (step[0])
            {
                case "Power":
                    TeamPower.Tapped(Desk, id);
                    break;
                case "Member":
                    if (Team[int.Parse(step[1])] is { } who) Desk.Go(new UnitPage(who.Id, Team.Where(u => u != null).Select(u => u!.Id).ToArray()));
                    break;
                case "Slot":
                    if (Team[int.Parse(step[1])] is { } unit) Slot(unit, int.Parse(step[2]));
                    break;
                case "Auto":
                    if (_better == false) Say(TextIds.Auto, TextIds.AutoSame);
                    else if (Desk.Player.Loaded && !Desk.Busy) Auto();
                    break;
                case "Reset":
                    if (!Changed().Any()) Say(TextIds.Reset, TextIds.ResetNone);
                    else Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.Reset), Desk.Words.Text(TextIds.ResetAsk), Desk.Words.Text(Units.TextIds.Shut), Desk.Words.Text(Units.TextIds.Yes), Reset));
                    break;
            }
        }

        /// <summary>To the items for it. As long as none in the game fits, it says what opens it, and leads there.</summary>
        private void Slot(UnitInfo unit, int slot)
        {
            if (!_worn.TryGetValue(unit.Id, out var worn) || slot >= worn.Slots.Length || !(SlotStars.Lock(Desk, unit, worn.Slots[slot], slot) is { } shut))
            {
                Desk.Go(new WearPage(unit.Id, slot, Took));
                return;
            }
            var (words, breaks) = (Desk.Words, MenuPlaces.FindThere(UnitPlaces.Break));
            var leads = breaks != null && Desk.WhyNot(breaks) == null;
            Desk.Open(new MessagePopUp(words.Text(Menu.TextIds.LockedTitle), shut.Long, words.Text(Units.TextIds.Shut), leads ? words.Text(Units.TextIds.Break) : null, leads ? () => Desk.Go(new BreakPage(unit.Id)) : (Action?)null));
        }

        /// <summary>Why there is nothing to do.</summary>
        private void Say(string title, string why) => Desk.Open(new MessagePopUp(Desk.Words.Text(title), Desk.Words.Text(why), Desk.Words.Text(Units.TextIds.Shut)));

        /// <summary>
        /// Reset is not left half done, and Auto equip not while a step of it is with the server: until its answer nothing that the player changes
        /// on the next page would be sent.
        /// </summary>
        public override bool MayLeave()
        {
            if (_work == null || !_work.Resets && !Desk.Busy) return true;
            _work.Leaves = true;
            Show();
            return false;
        }

        /// <summary>What runs ends here, whatever it was about to ask. The same page may come back after another scene, and holds nobody then.</summary>
        public override void Left() => _work = null;

        private void Remember(long unit, int slot, long item)
        {
            if (!_before.ContainsKey((unit, slot))) _before.Add((unit, slot), item);
        }

        private void Know(UnitSlotsLook unit)
        {
            _worn[unit.UnitId] = unit;
            for (var slot = 0; slot < unit.Slots.Length; slot++) _is[(unit.UnitId, slot)] = unit.Slots[slot].Item?.Item.Id ?? 0;
        }

        /// <summary>A unit that is not in this team may lose something to it. Reset gives that back too.</summary>
        private void Took(long unit, int slot, long item)
        {
            Remember(unit, slot, item);
            _is[(unit, slot)] = 0;
        }

        /// <summary>Slots in which something else is worn now.</summary>
        private IEnumerable<KeyValuePair<(long Unit, int Slot), long>> Changed() => _before.Where(b => Worn(b.Key) != b.Value);

        private long Worn((long, int) at) => _is.TryGetValue(at, out var item) ? item : 0;

        /// <summary>Several steps after each other, as long as the page is shown. What fails is told, and nothing is sent after it.</summary>
        private async Task WorkAsync(Work work, Func<Work, Task> steps)
        {
            if (_work != null) return;
            _work = work;
            Show();
            Exception? fault = null;
            try { await steps(work); }
            catch (Exception e) { fault = e; }
            if (_work != work || work.Waits) return;
            _work = null;
            Show();
            if (!Stands) return; // he has gone on, and it ends here
            // A question that got no answer or a refusal: the load below asks again, and says why if there is still none.
            if (fault != null && !(fault is RpcException)) Desk.Trouble(fault);
            if (work.Told) return;
            if (!work.Leaves || !Desk.GoOn()) Desk.Load(this);
        }

        /// <summary>Asked after each answer: nothing of it runs behind another page, and after another scene it is over.</summary>
        private bool GoesOn(Work work) => _work == work && Stands;

        private void Auto() => _ = WorkAsync(new Work(false, false), AutoAsync);

        /// <summary>The line may drop between two steps: what was put on stays on, and he reads that, instead of a button that comes back without a word.</summary>
        private async Task AutoAsync(Work work)
        {
            try { await PutOnAsync(work); }
            catch (RpcException e) when (GoesOn(work) && !work.Leaves && ServerFaults.Of(e) == ServerFault.NoAnswer)
            {
                work.Told = true;
                Desk.Open(new MessagePopUp(Desk.Words.Text(Menu.TextIds.OfflineTitle), Desk.Words.Text(TextIds.AutoStopped), Desk.Words.Text(Units.TextIds.Shut), Desk.Words.Text(Menu.TextIds.Retry), Auto, () => Desk.Load(this)));
            }
        }

        /// <summary>
        /// Each unit gets the best that is free and that the server lets it wear, from its first slot on. Nothing is taken from another unit, and what
        /// is worn stays when it is as good.
        /// </summary>
        private async Task PutOnAsync(Work work)
        {
            foreach (var unit in Team)
            {
                if (unit == null) continue;
                for (var slot = 0; slot < Slots; slot++)
                {
                    // What is free, and what goes with what else is worn, is another thing after each step.
                    var now = await Desk.Server.Service<IEquipmentService>().GetUnitEquipment(new GetUnitEquipmentRequest { UnitId = unit.Id });
                    if (!GoesOn(work)) return;
                    if (slot >= now.Unit.Slots.Length) break;
                    if (!(Best(now, slot) is { } best)) continue;
                    if (await PutAsync(unit.Id, slot, best.Item.Id, false, work) is { } why)
                    {
                        if (why != Stopped) Desk.Say(why);
                        return;
                    }
                    if (work.Leaves) return;
                }
            }
        }

        /// <summary>What Auto equip puts there. Null: nothing, what is worn is as good.</summary>
        private static ItemLook? Best(GetUnitEquipmentReply now, int slot)
        {
            var best = now.Choices.Where(c => c.Slots[slot] == null).Select(c => c.Item).OrderByDescending(Worth).ThenBy(i => i.Item.Id).FirstOrDefault();
            return best == null || now.Unit.Slots[slot].Item is { } has && Worth(has).CompareTo(Worth(best)) >= 0 ? null : best;
        }

        private static (int, int, int) Worth(ItemLook item) => (item.Stars, item.Item.Level, item.Item.Breaks);

        private void Reset()
        {
            var leaves = _work?.Leaves == true; // it waited for Retry
            _work = null;
            _ = WorkAsync(new Work(true, leaves), ResetAsync);
        }

        /// <summary>To its end: whoever wants to leave waits for it, and without the net it waits for Retry and then goes on.</summary>
        private async Task ResetAsync(Work work)
        {
            try { await PutBackAsync(work); }
            catch (RpcException e) when (GoesOn(work) && ServerFaults.Of(e) == ServerFault.NoAnswer)
            {
                work.Waits = true;
                var words = Desk.Words;
                Desk.Open(new MessagePopUp(words.Text(Menu.TextIds.OfflineTitle), words.Text(Menu.TextIds.OfflineBody), null, words.Text(Menu.TextIds.Retry), Reset));
            }
            catch when (GoesOn(work))
            {
                work.Leaves = false; // whatever it was, he stays and reads it. WorkAsync says why
                throw;
            }
        }

        /// <summary>
        /// The old item goes straight into its slot, and what was there comes off with it: so nobody ever stands there without anything, wherever
        /// it stops. Only a slot that was empty is emptied. One item that does not go is told at the end, the others come back.
        /// </summary>
        private async Task PutBackAsync(Work work)
        {
            string? why = null;
            foreach (var (at, item) in Changed().Select(c => (c.Key, c.Value)).OrderBy(c => c.Value == 0).ToArray())
            {
                // Something that went back before may have brought this one along.
                if (Worn(at) == item) continue;
                // From one of these slots to another. Whoever else wears it by now keeps it.
                var ours = item != 0 && _is.Any(i => i.Value == item && _before.ContainsKey(i.Key));
                string? no;
                try { no = await PutAsync(at.Unit, at.Slot, item, ours, work); }
                catch (RpcException e) when (GoesOn(work) && ServerFaults.Of(e) == ServerFault.Refused)
                {
                    no = ServerFaults.CodeOf(e); // it is not there any more
                }
                if (no == Stopped)
                {
                    // Something of it is not back, and he was told why: he stays and sees it. Only when nobody can say any more what became of a step it lets him go.
                    if (GoesOn(work) && !work.Lost) work.Leaves = false;
                    return;
                }
                if (no != EquipmentErrorCodes.AlreadyThere && no != EquipmentErrorCodes.SlotEmpty) why ??= no; // done already: a step that was on its way when the scene ended may have come through
            }
            if (why == null || !GoesOn(work)) return;
            work.Leaves = false;
            Desk.Say(why);
        }

        /// <summary>One tap on Auto equip or Reset, until its last step.</summary>
        private sealed class Work
        {
            public Work(bool resets, bool leaves) => (Resets, Leaves) = (resets, leaves);

            public bool Resets { get; }

            /// <summary>The player wants to go, and it goes when this is through.</summary>
            public bool Leaves { get; set; }

            /// <summary>It ended, and the player knows why already: nothing is asked behind that message.</summary>
            public bool Told { get; set; }

            /// <summary>Nobody can say any more what became of a step.</summary>
            public bool Lost { get; set; }

            /// <summary>Without the net: its message stands there, and Retry goes on.</summary>
            public bool Waits { get; set; }
        }

        /// <summary>It did not happen, and the player knows why already.</summary>
        private const string Stopped = "";

        /// <summary>One step. Null: it is done. Else why not, in a code that nobody told yet, or Stopped.</summary>
        private async Task<string?> PutAsync(long unit, int slot, long item, bool take, Work work)
        {
            var request = Wearing.Request(unit, slot, item, take);
            var preview = await Desk.Server.Service<IEquipmentService>().GetEquipPreview(request);
            if (!GoesOn(work)) return Stopped;
            if (preview.Refused is { } code) return code;
            var done = await Wearing.SendAsync(Desk, request, preview.Seen, step =>
            {
                Know(step.Unit);
                if (step.TakenFrom != null) Know(step.TakenFrom);
                Show();
            }, () => work.Lost = true);
            return done ? null : Stopped;
        }
    }
}
