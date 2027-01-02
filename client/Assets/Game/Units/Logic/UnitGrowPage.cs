using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Grpc.Core;

namespace Game.Units
{
    public static class GrowPages
    {
        public static MenuPage Of(UnitsFor what, long unit) => what switch
        {
            UnitsFor.Enhance => new EnhancePage(unit),
            UnitsFor.Evolve => new EvolvePage(unit),
            UnitsFor.Break => new BreakPage(unit),
            _ => new UnitPage(unit),
        };
    }

    /// <summary>What all pages have in common on which a unit grows.</summary>
    public abstract class UnitGrowPage : GrowPage
    {
        protected UnitGrowPage(long unit) => UnitId = unit;

        protected long UnitId { get; }

        /// <summary>As the server said it last.</summary>
        protected GrowthInfo? Now { get; private set; }

        /// <summary>What the chosen step would do. Null: nothing is chosen, or the answer is on its way.</summary>
        protected GrowthPreview? Preview { get; private set; }

        /// <summary>Material by its id, or a unit by its number: how many.</summary>
        protected Dictionary<string, long> Chosen { get; private set; } = new Dictionary<string, long>();

        /// <summary>There is a step to ask about.</summary>
        protected virtual bool HasStep => Chosen.Count > 0;

        protected abstract Task<GrowthPreview> PreviewAsync(IGrowthService server);

        /// <summary>After it is known how the unit is now: what was chosen may not fit any more.</summary>
        protected virtual void Arrived() { }

        /// <summary>For the one part of the page that the preview does not bring.</summary>
        protected virtual Task MoreAsync() => Task.CompletedTask;

        protected GrowthInfo? After => HasStep ? Preview?.After?.Now : null;

        /// <summary>Words of the button while the step cannot be done.</summary>
        protected override bool Waiting => Now == null || HasStep && Preview == null;
        protected override string? Missing =>
            Now == null ? Desk.Words.Text(TextIds.Wait)
            : !HasStep ? NoStep
            : Preview == null ? Desk.Words.Text(TextIds.Wait)
            : Preview.Refused is { } code ? Refusals.Short(Desk, code) : null;

        /// <summary>What to do first, when nothing is chosen.</summary>
        protected abstract string NoStep { get; }

        /// <summary>The same with more words, for a tap on the dull button.</summary>
        protected virtual string NoStepWhy => Desk.Words.Text(TextIds.MaterialFirst);

        protected override string? Why => Preview?.Refused is { } code ? Refusals.Long(Desk, code, Preview.Missing) : Now != null && !HasStep ? NoStepWhy : null;

        protected sealed override async Task AskAsync(Func<bool> still)
        {
            var server = Desk.Server.Service<IGrowthService>();
            Preview = null;
            if (Now == null || !HasStep)
            {
                var now = await server.GetGrowth(new GetGrowthRequest { UnitId = UnitId });
                if (!still()) return;
                Now = now;
                await MoreAsync();
                if (!still()) return;
            }
            Show();
            if (!HasStep) return;
            var preview = await PreviewAsync(server);
            if (!still()) return;
            (Preview, Now) = (preview, preview.Now);
            Arrived();
            Show();
        }

        protected override void InfoTapped() => Desk.Go(new UnitPage(UnitId));

        /// <summary>What was set on the page with the material. The page asks about it when it stands there again.</summary>
        protected void Set(Dictionary<string, long> chosen)
        {
            Chosen = chosen;
            Preview = null;
        }

        protected GrowSheet Common(GrowthInfo now)
        {
            var words = Desk.Words;
            var (unit, then) = (now.Unit, After);
            GrowValue Value(string name, Func<GrowthInfo, long> of, bool full = false) => new GrowValue(words.Text(name), of(now), then == null ? (long?)null : of(then), full);
            return new GrowSheet
            {
                Name = UnitCards.Name(Desk, unit),
                Element = Things.ElementOf(Desk.Config, unit.Unit),
                Unit = unit.Unit,
                Ascended = unit.Tier >= (int)Game.Config.Tier.Ascended,
                Star = Value(TextIds.Breaks, g => g.Unit.Breaks),
                Level = new GrowValue("", unit.Level, null, false, l => words.Text(TextIds.Level, ("level", l))),
                ValuesTitle = words.Text(TextIds.Values),
                Values = new[]
                {
                    Value(TextIds.Hp, g => g.Stats.Hp), Value(TextIds.Atk, g => g.Stats.Atk), Value(TextIds.Def, g => g.Stats.Def),
                    Value(TextIds.Luck, g => g.Unit.Luck, unit.Luck >= now.MaxLuck && now.MaxLuck > 0),
                },
                PlacesTitle = words.Text(TextIds.Materials),
            };
        }

        protected GrowPlace PlaceOf(string item, string text, bool isShort = false) => new GrowPlace { Icon = Things.Icon(item), Tint = Material.CardTint(item), Text = text, Short = isShort };

        /// <summary>All duplicates that a step uses up. Never null inside.</summary>
        protected static UsedDuplicate[] Used(GrowthReply? reply) => reply == null ? Array.Empty<UsedDuplicate>() : reply.Duplicates.Length > 0 || reply.Duplicate == null ? reply.Duplicates : new[] { reply.Duplicate };

        /// <summary>
        /// What lies there after the step, so that he can do the same again with one tap: the material that he used, as much of it as there still is and as still helps. Never a copy: that is chosen each
        /// time. Nothing is done with it before he taps.
        /// </summary>
        protected virtual IEnumerable<KeyValuePair<string, long>> Once(Dictionary<string, long> used) => Array.Empty<KeyValuePair<string, long>>();

        /// <summary>The step was done: what it answered is how it is now.</summary>
        protected void Done(GrowthReply reply, string word, int steps)
        {
            var before = Sheet()!;
            if (word == TextIds.LevelUp && steps == 0) word = TextIds.Stronger; // XP, and no level yet
            var used = Chosen;
            (Now, Preview, Chosen) = (reply.Now, null, new Dictionary<string, long>());
            Chosen = Once(used).Where(c => c.Value > 0).ToDictionary(c => c.Key, c => c.Value);
            Celebrate(before, Desk.Words.Text(word), Desk.Words.Text(TextIds.Says + (1 + reply.Now.Unit.Level % 3)), steps);
            Desk.Player.Lose(Used(reply).Select(u => u.Unit.Id).ToArray());
            Desk.Player.Take(reply.Now.Unit);
            Desk.Player.Take(reply.Received);
            if (HasStep) Again();
        }

        /// <summary>It came to nothing. What the server says about now is shown, or asked for, and the chosen step is asked about anew.</summary>
        private void Refused(RpcException fault) => (Now, Preview) = (GrowthRefused.Of(fault)?.Now, null);

        /// <summary>Nobody knows whether it happened. Whoever wants it once more, chooses it once more.</summary>
        private void Lost()
        {
            Now = null;
            Set(new Dictionary<string, long>());
        }

        protected void Send<TRequest>(TRequest request, Func<GameConnection, TRequest, MagicOnion.UnaryResult<GrowthReply>> call, string word, Func<GrowthReply, int> steps) where TRequest : IGrowthRequest =>
            Send(request, call, reply => Done(reply, word, steps(reply)), Refused, Lost);
    }
}
