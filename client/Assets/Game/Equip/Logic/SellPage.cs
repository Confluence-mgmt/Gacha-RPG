using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;
using Game.Units;

namespace Game.Equip
{
    /// <summary>Items for gold: tap what goes, see what it brings, say yes to a question that names what would be missed.</summary>
    public sealed class SellPage : ItemGridPage
    {
        private readonly HashSet<long> _chosen = new HashSet<long>();
        private Dictionary<int, int>? _prices;
        private bool _asks;

        public override string? Title => Desk.Words.Text(TextIds.Sell);
        public override string? Main => Desk.Words.Text(_chosen.Count == 0 ? TextIds.ChooseItem : TextIds.Sell);
        public override bool MainReady => _chosen.Count > 0 && !_asks;
        public override string? MainMeans => string.Join(" ", _chosen);
        protected override bool Ready => base.Ready && _prices != null;

        public override async Task LoadAsync()
        {
            var selling = await Desk.Server.Service<ISellingService>().GetSelling();
            _prices = selling.Prices.ToDictionary(p => p.Stars, p => p.Gold);
            Show();
        }

        protected override int Find()
        {
            // Something may have gone or been locked while the page was away.
            _chosen.RemoveWhere(id => !(Desk.Player.Items.FirstOrDefault(i => i.Id == id) is { } item) || Kept(item) != null);
            return base.Find();
        }

        protected override Element Card(int index)
        {
            var card = base.Card(index);
            if (_chosen.Contains(Found[index].Id)) card.State = State.Selected;
            else if (Kept(Found[index]) != null || _chosen.Count >= SellRequest.Most) card.Tint = "off"; // a tap says why
            return card;
        }

        protected override IEnumerable<Element> Over()
        {
            if (_chosen.Count == 0) yield break;
            var gold = Desk.Player.Items.Where(i => _chosen.Contains(i.Id)).Sum(i => (long)(_prices!.TryGetValue(ItemCards.Stars(Desk, i.Item), out var one) ? one : 0));
            // The list ends above it: nothing under it takes a tap.
            yield return Make.Part("Sum", "panel", "bottom", 16, 1700, 1048, 160);
            yield return Make.Text("Sum/Count", "bottom", 44, 1752, 330, 56, Desk.Words.Text(TextIds.ChosenOf, ("count", _chosen.Count), ("most", SellRequest.Most)), "label");
            yield return Make.Part("Sum/Gold", "currency-chip", "bottom", 390, 1748, 340, 64, e => (e.Icon, e.Text) = ("gold", Written.Number(gold)));
            yield return Make.Part("Clear", "second-button", "bottom", 760, 1718, 280, 124, e => e.Text = Desk.Words.Text(TextIds.Clear));
        }

        protected override void Chosen(int index)
        {
            var item = Found[index];
            var why = _chosen.Contains(item.Id) ? null : Kept(item) is { } code ? Refusals.Long(Desk, code)
                : _chosen.Count >= SellRequest.Most ? Desk.Words.Text(TextIds.SellMost, ("most", SellRequest.Most)) : null;
            if (why != null)
            {
                Desk.Open(new MessagePopUp(Things.Name(Desk.Words, item.Item), why, Desk.Words.Text(Units.TextIds.Shut)));
                return;
            }
            if (!_chosen.Remove(item.Id)) _chosen.Add(item.Id);
            Show();
        }

        public override void Tapped(string id)
        {
            if (id == "Clear")
            {
                _chosen.Clear();
                Show();
            }
            else if (id != MenuFrame.Main) base.Tapped(id);
            else if (Ready && _chosen.Count == 0) Desk.Open(new MessagePopUp(Title!, Desk.Words.Text(Found.Length == 0 ? TextIds.NoItems : TextIds.SellFirst), Desk.Words.Text(Units.TextIds.Shut)));
            else if (MainReady && !Desk.Busy) _ = AskAsync();
        }

        /// <summary>What the server would refuse, said before the tap. It checks again by itself.</summary>
        private static string? Kept(ItemInfo item) => item.Locked ? BoxErrorCodes.ItemLocked : item.WornBy != 0 ? BoxErrorCodes.ItemWorn : null;

        /// <summary>The question shows what the server says about exactly these items, and only its mark sells them.</summary>
        private async Task AskAsync()
        {
            var request = new SellRequest { RequestId = Guid.NewGuid(), Items = _chosen.OrderBy(i => i).ToArray() };
            SellPreview preview;
            _asks = true;
            Show();
            try { preview = await Desk.Server.Service<ISellingService>().GetSellPreview(request); }
            catch (Grpc.Core.RpcException)
            {
                Desk.Load(this); // that one says why the server does not answer
                return;
            }
            finally
            {
                _asks = false;
                Show();
            }
            if (!Stands || !_chosen.SetEquals(request.Items)) return;
            if (!(preview.Step is { } step))
            {
                foreach (var blocked in preview.Blocked) _chosen.Remove(blocked.ItemId);
                Desk.Say(preview.Refused ?? SellingErrorCodes.Changed);
                Show();
                return;
            }
            var words = Desk.Words;
            var text = words.Text(TextIds.SellAsk, ("count", step.Items.Length), ("gold", Written.Number(step.Gold)));
            void Warn(int count, string id)
            {
                if (count > 0) text += "\n" + words.Text(id, ("count", count));
            }
            Warn(step.Items.Count(i => i.Item.Stars >= 5), TextIds.SellFiveStars);
            Warn(step.Items.Count(i => i.Grown), TextIds.SellGrown);
            Warn(step.Items.Where(i => i.LastOfKind).Select(i => i.Item.Item.Item).Distinct().Count(), TextIds.SellLast);
            request.Seen = preview.Seen;
            Desk.Open(new MessagePopUp(Title!, text, words.Text(Units.TextIds.Shut), words.Text(TextIds.Sell), () => _ = Desk.ChangeAsync(request, (s, r) => s.Service<ISellingService>().Sell(r), reply =>
            {
                _chosen.Clear();
                Desk.Player.Lose(request.Items);
                Desk.Player.Take(reply.Balances);
                Show();
            })));
        }
    }
}
