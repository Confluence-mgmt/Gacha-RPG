using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;

namespace Game.Units
{
    /// <summary>Limit breaks with stones or duplicates, and Luck from duplicates. A duplicate that no break can use any more becomes tokens.</summary>
    public sealed class BreakPage : UnitGrowPage
    {
        /// <summary>
        /// So many places can be filled at once. The reference takes five, and the page has room for them; the server makes one break in a call
        /// so far. T-087 makes it more: then this number, and Request, which sends only the first.
        /// </summary>
        public const int AtOnce = 1;

        private const int Places = 5;
        private const string Stones = "stone", Copies = "copy";
        private SlotLook[] _slots = Array.Empty<SlotLook>();

        public BreakPage(long unit) : base(unit) { }

        public override string? Title => Desk.Words.Text(TextIds.Break);
        protected override string Does => Desk.Words.Text(Tokens ? TextIds.ToTokens : TextIds.BreakDo);
        protected override string NoStep => Now!.Stone == null && Now.TokensForDuplicate == 0 ? Refusals.Short(Desk, GrowthErrorCodes.MaxBreaks) : Desk.Words.Text(TextIds.ChooseMaterial);
        protected override string NoStepWhy => Now!.Stone == null && Now.TokensForDuplicate == 0 ? Refusals.Long(Desk, GrowthErrorCodes.MaxBreaks) : Desk.Words.Text(Material.WhyNone(Usable()) ?? TextIds.MaterialFirst);

        /// <summary>The unit has all that it can ever have.</summary>
        private bool Tokens => Now?.TokensForDuplicate > 0;

        /// <summary>The number of the duplicate that is chosen. 0: a stone, or nothing.</summary>
        private long Copy => Chosen.Count > 0 && long.TryParse(Chosen.First().Key, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : 0;

        /// <summary>That duplicate went away meanwhile. Then nothing is chosen: a stone never takes its place by itself.</summary>
        private bool Gone => Copy != 0 && Desk.Player.Unit(Copy) == null;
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
            sheet.Plates = _slots.Select(s =>
            {
                string Say(int stars) => words.Text(TextIds.SlotOf, ("type", words.Text(TextIds.Slot + s.Type.ToString().ToLowerInvariant())), ("stars", stars));
                return (Say(s.Stars), s.StarsAtMost > s.Stars ? Say(s.StarsAtMost) : null, s.Type.ToString().ToLowerInvariant());
            }).ToArray();
            sheet.Steps = now.MaxBreaks;
            sheet.Full = now.MaxBreaks == 0 ? 1 : (float)unit.Breaks / now.MaxBreaks;
            sheet.FullThen = then == null || now.MaxBreaks == 0 ? sheet.Full : (float)then.Unit.Breaks / now.MaxBreaks;
            sheet.Next = full ? words.Text(TextIds.Max) : words.Text(TextIds.BreaksToGo, ("count", now.MaxBreaks - unit.Breaks));
            sheet.Places = Enumerable.Range(0, Places).Select(i =>
            {
                if (i >= AtOnce) return new GrowPlace { Closed = true };
                if (i >= Chosen.Count || Gone) return new GrowPlace();
                return Copy != 0 && Desk.Player.Unit(Copy) is { } copy ? new GrowPlace { Card = UnitCards.Small(Desk, copy) } : PlaceOf(Chosen.First().Key, "x 1");
            }).ToArray();
            sheet.PlacesLine = words.Text(TextIds.OneAtOnce);
            sheet.CanFill = true;
            if (Copy == 0 && now.Stone?.Needs.FirstOrDefault(n => n.Item == PlayerStore.Gold) is { } gold) (sheet.Cost, sheet.CostShort) = (Written.Number(gold.Count), gold.Missing > 0);
            return sheet;
        }

        protected override async Task MoreAsync()
        {
            if (Gone) Set(new Dictionary<string, long>());
            // Without it the page only does not say what the unit could wear then.
            if (_slots.Length == 0) _slots = (await Desk.Server.Service<IEquipmentService>().GetUnitEquipment(new GetUnitEquipmentRequest { UnitId = UnitId })).Unit.Slots;
        }

        protected override async Task<GrowthPreview> PreviewAsync(IGrowthService server) => await server.GetLimitBreakPreview(Request(""));

        protected override void Choose(int place)
        {
            if (Now != null) Desk.Go(new MaterialPage(Title!, Desk.Words.Text(TextIds.NoMaterial), Usable(), AtOnce, AtOnce, Chosen, Set));
        }

        protected override void Fill()
        {
            // A stone first: it costs nobody.
            if (Now == null) return;
            var thing = Usable().Where(t => t.Why == null && t.Have > 0).FirstOrDefault();
            if (thing == null)
            {
                Desk.Open(new MessagePopUp(Title!, Desk.Words.Text(Material.WhyNone(Usable()) ?? TextIds.NoMaterial), Desk.Words.Text(TextIds.Shut)));
                return;
            }
            Set(new Dictionary<string, long> { [thing.Id] = 1 });
            Again();
        }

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

        protected override void Do()
        {
            var request = Request(Preview!.Seen);
            void Go() => Send(request, (s, r) => s.Service<IGrowthService>().LimitBreak(r), Tokens ? TextIds.Changed : TextIds.Broken, _ => 1);
            if (!(Preview.After?.Duplicate is { } used))
            {
                Go();
                return;
            }
            // Only here the player sees what goes with it.
            var copy = used.Unit;
            var text = Desk.Words.Text(TextIds.UseCopy, ("name", UnitCards.Name(Desk, copy)), ("level", copy.Level), ("breaks", copy.Breaks));
            if (Tokens) text += "\n" + Desk.Words.Text(TextIds.CopyTokens, ("count", Now!.TokensForDuplicate));
            else text += "\n" + Desk.Words.Text(used.LostLuck > 0 ? TextIds.CopyLuckLost : TextIds.CopyLuck, ("kept", used.KeptLuck), ("lost", used.LostLuck));
            Desk.Open(new MessagePopUp(Does, text, Desk.Words.Text(TextIds.Shut), Desk.Words.Text(TextIds.Yes), Go));
        }

        private LimitBreakRequest Request(string seen)
        {
            var id = Guid.NewGuid();
            return Copy != 0
                ? new LimitBreakRequest { RequestId = id, UnitId = UnitId, Seen = seen, With = Tokens ? BreakWith.DuplicateForTokens : BreakWith.Duplicate, DuplicateId = Copy }
                : new LimitBreakRequest { RequestId = id, UnitId = UnitId, Seen = seen, With = BreakWith.Stone };
        }
    }
}
