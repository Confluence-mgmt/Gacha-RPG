using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Tier = Game.Config.Tier;
using Game.Contracts;
using Game.Menu;

namespace Game.Units
{
    /// <summary>Limit breaks with stones or duplicates, and Luck from duplicates. A duplicate that no break can use any more becomes tokens.</summary>
    public sealed class BreakPage : UnitGrowPage
    {
        private const int Places = 5;
        private const string Stones = "stone", Copies = "copy";
        private SlotLook[] _slots = Array.Empty<SlotLook>();

        public BreakPage(long unit) : base(unit) { }

        public override string? Title => Desk.Words.Text(TextIds.Break);
        protected override string Does => Desk.Words.Text(Tokens ? TextIds.ToTokens : TextIds.BreakDo);
        protected override string NoStep => Room == 0 ? Refusals.Short(Desk, GrowthErrorCodes.MaxBreaks) : Desk.Words.Text(TextIds.ChooseMaterial);
        protected override string NoStepWhy => Room == 0 ? Refusals.Long(Desk, GrowthErrorCodes.MaxBreaks) : Desk.Words.Text(WhyNotFilled() ?? TextIds.MaterialFirst);

        /// <summary>The unit has all that it can ever have.</summary>
        private bool Tokens => Now?.TokensForDuplicate > 0;

        /// <summary>So many go in at once now, as the server says: five as in the reference, or as many breaks as are left. 0: there is nothing to do.</summary>
        private int Room => Now?.MostAtOnce ?? 0;

        /// <summary>The numbers of the duplicates that are chosen, in this order. None: stones, or nothing.</summary>
        private long[] Duplicates => Chosen.Keys.Select(k => long.TryParse(k, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : 0).Where(id => id != 0).ToArray();

        /// <summary>So many breaks with stones.</summary>
        private int StoneCount => Duplicates.Length > 0 ? 0 : (int)Chosen.Values.Sum();

        /// <summary>One of them went away meanwhile. Then nothing is chosen: neither a stone nor another copy takes its place by itself.</summary>
        private bool Gone => Duplicates.Any(id => Desk.Player.Unit(id) == null);
        protected override bool HasStep => base.HasStep && !Gone;

        protected override GrowSheet? Sheet()
        {
            if (!(Now is { } now)) return null;
            var (words, then, unit) = (Desk.Words, After, now.Unit);
            var sheet = Common(now);
            var full = unit.Breaks >= now.MaxBreaks;
            sheet.Lines = new[]
            {
                new GrowValue(words.Text(TextIds.Breaks), unit.Breaks, then?.Unit.Breaks, full, b => b + "/" + now.MaxBreaks, Written.Number),
                new GrowValue(words.Text(TextIds.BoostRoom), now.BoostRoom.Hp, then?.BoostRoom.Hp),
            };
            sheet.PlatesTitle = _slots.Length == 0 ? null : words.Text(TextIds.EquipLimit);
            // What the chosen breaks change, or the next one. When it changes nothing: which one does.
            var breaks = then?.Unit.Breaks ?? Math.Min(now.MaxBreaks, unit.Breaks + 1);
            sheet.Plates = _slots.Select((s, i) =>
            {
                string Say(int stars) => words.Text(TextIds.SlotOf, ("type", words.Text(TextIds.Slot + s.Type.ToString().ToLowerInvariant())), ("stars", stars));
                var stars = SlotStars.Of(Desk, unit, i, unit.Breaks) ?? s.Stars;
                var later = SlotStars.Of(Desk, unit, i, breaks) is { } more && more > stars ? (Breaks: breaks, Stars: more) : SlotStars.NextMore(Desk, unit, i);
                var isNow = later?.Breaks <= breaks;
                return (Say(stars), later == null ? null : isNow ? Say(later.Value.Stars) : words.Text(TextIds.SlotAt, ("stars", later.Value.Stars), ("breaks", later.Value.Breaks)), s.Type.ToString().ToLowerInvariant(), !isNow);
            }).ToArray();
            sheet.Steps = now.MaxBreaks;
            sheet.Full = now.MaxBreaks == 0 ? 1 : (float)unit.Breaks / now.MaxBreaks;
            sheet.FullThen = then == null || now.MaxBreaks == 0 ? sheet.Full : (float)then.Unit.Breaks / now.MaxBreaks;
            sheet.Next = full ? words.Text(TextIds.Max) : words.Text(TextIds.BreaksToGo, ("count", now.MaxBreaks - unit.Breaks));
            sheet.Places = Enumerable.Range(0, Places).Select(i =>
            {
                if (i >= Room) return new GrowPlace { Closed = true };
                if (i >= Chosen.Count || Gone) return new GrowPlace();
                return Duplicates is { Length: > 0 } copies ? new GrowPlace { Card = UnitCards.Small(Desk, Desk.Player.Unit(copies[i])!) } : PlaceOf(Chosen.Keys.ElementAt(i), "x " + StoneCount);
            }).ToArray();
            if (Room < Places) sheet.PlacesLine = Room == 0 ? NoStepWhy : words.Text(TextIds.BreaksLeft, ("count", Room));
            sheet.CanFill = Room > 0;
            if (Duplicates.Length == 0 && now.Stone?.Needs.FirstOrDefault(n => n.Item == PlayerStore.Gold) is { } gold)
            {
                var price = (long)gold.Count * Math.Max(1, StoneCount);
                (sheet.Cost, sheet.CostShort) = (Written.Number(price), gold.Have < price);
            }
            return sheet;
        }

        /// <summary>Breaks were made elsewhere meanwhile, and fewer are left than were chosen: he chooses anew.</summary>
        protected override void Arrived()
        {
            if (Chosen.Values.Sum() > Room) Set(new Dictionary<string, long>());
        }

        protected override async Task MoreAsync()
        {
            if (Gone) Set(new Dictionary<string, long>());
            // Without it the page only does not say what the unit could wear then. Asked again each time: a break changes it.
            _slots = (await Desk.Server.Service<IEquipmentService>().GetUnitEquipment(new GetUnitEquipmentRequest { UnitId = UnitId })).Unit.Slots;
        }

        protected override async Task<GrowthPreview> PreviewAsync(IGrowthService server) => await server.GetLimitBreakPreview(Request(""));

        protected override void Choose(int place)
        {
            if (Room > 0) Desk.Go(new MaterialPage(Title!, Desk.Words.Text(TextIds.NoMaterial), Usable(), Room, Room, Chosen, Set));
        }

        protected override void Fill()
        {
            if (Room == 0) return;
            var things = ByItself().ToArray();
            if (things.Length == 0)
            {
                Desk.Open(new MessagePopUp(Title!, Desk.Words.Text(WhyNotFilled() ?? TextIds.NoMaterial), Desk.Words.Text(TextIds.Shut)));
                return;
            }
            // Stones first: they cost nobody. As many as the gold is enough for, but one at least, so that the page can say what is missing.
            if (!things[0].Single)
            {
                var gold = Now!.Stone?.Needs.FirstOrDefault(n => n.Item == PlayerStore.Gold && n.Count > 0);
                var payable = gold == null ? Room : Math.Max(1, gold.Have / gold.Count);
                Set(new Dictionary<string, long> { [things[0].Id] = Math.Min(Room, Math.Min(things[0].Have, payable)) });
            }
            // Then copies that never grew. One that has levels or breaks is never one of several: it stands there alone, and the question before it goes names it.
            else
            {
                var fresh = things.Where(t => Desk.Player.Unit(long.Parse(t.Id, CultureInfo.InvariantCulture)) is { } copy && IsFresh(copy)).Take(Room).ToArray();
                Set((fresh.Length > 0 ? fresh : things.Take(1)).ToDictionary(t => t.Id, _ => 1L));
            }
            Again();
        }

        /// <summary>What "Use what I have" may lay down. Never a copy that is awakened or was boosted: that one he chooses himself.</summary>
        private IEnumerable<Material> ByItself() => Usable().Where(t => t.Why == null && t.Have > 0 && !(t.Single && Desk.Player.Unit(long.Parse(t.Id, CultureInfo.InvariantCulture)) is { } copy && IsTrained(copy)));

        private static bool IsTrained(UnitInfo unit) => unit.Tier >= (int)Tier.Awakened || unit.BoostHp > 0 || unit.BoostAtk > 0 || unit.BoostDef > 0;

        /// <summary>Why "Use what I have" finds nothing, as a text id. Null: it does.</summary>
        private string? WhyNotFilled() => Material.WhyNone(Usable()) ?? (ByItself().Any() ? null : TextIds.OnlyTrained);

        /// <summary>As it came out of the summon: no level, break, boost or step of its rank is lost with it.</summary>
        private bool IsFresh(UnitInfo unit) => unit is { Level: 1, Xp: 0, Breaks: 0, BoostHp: 0, BoostAtk: 0, BoostDef: 0 } && unit.Tier < (int)Tier.Awakened && !(UnitCards.Row(Desk, unit.Unit) is { } row && unit.Tier > row.Stars - 3);

        /// <summary>The stones, then the duplicates, the least grown first. One that is locked, worn or in a team is there but says so.</summary>
        private IEnumerable<Material> Usable()
        {
            foreach (var n in Now!.Stone?.Needs.Where(n => n.Item != PlayerStore.Gold) ?? Array.Empty<NeedInfo>()) yield return Material.Kind(Desk, n.Item, n.Have, Stones);
            var teams = UnitCards.Teams(Desk);
            foreach (var copy in UnitCards.Strongest(Desk.Player.Units.Where(u => u.Unit == Now.Unit.Unit && u.Id != UnitId)).Reverse())
            {
                var why = copy.Locked ? BoxErrorCodes.UnitLocked : teams.ContainsKey(copy.Id) ? BoxErrorCodes.UnitInTeam : Desk.Player.Items.Any(i => i.WornBy == copy.Id) ? BoxErrorCodes.UnitEquipped : null;
                yield return new Material(copy.Id.ToString(CultureInfo.InvariantCulture), UnitCards.Name(Desk, copy), () => UnitCards.Small(Desk, copy), 1, Copies, true, why == null ? null : Refusals.Long(Desk, why));
            }
        }

        protected override bool IsGreat => true;

        /// <summary>The same number of stones, as far as they and the breaks go.</summary>
        protected override IEnumerable<KeyValuePair<string, long>> Once(Dictionary<string, long> used) => Room == 0 ? base.Once(used)
            : Usable().Where(t => !t.Single && t.Have > 0 && used.ContainsKey(t.Id)).Select(t => new KeyValuePair<string, long>(t.Id, Math.Min(used[t.Id], Math.Min(Room, t.Have))));

        protected override void Do()
        {
            var request = Request(Preview!.Seen);
            var before = Now!.Unit.Breaks;
            void Go() => Send(request, (s, r) => s.Service<IGrowthService>().LimitBreak(r), Tokens ? TextIds.Changed : TextIds.Broken, r => r.Now.Unit.Breaks - before);
            var used = Used(Preview.After);
            if (used.Length == 0)
            {
                Go();
                return;
            }
            // Only here the player sees what goes with them.
            var (copy, most, lost) = (used[0].Unit, used.Max(u => u.Unit.Level), used.Sum(u => u.LostLuck));
            var text = used.Length == 1
                ? Desk.Words.Text(TextIds.UseCopy, ("name", UnitCards.Name(Desk, copy)), ("level", copy.Level), ("breaks", copy.Breaks))
                : Desk.Words.Text(TextIds.UseCopies, ("count", used.Length), ("name", UnitCards.Name(Desk, copy)), ("level", most), ("breaks", used.Sum(u => u.Unit.Breaks)));
            var awakened = used.Count(u => u.Unit.Tier >= (int)Tier.Awakened);
            if (awakened > 0) text += "\n" + Desk.Words.Text(TextIds.CopyAwakened, ("count", awakened));
            var boosts = new[] { (TextIds.Hp, used.Sum(u => u.Unit.BoostHp)), (TextIds.Atk, used.Sum(u => u.Unit.BoostAtk)), (TextIds.Def, used.Sum(u => u.Unit.BoostDef)) }.Where(b => b.Item2 > 0).Select(b => Desk.Words.Text(b.Item1) + " " + Written.Number(b.Item2)).ToArray();
            if (boosts.Length > 0) text += "\n" + Desk.Words.Text(TextIds.CopyBoosts, ("boosts", string.Join(", ", boosts)));
            if (Tokens) text += "\n" + Desk.Words.Text(TextIds.CopyTokens, ("count", Now.TokensForDuplicate * used.Length));
            else text += "\n" + Desk.Words.Text(lost > 0 ? TextIds.CopyLuckLost : TextIds.CopyLuck, ("kept", used.Sum(u => u.KeptLuck)), ("lost", lost));
            Desk.Open(new MessagePopUp(Does, text, Desk.Words.Text(TextIds.Shut), Desk.Words.Text(TextIds.Yes), Go));
        }

        private LimitBreakRequest Request(string seen)
        {
            var id = Guid.NewGuid();
            return Duplicates is { Length: > 0 } copies
                ? new LimitBreakRequest { RequestId = id, UnitId = UnitId, Seen = seen, With = Tokens ? BreakWith.DuplicateForTokens : BreakWith.Duplicate, Duplicates = copies }
                : new LimitBreakRequest { RequestId = id, UnitId = UnitId, Seen = seen, With = BreakWith.Stone, Stones = StoneCount };
        }
    }
}
