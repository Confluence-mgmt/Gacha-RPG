using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;

namespace Game.Units
{
    /// <summary>Levels with XP material, and values with boost material of one kind at a time.</summary>
    public sealed class EnhancePage : UnitGrowPage
    {
        private const string Xp = "xp";

        private readonly long[]? _lost;
        private readonly Func<(string Words, Action Go)?> _more = () => null;

        public EnhancePage(long unit) : base(unit) { }

        private EnhancePage(long unit, long[] lost, Func<(string, Action)?> more) : base(unit) => (_lost, _more) = (lost, more);

        /// <summary>
        /// This team has just lost, and the page of its fight lies behind this one. As long as nothing is chosen here, the main button leads on: first to the books for all of them, and when no book
        /// helps any more, back to the fight.
        /// </summary>
        /// <param name="more">Where there are more books, asked anew each time: the words for the button, and the way. Null: back to the fight at once.</param>
        public static EnhancePage AfterDefeat(long unit, long[] team, Func<(string Words, Action Go)?>? more = null) => new EnhancePage(unit, team, more ?? (() => null));

        public override string? Title => Desk.Words.Text(TextIds.Enhance);
        protected override string Does => !Leads ? Desk.Words.Text(TextIds.EnhanceDo) : TeamBooks.Help(Desk, Team) ? Desk.Words.Text(TextIds.ShareTitle) : _more()?.Words ?? Desk.Words.Text(TextIds.ToBattle);
        protected override string? Missing => Leads ? null : base.Missing;

        private bool Leads => _lost != null && Now != null && !HasStep;

        /// <summary>The one that lost, or the first that this hero stands in.</summary>
        private long[] Team => _lost ?? Desk.Player.Box.Teams.OrderBy(t => t.Number).FirstOrDefault(t => t.Units.Contains(UnitId))?.Units ?? Array.Empty<long>();
        protected override string NoStep => Desk.Words.Text(TextIds.ChooseMaterial);
        protected override string NoStepWhy => LevelEnds && All(Now!).Count == 0 ? LevelWords : Desk.Words.Text(Material.WhyNone(Usable(Now!)) ?? TextIds.MaterialFirst);
        protected override string? Why => Preview?.Refused == GrowthErrorCodes.LevelCap ? LevelWords : base.Why;

        private bool LevelEnds => Now!.Unit.Level >= Now.LevelCap;

        /// <summary>Why no XP helps: this is the end, or a step of its rank comes first.</summary>
        private string LevelWords => Now!.NextTier is { } next
            ? Desk.Words.Text(TextIds.LevelStep, ("step", Desk.Words.Text(TextIds.TierCall + next.Call.ToString().ToLowerInvariant())))
            : Desk.Words.Text(TextIds.LevelEnd, ("level", Now.LevelCap));

        private bool Boosts => Now!.BoostItems.Any(b => Chosen.ContainsKey(b.Item));

        protected override GrowSheet? Sheet()
        {
            if (!(Now is { } now)) return null;
            var (words, then, unit) = (Desk.Words, After, Now.Unit);
            var sheet = Common(now);
            var full = unit.Level >= now.LevelCap;
            sheet.Lines = new[]
            {
                new GrowValue(words.Text(TextIds.LevelName), unit.Level, then?.Unit.Level, full, l => l + "/" + now.LevelCap, Written.Number),
                new GrowValue(words.Text(TextIds.Xp), full ? 0 : unit.Xp, then?.Unit.Xp, full),
            };
            sheet.PlatesTitle = words.Text(TextIds.Boosted);
            (string, string?, string, bool) Boost(string name, Func<UnitInfo, int> has, Func<StatsInfo, int> room, string tint)
            {
                string Say(GrowthInfo g) => words.Text(TextIds.BoostOf, ("name", words.Text(name)), ("now", Written.Number(has(g.Unit))), ("most", Written.Number(room(g.BoostRoom))));
                return (Say(now), then != null && has(then.Unit) != has(unit) ? Say(then) : null, tint, false);
            }
            sheet.Plates = new[]
            {
                Boost(TextIds.Hp, u => u.BoostHp, r => r.Hp, "heal"), Boost(TextIds.Atk, u => u.BoostAtk, r => r.Atk, "physical"), Boost(TextIds.Def, u => u.BoostDef, r => r.Def, "defense"),
            };
            float Way(GrowthInfo g) => g.XpToNextLevel == 0 ? 1 : (float)g.Unit.Xp / (g.Unit.Xp + g.XpToNextLevel);
            (sheet.Full, sheet.Anew) = (Way(now), true);
            sheet.FullThen = then == null ? sheet.Full : then.Unit.Level > unit.Level ? 1 : Way(then);
            sheet.Next = full ? words.Text(now.NextTier == null ? TextIds.HighestLevel : TextIds.Max) : words.Text(TextIds.Next, ("count", Written.Number(now.XpToNextLevel)));
            sheet.Places = Chosen.Take(5).Select(c => PlaceOf(c.Key, "x " + Written.Number(c.Value))).Concat(Enumerable.Repeat(new GrowPlace(), 5)).Take(5).ToArray();
            sheet.CanFill = true;
            if (Chosen.Count == 0 && All(now) is { Count: > 0 } all) sheet.FillText = TeamBooks.Say(Desk, all.Select(c => new ItemCount { Item = c.Key, Count = c.Value }).ToArray(), 3);
            if (Leads && TeamBooks.Help(Desk, Team)) sheet.PlacesTitle = words.Text(TextIds.AfterDefeat);
            if (!Leads && Team.Count(u => u != 0) > 1 && TeamBooks.Help(Desk, Team)) sheet.Tag = words.Text(TextIds.ShareTitle);
            return sheet;
        }

        protected override async Task<GrowthPreview> PreviewAsync(IGrowthService server) => Boosts ? await server.GetBoostPreview(BoostWith("")) : await server.GetLevelUpPreview(LevelWith(""));

        protected override void Choose(int place)
        {
            if (Now is { } now) Desk.Go(new MaterialPage(Title!, Desk.Words.Text(TextIds.NoMaterial), Usable(now), 5, 9999, Chosen, Set));
        }

        private IEnumerable<Material> Usable(GrowthInfo now) =>
            now.XpItems.Select(x => Material.Kind(Desk, x.Item, x.Have, Xp)).Concat(now.BoostItems.Select(b => Material.Kind(Desk, b.Item, b.Have, b.Item)));

        protected override void TagTapped() => Desk.Open(new ShareBooksPopUp(Team));

        protected override void Fill()
        {
            if (!(Now is { } now)) return;
            var chosen = All(now);
            if (chosen.Count == 0)
            {
                Desk.Open(new MessagePopUp(Title!, (LevelEnds ? LevelWords + "\n" : "") + Desk.Words.Text(TextIds.NothingHelps), Desk.Words.Text(TextIds.Shut)));
                return;
            }
            Set(chosen);
            Again();
        }

        /// <summary>
        /// All that still helps, and no more: what fits only this element first, the large before the small, and one more to go over the
        /// edge, the smallest that does. Without XP to give, the first boost that still has room.
        /// </summary>
        private static Dictionary<string, long> All(GrowthInfo now)
        {
            var chosen = new Dictionary<string, long>();
            long left = now.XpFromItems;
            foreach (var x in now.XpItems.Where(x => x.Xp > 0).OrderByDescending(x => x.Xp).ThenByDescending(x => x.Item, StringComparer.Ordinal))
            {
                if (chosen.Count == 5) break;
                var count = Math.Min(x.Have, left / x.Xp);
                if (count > 0) chosen.Add(x.Item, count);
                left -= count * x.Xp;
            }
            if (left > 0 && now.XpItems.Where(x => x.Xp >= left && x.Have > Has(chosen, x.Item) && (chosen.Count < 5 || chosen.ContainsKey(x.Item))).OrderBy(x => x.Xp).FirstOrDefault() is { } last)
                chosen[last.Item] = Has(chosen, last.Item) + 1;
            if (chosen.Count == 0)
                foreach (var b in now.BoostItems)
                {
                    var room = new[] { (now.BoostRoom.Hp - now.Unit.BoostHp, b.Adds.Hp), (now.BoostRoom.Atk - now.Unit.BoostAtk, b.Adds.Atk), (now.BoostRoom.Def - now.Unit.BoostDef, b.Adds.Def) }
                        .Where(r => r.Item2 > 0 && r.Item1 > 0).Select(r => (r.Item1 + r.Item2 - 1) / r.Item2).DefaultIfEmpty(0).Max();
                    if (Math.Min(room, b.Have) <= 0) continue;
                    chosen.Add(b.Item, Math.Min(room, b.Have));
                    break;
                }
            return chosen;
        }

        /// <summary>The same books while a level is left, the same boost while it has room.</summary>
        protected override IEnumerable<KeyValuePair<string, long>> Once(Dictionary<string, long> used)
        {
            var most = All(Now!);
            return used.Where(c => most.ContainsKey(c.Key)).Select(c => new KeyValuePair<string, long>(c.Key, Math.Min(c.Value, most[c.Key])));
        }

        protected override void Do()
        {
            if (Leads)
            {
                if (TeamBooks.Help(Desk, Team)) TagTapped();
                else if (_more() is { } more) more.Go();
                else Desk.Back();
                return;
            }
            var seen = Preview!.Seen;
            if (Boosts) Send(BoostWith(seen), (s, r) => s.Service<IGrowthService>().Boost(r), TextIds.Stronger, _ => 3);
            else
            {
                var level = Now!.Unit.Level;
                Send(LevelWith(seen), (s, r) => s.Service<IGrowthService>().LevelUp(r), TextIds.LevelUp, r => r.Now.Unit.Level - level);
            }
        }

        private static long Has(Dictionary<string, long> of, string item) => of.TryGetValue(item, out var count) ? count : 0;

        private LevelUpRequest LevelWith(string seen) => new LevelUpRequest { RequestId = Guid.NewGuid(), UnitId = UnitId, Seen = seen, Items = Chosen.Select(c => new ItemCount { Item = c.Key, Count = c.Value }).ToArray() };
        private BoostRequest BoostWith(string seen) => new BoostRequest { RequestId = Guid.NewGuid(), UnitId = UnitId, Seen = seen, Item = Chosen.First().Key, Count = (int)Chosen.First().Value };
    }
}
