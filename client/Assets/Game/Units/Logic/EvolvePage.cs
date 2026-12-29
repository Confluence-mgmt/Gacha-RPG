using System;
using System.Linq;
using System.Threading.Tasks;
using Game.Config;
using Game.Contracts;
using Game.Menu;

namespace Game.Units
{
    /// <summary>One star more, awakening, ascension: the same page, the server says which of them comes next and what it costs.</summary>
    public sealed class EvolvePage : UnitGrowPage
    {
        private int _way;

        public EvolvePage(long unit) : base(unit) { }

        private TierStep? Next => Now?.NextTier;
        private PriceInfo Price => Next!.Ways[Math.Min(_way, Next.Ways.Length - 1)];

        public override string? Title => Desk.Words.Text(TextIds.Evolve);
        protected override string Does => Desk.Words.Text(Next == null ? TextIds.Evolve : TextIds.TierCall + Next.Call.ToString().ToLowerInvariant());
        protected override bool HasStep => Next != null;
        protected override string NoStep => Desk.Words.Text(TextIds.LastTier);
        protected override string NoStepWhy => Refusals.Long(Desk, GrowthErrorCodes.LastTier);

        protected override GrowSheet? Sheet()
        {
            if (!(Now is { } now)) return null;
            var (words, unit) = (Desk.Words, now.Unit);
            var sheet = Common(now);
            var need = Next?.Level ?? now.LevelCap;
            sheet.Lines = new[] { new GrowValue(words.Text(TextIds.LevelName), unit.Level, null, unit.Level >= need, l => l + "/" + need) };
            sheet.Full = need == 0 ? 1 : Math.Min(1f, (float)unit.Level / need);
            sheet.FullThen = sheet.Full;
            sheet.Next = unit.Level >= need ? null : words.Text(TextIds.LevelsToGo, ("count", need - unit.Level));
            sheet.PlatesTitle = words.Text(TextIds.Becomes);
            var tier = UnitCards.TierName(Desk, unit.Tier);
            sheet.Plates = new[] { (tier, Next == null ? null : (string?)UnitCards.TierName(Desk, unit.Tier + 1), "title") };
            sheet.PlacesTitle = words.Text(TextIds.Needed);
            if (Next == null) return sheet;
            if (Next.Call == Contracts.TierCall.Awaken)
            {
                sheet.Plates = sheet.Plates.Append((words.Name("arts"), words.Name("true_arts"), "support")).ToArray();
                if (UnitCards.Row(Desk, unit.Unit)?.SuperArts != null) sheet.Plates = sheet.Plates.Append((words.Name("true_arts"), words.Name("super_arts"), "support")).ToArray();
            }
            // Also while the level is missing: what it would be then.
            var after = Price.StatsAfter;
            GrowValue Would(int i, long then) => new GrowValue(sheet.Values[i].Name, sheet.Values[i].Now, then);
            sheet.Values = new[] { Would(0, after.Hp), Would(1, after.Atk), Would(2, after.Def), sheet.Values[3] };
            sheet.Places = Price.Needs.Where(n => n.Item != PlayerStore.Gold).Take(5).Select(n => PlaceOf(n.Item, Written.Number(n.Have) + "/" + Written.Number(n.Count), n.Missing > 0)).ToArray();
            if (Price.Needs.FirstOrDefault(n => n.Item == PlayerStore.Gold) is { } gold) (sheet.Cost, sheet.CostShort) = (Written.Number(gold.Count), gold.Missing > 0);
            if (Next.Ways.Length > 1) sheet.Tag = words.Text(TextIds.OtherWay, ("now", _way + 1), ("of", Next.Ways.Length));
            return sheet;
        }

        protected override void TagTapped()
        {
            if (Next == null) return;
            _way = (_way + 1) % Next.Ways.Length;
            Again();
            Show();
        }

        /// <summary>What it is and how much of it is there.</summary>
        protected override void Choose(int place)
        {
            var need = Price.Needs.Where(n => n.Item != PlayerStore.Gold).ElementAt(place);
            Desk.Open(new MessagePopUp(Things.Name(Desk.Words, need.Item), Desk.Words.Text(TextIds.HaveOf, ("have", Written.Number(need.Have)), ("need", Written.Number(need.Count))), Desk.Words.Text(TextIds.Shut)));
        }

        protected override async Task<GrowthPreview> PreviewAsync(IGrowthService server)
        {
            _way = Math.Min(_way, Next!.Ways.Length - 1);
            return Next.Call switch
            {
                Contracts.TierCall.Evolve => await server.GetEvolvePreview(new EvolveRequest { RequestId = Guid.NewGuid(), UnitId = UnitId, Way = _way }),
                Contracts.TierCall.Awaken => await server.GetAwakenPreview(new AwakenRequest { RequestId = Guid.NewGuid(), UnitId = UnitId, Way = _way }),
                _ => await server.GetAscendPreview(new AscendRequest { RequestId = Guid.NewGuid(), UnitId = UnitId, Way = _way }),
            };
        }

        protected override void Do()
        {
            var (seen, way, id, call) = (Preview!.Seen, _way, Guid.NewGuid(), Next!.Call);
            var used = string.Join(", ", Price.Needs.Select(n => Refusals.Amount(Desk, n.Item, n.Count)));
            // Much that took long to find goes at once.
            Desk.Open(new MessagePopUp(Does, Desk.Words.Text(TextIds.UsesUp, ("things", used)), Desk.Words.Text(TextIds.Shut), Desk.Words.Text(TextIds.Yes), () =>
            {
                switch (call)
                {
                    case Contracts.TierCall.Evolve:
                        Send(new EvolveRequest { RequestId = id, UnitId = UnitId, Way = way, Seen = seen }, (s, r) => s.Service<IGrowthService>().Evolve(r), TextIds.Evolved, _ => 3);
                        break;
                    case Contracts.TierCall.Awaken:
                        Send(new AwakenRequest { RequestId = id, UnitId = UnitId, Way = way, Seen = seen }, (s, r) => s.Service<IGrowthService>().Awaken(r), TextIds.Awakened, _ => 3);
                        break;
                    default:
                        Send(new AscendRequest { RequestId = id, UnitId = UnitId, Way = way, Seen = seen }, (s, r) => s.Service<IGrowthService>().Ascend(r), TextIds.Ascended, _ => 3);
                        break;
                }
            }));
        }
    }
}
