using System;
using System.Collections.Generic;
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

        /// <summary>The price that whoever leads here wants in front. Null, or used already: the page chooses.</summary>
        private int? _first;
        private readonly Dictionary<string, string?> _sources = new Dictionary<string, string?>();

        /// <summary>For which step the way was chosen. Each one opens on the way that can be gone now.</summary>
        private Contracts.TierCall? _wayOf;

        /// <param name="way">With this price in front. Null: the page chooses.</param>
        public EvolvePage(long unit, int? way = null) : base(unit) => _first = way;

        private TierStep? Next => Now?.NextTier;
        private PriceInfo Price => Next!.Ways[WayNow];

        /// <summary>
        /// The one that he was led to, else one that can be paid now, else the first whose every material can be earned somewhere, else the first. It stays while the page is there: what is on the
        /// screen never becomes another price by itself.
        /// </summary>
        private int WayNow
        {
            get
            {
                var ways = Next!.Ways;
                if (_wayOf != Next.Call)
                {
                    _wayOf = Next.Call;
                    _way = _first ?? Array.FindIndex(ways, w => w.Needs.All(n => n.Missing == 0));
                    _first = null;
                    if (_way < 0) _way = Array.FindIndex(ways, w => w.Needs.All(n => n.Missing == 0 || n.Item == PlayerStore.Gold || !IsToCome(n.Item) && Sources.Of(Desk, n.Item).Count > 0));
                }
                return Math.Max(0, Math.Min(_way, ways.Length - 1));
            }
        }

        protected override bool IsGreat => true;
        public override string? Title => Desk.Words.Text(TextIds.Evolve);
        protected override string Does => Desk.Words.Text(Next == null ? TextIds.Evolve : TextIds.TierCall + Next.Call.ToString().ToLowerInvariant());
        protected override bool HasStep => Next != null;
        protected override string NoStep => Desk.Words.Text(TextIds.LastTier);

        /// <summary>The step is not open yet: the stage that opens it has a name.</summary>
        protected override string? Why => Preview?.Refused == ProgressErrorCodes.FeatureLocked && LockOf(Next!.Call) is { } words ? words : base.Why;
        protected override string NoStepWhy => Refusals.Long(Desk, GrowthErrorCodes.LastTier);

        /// <summary>Null: nothing better to say than the usual words.</summary>
        private string? LockOf(Contracts.TierCall call)
        {
            var what = call == Contracts.TierCall.Awaken ? Contracts.Unlock.Awakening : Contracts.Unlock.Ascension;
            if (!(Desk.Player.Progress.Unlocks.FirstOrDefault(u => u.What == what) is { Open: false } needs)) return null;
            // Every stage of a chapter: whoever has won its last one has won them all.
            var last = needs.Stage != null ? Desk.Config.Tables.StageTable.TryFindById(needs.Stage, out var row) ? row : null
                : Desk.Config.Tables.StageTable.All.Where(s => s.Story is { HardOf: null } story && story.Chapter == needs.Chapter).OrderBy(s => s.Story!.Number).LastOrDefault();
            return last?.Story == null || !Desk.Words.HasName("stage." + last.Id) ? null
                : Desk.Words.Text(TextIds.StepLocked, ("step", Does), ("chapter", last.Story.Chapter), ("number", last.Story.Number), ("stage", Desk.Words.Name("stage." + last.Id)));
        }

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
            sheet.Plates = new[] { (tier, Next == null ? null : (string?)UnitCards.TierName(Desk, unit.Tier + 1), "title", false) };
            sheet.PlacesTitle = words.Text(TextIds.Needed);
            if (Next == null)
            {
                // R113: Auto goes on with Arts, so whoever wakes somebody hears here that there is more.
                if (unit.Tier == (int)Tier.Awakened) sheet.Note = words.Text(TextIds.TrueArtsOpen, ("arts", words.Name("true_arts")));
                return sheet;
            }
            if (Next.Call == Contracts.TierCall.Awaken)
            {
                sheet.Plates = sheet.Plates.Append((words.Name("arts"), words.Name("true_arts"), "support", false)).ToArray();
                if (UnitCards.Row(Desk, unit.Unit)?.SuperArts != null) sheet.Plates = sheet.Plates.Append((words.Name("true_arts"), words.Name("super_arts"), "support", false)).ToArray();
            }
            // Also while the level is missing: what it would be then.
            var after = Price.StatsAfter;
            GrowValue Would(int i, long then) => new GrowValue(sheet.Values[i].Name, sheet.Values[i].Now, then);
            sheet.Values = new[] { Would(0, after.Hp), Would(1, after.Atk), Would(2, after.Def), sheet.Values[3] };
            sheet.Places = Price.Needs.Where(n => n.Item != PlayerStore.Gold).Take(5).Select(n => PlaceOf(n.Item, Written.Number(n.Have) + "/" + Written.Number(n.Count), n.Missing > 0)).ToArray();
            if (Price.Needs.FirstOrDefault(n => n.Item == PlayerStore.Gold) is { } gold) (sheet.Cost, sheet.CostShort) = (Written.Number(gold.Count), gold.Missing > 0);
            if (Next.Ways.Length > 1) sheet.Tag = words.Text(TextIds.OtherWay, ("now", WayNow + 1), ("of", Next.Ways.Length));
            if (Next.Call == Contracts.TierCall.Awaken) sheet.Note = Note();
            return sheet;
        }

        /// <summary>Where the fragments and the embers come from. A fragment whose giant does not exist yet says so, also on the way that needs none: nobody has to look for it.</summary>
        private string? Note()
        {
            var words = Desk.Words;
            var things = Price.Needs.Where(n => n.Item != PlayerStore.Gold).Select(n => n.Item).ToArray();
            var place = things.Where(item => !IsToCome(item)).Select(SourceOf).FirstOrDefault(from => from != null);
            var isToCome = UnitCards.Row(Desk, Now!.Unit.Unit)?.Fragment is { } fragment && IsToCome(fragment);
            if (!isToCome) return place == null ? null : words.Text(TextIds.FoundAt, ("place", place));
            return things.Any(IsToCome) || place == null ? words.Text(TextIds.GiantToCome) : words.Text(TextIds.GiantToComeSo, ("place", place));
        }

        /// <summary>Kept, because the page is drawn anew with every picture of the show.</summary>
        private string? SourceOf(string item) => _sources.TryGetValue(item, out var known) ? known : _sources[item] = Sources.Nearest(Desk, item);

        private bool IsToCome(string item) => Sources.IsToCome(Desk, item);

        protected override void TagTapped()
        {
            if (Next == null) return;
            _way = (WayNow + 1) % Next.Ways.Length;
            Again();
            Show();
        }

        /// <summary>How much of it is there, and where it comes from.</summary>
        protected override void Choose(int place)
        {
            var need = Price.Needs.Where(n => n.Item != PlayerStore.Gold).ElementAt(place);
            Sources.Tell(Desk, need.Item, need.Have, need.Count);
        }

        protected override async Task<GrowthPreview> PreviewAsync(IGrowthService server)
        {
            var way = WayNow;
            return Next!.Call switch
            {
                Contracts.TierCall.Evolve => await server.GetEvolvePreview(new EvolveRequest { RequestId = Guid.NewGuid(), UnitId = UnitId, Way = way }),
                Contracts.TierCall.Awaken => await server.GetAwakenPreview(new AwakenRequest { RequestId = Guid.NewGuid(), UnitId = UnitId, Way = way }),
                _ => await server.GetAscendPreview(new AscendRequest { RequestId = Guid.NewGuid(), UnitId = UnitId, Way = way }),
            };
        }

        protected override void Do()
        {
            var (seen, way, id, call) = (Preview!.Seen, WayNow, Guid.NewGuid(), Next!.Call);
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
