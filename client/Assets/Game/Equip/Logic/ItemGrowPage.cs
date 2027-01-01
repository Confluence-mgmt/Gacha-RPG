using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Game.Units;
using Grpc.Core;

namespace Game.Equip
{
    /// <summary>What enhancing and breaking an item have in common. The page itself is that of the units.</summary>
    public abstract class ItemGrowPage : GrowPage
    {
        protected ItemGrowPage(long item) => ItemId = item;

        protected long ItemId { get; }
        protected GetItemReply? Now { get; private set; }
        protected ItemPreview? Preview { get; private set; }

        protected abstract bool HasStep { get; }
        protected abstract string NoStep { get; }

        /// <summary>The same with more words, for a tap on the dull button.</summary>
        protected abstract string NoStepWhy { get; }
        protected abstract Task<ItemPreview> PreviewAsync(IEquipmentService server);

        /// <summary>After it is known how the item is now: what was chosen may not fit any more.</summary>
        protected virtual void Arrived() { }

        /// <summary>Nothing is chosen any more.</summary>
        protected virtual void Clear() { }

        protected override bool Waiting => Now == null || HasStep && Preview == null;
        protected override string? Missing =>
            Now == null ? Desk.Words.Text(Units.TextIds.Wait)
            : !HasStep ? NoStep
            : Preview == null ? Desk.Words.Text(Units.TextIds.Wait)
            : Preview.Refused is { } code ? Refusals.Short(Desk, code) : null;

        protected override string? Why => Preview?.Refused is { } code ? Refusals.Long(Desk, code, Preview.Missing) : Now != null && !HasStep ? NoStepWhy : null;

        protected sealed override async Task AskAsync(Func<bool> still)
        {
            var server = Desk.Server.Service<IEquipmentService>();
            Preview = null;
            // Its preview says only what the step changes, so how the item is now is asked for each time.
            var now = await server.GetItem(new GetItemRequest { ItemId = ItemId });
            if (!still()) return;
            Now = now;
            Arrived();
            Show();
            if (!HasStep) return;
            var preview = await PreviewAsync(server);
            if (!still()) return;
            Preview = preview;
            Show();
        }

        /// <summary>The page of the item, which leads to enhancing it too. The two never lie on each other more than once: who goes to and fro comes back to the one that is open.</summary>
        protected override void InfoTapped() => Desk.Go(new ItemPage(ItemId));

        /// <summary>Something is chosen: the old preview does not count.</summary>
        protected void Forget() => Preview = null;

        protected GrowSheet Common(GetItemReply now)
        {
            var words = Desk.Words;
            var (item, then) = (now.Item, Preview?.Step?.After);
            GrowValue Value(string name, Func<ItemNumbersInfo, long> of, Func<long, string>? write = null) => new GrowValue(words.Text(name), of(item.Numbers), then == null ? (long?)null : of(then.Numbers), false, write);
            var values = new List<GrowValue> { Value(Units.TextIds.Hp, n => n.Hp), Value(Units.TextIds.Atk, n => n.Atk), Value(Units.TextIds.Def, n => n.Def) };
            values.Add(Value(TextIds.Cooldown, n => n.CooldownMs, ms => words.Text(Units.TextIds.Cooldown, ("seconds", KitWords.Tenths((int)ms)))));
            var (picture, tint) = ItemCards.Picture(Desk, item.Item.Item);
            return new GrowSheet
            {
                Name = Things.Name(words, item.Item.Item),
                Picture = picture,
                PictureTint = tint,
                Star = new GrowValue("", item.Item.Breaks, then?.Item.Breaks),
                Level = new GrowValue("", item.Item.Level, null, false, l => words.Text(Units.TextIds.Level, ("level", l))),
                ValuesTitle = words.Text(Units.TextIds.Values),
                Values = values.ToArray(),
                PlacesTitle = words.Text(Units.TextIds.Needed),
            };
        }

        /// <summary>What the server wants for the step, each with what there is of it.</summary>
        protected void Price(GrowSheet sheet)
        {
            var price = Preview?.Step?.Price ?? Array.Empty<NeedInfo>();
            sheet.Places = price.Where(n => n.Item != PlayerStore.Gold).Take(5)
                .Select(n => new GrowPlace { Icon = Things.Icon(n.Item), Tint = Material.CardTint(n.Item), Text = Written.Number(n.Have) + "/" + Written.Number(n.Count), Short = n.Missing > 0 }).ToArray();
            if (price.FirstOrDefault(n => n.Item == PlayerStore.Gold) is { } gold) (sheet.Cost, sheet.CostShort) = (Written.Number(gold.Count), gold.Missing > 0);
        }

        protected void Send<TRequest>(TRequest request, Func<GameConnection, TRequest, MagicOnion.UnaryResult<ItemReply>> call, string word, int steps) where TRequest : IChangeRequest =>
            Send(request, call, reply =>
            {
                var before = Sheet()!;
                // Its copies and what it can still become came with GetItem: they are asked for again below.
                Now!.Item = reply.Step.After;
                Now.Copies = Now.Copies.Where(c => reply.Step.Used.All(u => u.Item.Id != c.Item.Item.Id)).ToArray();
                Preview = null;
                Clear();
                Arrived();
                Celebrate(before, Desk.Words.Text(word), Desk.Words.Text(TextIds.Says), steps);
                Desk.Player.Lose(reply.Step.Used.Select(u => u.Item.Id));
                Desk.Player.Take(reply.Step.After.Item);
                Desk.Player.Take(reply.Balances);
                Again();
            }, fault =>
            {
                (Now, Preview) = (EquipmentRefused.Of(fault)?.Item, null);
                if (Now != null) Arrived();
            }, () =>
            {
                (Now, Preview) = (null, null);
                Clear();
            });
    }

    /// <summary>To a higher level, several at once. Minus and plus say how far, "Use what I have" goes as far as the player can pay.</summary>
    public sealed class ItemEnhancePage : ItemGrowPage
    {
        private int _to;

        private readonly bool _overItsPage;

        /// <param name="overItsPage">The page of the item lies right behind this one.</param>
        public ItemEnhancePage(long item, bool overItsPage = false) : base(item) => _overItsPage = overItsPage;

        protected override void InfoTapped()
        {
            if (_overItsPage) Desk.Back();
            else Desk.Go(new ItemPage(ItemId, true));
        }

        public override string? Title => Desk.Words.Text(TextIds.Enhance);
        protected override string Does => Desk.Words.Text(Units.TextIds.EnhanceDo);
        protected override bool HasStep => Now != null && Now.Item.Item.Level < Now.MaxLevel;
        protected override string NoStep => Refusals.Short(Desk, EquipmentErrorCodes.MaxLevel);
        protected override string NoStepWhy => Refusals.Long(Desk, EquipmentErrorCodes.MaxLevel);

        protected override void Clear() => _to = 0;

        protected override void Arrived() => _to = Math.Min(Now!.MaxLevel, Math.Max(_to, Now.Item.Item.Level + 1));

        protected override GrowSheet? Sheet()
        {
            if (!(Now is { } now)) return null;
            var words = Desk.Words;
            var level = now.Item.Item.Level;
            var sheet = Common(now);
            sheet.Lines = new[] { new GrowValue(words.Text(Units.TextIds.LevelName), level, HasStep ? _to : (int?)null, !HasStep, l => l + "/" + now.MaxLevel, Written.Number) };
            sheet.Steps = now.MaxLevel;
            sheet.Full = (float)level / now.MaxLevel;
            sheet.FullThen = HasStep ? (float)_to / now.MaxLevel : sheet.Full;
            sheet.Next = HasStep ? words.Text(Units.TextIds.LevelsToGo, ("count", now.MaxLevel - level)) : words.Text(Units.TextIds.Max);
            (sheet.HasSteps, sheet.AtLeast, sheet.AtMost) = (HasStep, _to <= level + 1, _to >= now.MaxLevel);
            sheet.CanFill = HasStep;
            Price(sheet);
            return sheet;
        }

        protected override async Task<ItemPreview> PreviewAsync(IEquipmentService server) => await server.GetEnhancePreview(Ask(_to, ""));

        protected override void Step(int way)
        {
            if (!HasStep) return;
            var to = Math.Max(Now!.Item.Item.Level + 1, Math.Min(Now.MaxLevel, _to + way));
            if (to == _to) return;
            _to = to;
            Forget();
            Again();
        }

        /// <summary>How much of it is there, and where it comes from.</summary>
        protected override void Choose(int place)
        {
            if (Preview?.Step?.Price.Where(n => n.Item != PlayerStore.Gold).ElementAtOrDefault(place) is { } need) Sources.Tell(Desk, need.Item, need.Have, need.Count);
        }

        protected override void Fill()
        {
            if (HasStep) _ = FillAsync(_to);
        }

        /// <summary>The highest level that can be paid. The server knows the prices, so it is asked, by halves.</summary>
        private async Task FillAsync(int before)
        {
            var (low, high) = (Now!.Item.Item.Level, Now.MaxLevel);
            try
            {
                while (low < high)
                {
                    var middle = (low + high + 1) / 2;
                    var preview = await Desk.Server.Service<IEquipmentService>().GetEnhancePreview(Ask(middle, ""));
                    if (!Stands) return;
                    if (preview.Refused == null) low = middle;
                    else high = middle - 1;
                }
            }
            catch (RpcException)
            {
                Again(); // that one says why the server does not answer
                return;
            }
            if (_to != before || Now == null) return; // he chose another one meanwhile
            _to = Math.Max(low, Now.Item.Item.Level + 1);
            Forget();
            Again();
        }

        protected override void Do()
        {
            var steps = _to - Now!.Item.Item.Level;
            Send(Ask(_to, Preview!.Seen), (s, r) => s.Service<IEquipmentService>().Enhance(r), Units.TextIds.Stronger, steps);
        }

        private EnhanceRequest Ask(int level, string seen) => new EnhanceRequest { RequestId = Guid.NewGuid(), ItemId = ItemId, ToLevel = level, Seen = seen };
    }

    /// <summary>With stones, or with copies that are gone afterwards. Each break makes its ability ready sooner.</summary>
    public sealed class ItemBreakPage : ItemGrowPage
    {
        private const string Stones = "stone", Copies = "copy";
        private const int Places = 5;
        private Dictionary<string, long> _chosen = new Dictionary<string, long>();

        public ItemBreakPage(long item) : base(item) { }

        public override string? Title => Desk.Words.Text(TextIds.Break);
        protected override string Does => Desk.Words.Text(Units.TextIds.BreakDo);
        protected override bool HasStep => _chosen.Count > 0;
        protected override string NoStep => Room == 0 ? Refusals.Short(Desk, EquipmentErrorCodes.MaxBreaks) : Desk.Words.Text(Units.TextIds.ChooseMaterial);
        protected override string NoStepWhy => Room == 0 ? Refusals.Long(Desk, EquipmentErrorCodes.MaxBreaks) : Desk.Words.Text(WhyNotFilled(Now!) ?? Units.TextIds.MaterialFirst);

        private int Room => Now == null ? 0 : Now.MaxBreaks - Now.Item.Item.Breaks;
        private string Stone => Desk.Config.Equipment!.BreakStones.All()[(Game.Config.SlotType)Now!.Item.Type];

        /// <summary>So many breaks the stones are enough for.</summary>
        private long Payable => Desk.Player.Count(Stone) / Desk.Config.Equipment!.StonesPerBreak;
        private long[] Ids => _chosen.Keys.Where(k => k != Stone).Select(long.Parse).ToArray();

        protected override void Clear() => _chosen = new Dictionary<string, long>();

        protected override void Arrived()
        {
            foreach (var gone in _chosen.Keys.Where(k => k != Stone && Now!.Copies.All(c => c.Item.Item.Id.ToString() != k || c.Refused != null)).ToArray()) _chosen.Remove(gone);
            if (Room == 0) _chosen.Clear();
        }

        protected override GrowSheet? Sheet()
        {
            if (!(Now is { } now)) return null;
            var words = Desk.Words;
            var (item, then) = (now.Item.Item, Preview?.Step?.After.Item);
            var sheet = Common(now);
            sheet.Lines = new[] { new GrowValue(words.Text(Units.TextIds.Breaks), item.Breaks, then?.Breaks, Room == 0, b => b + "/" + now.MaxBreaks, Written.Number) };
            sheet.Steps = now.MaxBreaks;
            sheet.Full = (float)item.Breaks / now.MaxBreaks;
            sheet.FullThen = then == null ? sheet.Full : (float)then.Breaks / now.MaxBreaks;
            sheet.Next = Room == 0 ? words.Text(Units.TextIds.Max) : words.Text(Units.TextIds.BreaksToGo, ("count", Room));
            sheet.PlacesTitle = words.Text(Units.TextIds.Materials);
            sheet.CanFill = Room > 0;
            if (Room == 0) sheet.PlacesLine = Refusals.Short(Desk, EquipmentErrorCodes.MaxBreaks);
            Price(sheet);
            var need = sheet.Places.FirstOrDefault();
            sheet.Places = Enumerable.Range(0, Places).Select(i =>
            {
                if (Room == 0) return new GrowPlace { Closed = true };
                if (i >= _chosen.Count) return new GrowPlace();
                var id = _chosen.Keys.ElementAt(i);
                if (id == Stone) return need ?? new GrowPlace { Icon = Things.Icon(id), Tint = Material.CardTint(id), Text = "x " + _chosen[id] };
                // More copies than places: the last one says how many there are beside it.
                if (i == Places - 1 && _chosen.Count > Places) return new GrowPlace { Icon = "equip", Tint = ItemCards.Word(now.Item.Type), Text = "+ " + (_chosen.Count - Places + 1) };
                var copy = now.Copies.First(c => c.Item.Item.Id.ToString() == id).Item.Item;
                return new GrowPlace { Icon = UnitPage.ItemIcon(now.Item.Type), Tint = ItemCards.Word(now.Item.Type), Text = words.Text(Units.TextIds.Level, ("level", copy.Level)) };
            }).ToArray();
            return sheet;
        }

        protected override async Task<ItemPreview> PreviewAsync(IEquipmentService server) => await server.GetLimitBreakItemPreview(Ask(""));

        protected override void Choose(int place)
        {
            if (Now is { } now && Room > 0)
                Desk.Go(new MaterialPage(Title!, Desk.Words.Text(Units.TextIds.NoMaterial), Usable(now), Math.Min(Room, GetItemReply.MostCopies), Room, _chosen, chosen =>
                {
                    _chosen = chosen;
                    Forget();
                }));
        }

        private IEnumerable<Material> Usable(GetItemReply now)
        {
            yield return Material.Kind(Desk, Stone, Payable, Stones);
            foreach (var c in now.Copies)
                yield return new Material(c.Item.Item.Id.ToString(), Things.Name(Desk.Words, c.Item.Item.Item), () => ItemCards.Small(Desk, c.Item.Item), 1, Copies, true, c.Refused == null ? null : Refusals.Long(Desk, c.Refused));
        }

        /// <summary>Copies that nobody misses: they never grew.</summary>
        private static IEnumerable<ItemCopy> Free(GetItemReply now) => now.Copies.Where(c => c.Refused == null && c.Item.Item.Level == 1 && c.Item.Item.Breaks == 0 && c.Item.Stars < 5);

        /// <summary>Why "Use what I have" finds nothing, as a text id. Null: it does.</summary>
        private string? WhyNotFilled(GetItemReply now) => Material.WhyNone(Usable(now)) ?? (Payable == 0 && !Free(now).Any() ? Units.TextIds.MaterialByHand : null);

        /// <summary>
        /// Copies that never grew first: nobody misses them. Then stones. One that has levels, breaks or five stars is only taken when the
        /// player taps it himself.
        /// </summary>
        protected override void Fill()
        {
            if (Now == null) return;
            if (WhyNotFilled(Now) is { } why)
            {
                Desk.Open(new MessagePopUp(Title!, Desk.Words.Text(why), Desk.Words.Text(Units.TextIds.Shut)));
                return;
            }
            var free = Free(Now).Take(Room).ToArray();
            var stones = Math.Min(Room, Payable);
            _chosen = free.Length > 0 ? free.ToDictionary(c => c.Item.Item.Id.ToString(), _ => 1L) : new Dictionary<string, long> { [Stone] = stones };
            Forget();
            Again();
        }

        protected override void Do()
        {
            var request = Ask(Preview!.Seen);
            var steps = Preview.Step!.After.Item.Breaks - Now!.Item.Item.Breaks;
            void Go() => Send(request, (s, r) => s.Service<IEquipmentService>().LimitBreakItem(r), Units.TextIds.Broken, steps);
            var used = Preview.Step.Used;
            if (used.Length == 0)
            {
                Go();
                return;
            }
            var text = Desk.Words.Text(TextIds.UseCopies, ("count", used.Length), ("name", Things.Name(Desk.Words, used[0].Item.Item)));
            if (used.Any(u => u.Item.Level > 1 || u.LostBreaks > 0)) text += "\n" + Desk.Words.Text(TextIds.CopiesGrown, ("level", used.Max(u => u.Item.Level)), ("breaks", used.Sum(u => u.LostBreaks)));
            Desk.Open(new MessagePopUp(Does, text, Desk.Words.Text(Units.TextIds.Shut), Desk.Words.Text(Units.TextIds.Yes), Go));
        }

        private LimitBreakItemRequest Ask(string seen) => new LimitBreakItemRequest
        {
            RequestId = Guid.NewGuid(),
            ItemId = ItemId,
            Seen = seen,
            Breaks = _chosen.TryGetValue(Stone, out var stones) ? (int)stones : 0,
            Copies = Ids,
        };
    }
}
