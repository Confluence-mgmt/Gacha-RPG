using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Sim;
using Game.Units;
using Element = Game.UiKit.Element;
using State = Game.UiKit.State;

namespace Game.AutoSettings
{
    /// <summary>
    /// What Auto does with one hero: on, for a boss only or off for each thing it can do, which Arts it saves for, and the player's own rules, each a
    /// sentence whose words are choices. Every tap is sent at once, and the page shows what the server took. Places and reasons: README.md.
    /// </summary>
    public sealed class AutoSettingsPage : MenuPage
    {
        private const float Side = 30, Wide = 1020;

        /// <summary>Where the buttons of a rule begin, at its right end.</summary>
        private const float RuleButtons = 912;

        private static readonly (AutoMode Mode, string Id, string Word)[] Modes = { (AutoMode.On, "On", TextIds.On), (AutoMode.BossOnly, "Boss", TextIds.Boss), (AutoMode.Off, "Off", TextIds.Off) };

        private AutoPlan? _plan;
        private AutoBook? _book;
        private UnitSlotsLook? _slots;

        public override MenuFoot Foot => MenuFoot.Nothing;
        public override bool HasTopBar => false;

        /// <summary>It stands lower than on the other pages, as on that of the hero: there are no tabs.</summary>
        public override bool HasBack => false;

        private long Id => With is long id ? id : 0;
        private UnitInfo? Unit => Desk.Player.Unit(Id);

        public override async Task LoadAsync()
        {
            if (Unit == null)
            {
                Show();
                return;
            }
            var auto = Desk.Server.Service<IAutoSettingsService>().GetAutoSettings(new GetAutoSettingsRequest { UnitIds = new[] { Id } }).ResponseAsync;
            var slots = Desk.Server.Service<IEquipmentService>().GetUnitEquipment(new GetUnitEquipmentRequest { UnitId = Id }).ResponseAsync;
            await Task.WhenAll(auto, slots);
            (_plan, _slots) = (AutoPlan.From(Desk.Config, auto.Result.Units[0].Auto), slots.Result.Unit);
            Show();
        }

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Make.Part("Back", "second-button", "bottom", 16, 2120, 212, 112, e => (e.Text, e.Form) = (words.Text(TextIds.Back), "back"));
            if (!(Unit is { } unit))
            {
                yield return Make.Part("Gone", "empty-state", "top", 140, 640, 800, 420, e => (e.Icon, e.Text, e.Text2) = ("units", words.Text(TextIds.Gone), words.Text(TextIds.GoneMore)));
                yield break;
            }
            _book = new AutoBook(Desk.Config, UnitCards.Row(Desk, unit.Unit), unit.Tier, _slots?.Slots.Select(s => s.Item?.Item.Item).ToArray() ?? Array.Empty<string?>());
            var plan = _plan;
            var isNew = plan?.IsBeginning(Desk.Config) != false;
            var face = UnitCards.Small(Desk, unit);
            (face.Id, face.At, face.Numbers) = ("Face", "top", new float[] { Side, 160, 168, 168 });
            yield return face;
            yield return Make.Part("Plate", "title-plate", "top", 214, 166, 760, 84, e => e.Text = words.Text(TextIds.Title, ("name", UnitCards.Name(Desk, unit))));
            yield return Make.Text("About", "top", 226, 258, 820, 80, words.Text(isNew ? TextIds.Beginning : TextIds.Changed), "small", "left", true);
            if (!isNew) yield return Make.Part("Reset", "second-button", "bottom", 700, 2114, 364, 124, e => e.Text = words.Text(TextIds.Reset));

            var y = 372f;
            yield return Head("Uses", y, words.Text(TextIds.Uses));
            y += 66;
            foreach (AutoSlot slot in Enum.GetValues(typeof(AutoSlot)))
            {
                var kinds = slot == AutoSlot.Arts && plan != null && _book.Arts.Count > 1 && !_book.HasRule(plan, slot); // what has a rule does not save for anything else
                var high = kinds ? 288 : 146;
                foreach (var e in Row(slot, plan, y, high)) yield return e;
                if (kinds)
                    foreach (var e in Kinds(plan!, y + 150)) yield return e;
                y += high + 8;
            }

            y += 24;
            yield return Head("Rules", y, words.Text(TextIds.Rules));
            if (plan == null) yield break;
            yield return Make.Text("Rules/Count", "list", 690, y + 4, 346, 52, words.Text(TextIds.RulesCount, ("now", plan.Rules.Count), ("most", _book.MostRules)), "label", "right");
            y += 66;
            yield return Make.Text("Rules/Says", "list", Side + 20, y, Wide - 40, 80, words.Text(plan.Rules.Count == 0 ? TextIds.RulesNone : TextIds.RulesSay), "small", "left", true);
            y += plan.Rules.Count == 0 ? 92 : 56; // two lines or one
            for (var i = 0; i < plan.Rules.Count; i++)
            {
                var rests = Rests(plan, plan.Rules[i]);
                foreach (var e in Rule(i, plan.Rules[i], rests, y)) yield return e;
                y += rests == null ? 302 : 346;
            }
            yield return Make.Part("Add", "second-button", "list", Side, y, Wide, 124, e =>
            {
                e.Text = words.Text(TextIds.Add);
                if (plan.Rules.Count < _book.MostRules) return;
                (e.Text, e.Tint) = (words.Text(TextIds.AddFull, ("most", _book.MostRules)), "off"); // it still answers: a tap says why
            });
            yield return Make.Room("End", "bottom", 2100);
        }

        public override void Tapped(string id)
        {
            if (id == "Back") Desk.Back();
            if (!(_plan is { } plan) || !(_book is { } book) || Unit == null) return;
            var step = id.Split('/');
            if (id == "Add") Add(plan, book);
            else if (id == "Reset") Reset();
            else if (step[0] == "Kind") Change(p => p.Arts = (AutoArts)int.Parse(step[1], CultureInfo.InvariantCulture), plan.Arts != (AutoArts)int.Parse(step[1], CultureInfo.InvariantCulture));
            else if (step[0] == "Rule" && step.Length == 3 && int.Parse(step[1], CultureInfo.InvariantCulture) is var at && at < plan.Rules.Count) TappedRule(plan, book, at, step[2]);
            else if (step.Length == 2 && Enum.TryParse<AutoSlot>(step[0], out var slot) && Modes.FirstOrDefault(m => m.Id == step[1]) is { Id: { } } mode)
                Change(p => p.Modes[(int)slot] = mode.Mode, plan.Modes[(int)slot] != mode.Mode);
        }

        // ---- What the taps do

        private void TappedRule(AutoPlan plan, AutoBook book, int at, string part)
        {
            var rule = plan.Rules[at];
            switch (part)
            {
                case "If":
                    ChooseCondition(book, rule.Condition, condition => Put(at, new AutoRule { Condition = condition, Value = Fits(rule, condition) ? rule.Value : book.FirstValue(condition), Action = rule.Action }));
                    break;
                case "Value":
                    var values = book.Values(rule.Condition);
                    Desk.Open(new ChoicePopUp(TextIds.PickValue, values.Select(v => ValueWords(rule.Condition, v)).ToArray(), IndexOf(values, rule.Value),
                        i => Put(at, new AutoRule { Condition = rule.Condition, Value = values[i], Action = rule.Action })));
                    break;
                case "Do":
                    ChooseAction(book, rule.Action, action => Put(at, new AutoRule { Condition = rule.Condition, Value = rule.Value, Action = action }));
                    break;
                case "Up" when at > 0:
                    Change(p => (p.Rules[at - 1], p.Rules[at]) = (p.Rules[at], p.Rules[at - 1]));
                    break;
                case "Drop":
                    Change(p => p.Rules.RemoveAt(at));
                    break;
            }
        }

        /// <summary>First when, then what. Only then there is a rule, so none that is half done ever holds something back.</summary>
        private void Add(AutoPlan plan, AutoBook book)
        {
            if (plan.Rules.Count >= book.MostRules)
                Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.Rules), Desk.Words.Text(TextIds.AddFullSays, ("most", book.MostRules)), Desk.Words.Text(TextIds.Ok)));
            else
                ChooseCondition(book, null, condition => ChooseAction(book, null, action => Change(p => p.Rules.Add(new AutoRule { Condition = condition, Value = book.FirstValue(condition), Action = action }))));
        }

        private void Reset() => Desk.Open(new MessagePopUp(Desk.Words.Text(TextIds.ResetTitle), Desk.Words.Text(TextIds.ResetAsk, ("name", UnitCards.Name(Desk, Unit!))),
            Desk.Words.Text(TextIds.ResetNo), Desk.Words.Text(TextIds.Reset), () => Send(null)));

        private void ChooseCondition(AutoBook book, AutoCondition? now, Action<AutoCondition> chosen)
        {
            var all = book.Conditions;
            Desk.Open(new ChoicePopUp(TextIds.PickIf, all.Select(c => Desk.Words.Text(TextIds.Pick + KitWords.Key(c))).ToArray(), now is { } one ? IndexOf(all, one) : -1, i => chosen(all[i])));
        }

        private void ChooseAction(AutoBook book, ActionSlot? now, Action<ActionSlot> chosen)
        {
            var all = book.Actions;
            Desk.Open(new ChoicePopUp(TextIds.PickDo, all.Select(ActionWords).ToArray(), now is { } one ? IndexOf(all, one) : -1, i => chosen(all[i])));
        }

        private void Put(int at, AutoRule rule) => Change(p => p.Rules[at] = rule, _plan!.Rules[at] != rule);

        private void Change(Action<AutoPlan> change, bool isNew = true)
        {
            if (!isNew || _plan == null) return;
            var next = _plan.Copy();
            change(next);
            Send(next.ToSave(Desk.Config));
        }

        private void Send(BattleAuto? auto) => _ = Desk.ChangeAsync(new SaveAutoSettingsRequest { RequestId = Guid.NewGuid(), UnitId = Id, Auto = auto }, (s, r) => s.Service<IAutoSettingsService>().SaveAutoSettings(r), now =>
        {
            _plan = AutoPlan.From(Desk.Config, now.Auto);
            Show();
        });

        // ---- What stands there

        private static Element Head(string id, float y, string text) => Make.Part(id, "name-plate", "list", 18, y, 420, 60, e => (e.Text, e.Role, e.Tint) = (text, "label", "title"));

        private IEnumerable<Element> Row(AutoSlot slot, AutoPlan? plan, float y, float high)
        {
            var id = slot.ToString();
            yield return Make.Part(id, "panel", "list", Side, y, Wide, high, e => e.State = plan == null ? State.Loading : State.Normal);
            if (plan == null) yield break;
            var (icon, tint, name) = Looks(slot);
            yield return Make.Part(id + "/Icon", "art", "list", Side + 22, y + 39, 68, 68, e => (e.Art, e.Tint) = ("icon_" + icon, tint));
            yield return Make.Text(id + "/Name", "list", Side + 106, y + 20, 392, 46, name, "label");
            yield return Make.Text(id + "/Says", "list", Side + 106, y + 64, 392, 76, Desk.Words.Text(SaysOf(slot, plan)), "smallQuiet", "left", true);
            for (var i = 0; i < Modes.Length; i++)
            {
                var (mode, word, text) = Modes[i];
                yield return Make.Part(id + "/" + word, "tab", "list", 540 + 166 * i, y + 11, 160, 124, e => (e.Text, e.Role, e.State) = (Desk.Words.Text(text), "label", plan.Modes[(int)slot] == mode ? State.Selected : State.Normal));
            }
        }

        private IEnumerable<Element> Kinds(AutoPlan plan, float y)
        {
            yield return Make.Text("Kinds", "list", Side + 106, y + 34, 240, 56, Desk.Words.Text(TextIds.SavesFor), "smallQuiet");
            var now = _book!.ArtsNow(plan.Arts);
            for (var i = 0; i < _book.Arts.Count; i++)
            {
                var kind = _book.Arts[i];
                yield return Make.Part("Kind/" + (int)kind, "tab", "list", 372 + 222 * i, y, 216, 124, e => (e.Text, e.State) = (ActionWords(ActionSlot.Arts + (int)kind), kind == now ? State.Selected : State.Normal));
            }
        }

        private IEnumerable<Element> Rule(int at, AutoRule rule, string? rests, float y)
        {
            var id = "Rule/" + at;
            var words = Desk.Words;
            yield return Make.Part(id, "panel", "list", Side, y, Wide, rests == null ? 290 : 334);
            yield return Make.Text(id + "/When", "list", Side + 26, y + 51, 102, 52, words.Text(TextIds.When), "label");
            float x = Side + 130;
            foreach (var (part, text) in Chips(rule))
            {
                var wide = Math.Max(124, (int)(PlayerNames.Wide(text) * Desk.Look.Role("label").Size) + 44);
                yield return Make.Part(id + "/" + part, "second-button", "list", x, y + 15, wide, 124, e => (e.Text, e.Role) = (text, "label"));
                x += wide + 6;
            }
            yield return Make.Text(id + "/Use", "list", Side + 26, y + 187, 180, 52, words.Text(TextIds.Use), "label");
            yield return Make.Part(id + "/Do", "second-button", "list", Side + 202, y + 151, 560, 124, e => (e.Text, e.Role) = (ActionWords(rule.Action), "label"));
            yield return Make.Part(id + "/Drop", "icon-button", "list", RuleButtons, y + 15, 124, 124, e => e.Icon = "close");
            if (at > 0) yield return Make.Part(id + "/Up", "icon-button", "list", RuleButtons, y + 151, 124, 124, e => e.Icon = "up");
            if (rests != null) yield return Make.Text(id + "/Rests", "list", Side + 26, y + 280, Wide - 52, 42, words.Text(rests), "smallQuiet");
        }

        /// <summary>The words of the condition that can be tapped. One with a single number has no choice for it.</summary>
        private IEnumerable<(string Part, string Text)> Chips(AutoRule rule)
        {
            yield return ("If", Desk.Words.Text(TextIds.If + KitWords.Key(rule.Condition)));
            if (rule.Condition == AutoCondition.EnemyBroken) yield break;
            yield return ("Value", ValueWords(rule.Condition, rule.Value));
        }

        private string ValueWords(AutoCondition condition, long value)
        {
            var words = Desk.Words;
            switch (condition)
            {
                case AutoCondition.OwnGaugeAtLeast: return words.Text(TextIds.Gauge, ("count", value / SimInfo.Milli));
                case AutoCondition.WaveIs: return words.Text(TextIds.Wave, ("number", value));
                case AutoCondition.EnemiesAtLeast: return words.Text(TextIds.Enemies, ("count", value));
                case AutoCondition.BossOrbsAtLeast: return value == 1 ? words.Text(TextIds.Orb) : words.Text(TextIds.Orbs, ("count", value));
                case AutoCondition.EnemyHasStatus:
                    var (kind, level) = ((StatusKind)(value / 100), value % 100);
                    var name = words.Text(Units.TextIds.Status + KitWords.Key(kind));
                    return level > 1 ? name + " " + words.Text(TextIds.Level, ("level", level)) : name;
                default: return words.Text(TextIds.Health, ("percent", (value / 100m).ToString("0.##", CultureInfo.InvariantCulture)));
            }
        }

        private string ActionWords(ActionSlot action) => action switch
        {
            ActionSlot.Skill => Desk.Words.Text(TextIds.Skill),
            ActionSlot.Arts => Desk.Words.Text(TextIds.Arts),
            ActionSlot.TrueArts => Desk.Words.Name("true_arts"),
            ActionSlot.SuperArts => Desk.Words.Name("super_arts"),
            _ => ItemWords(action - ActionSlot.Equip1),
        };

        private string ItemWords(int at) => _book!.Item(at) is { } item ? Things.Name(Desk.Words, item) : Desk.Words.Text(TextIds.Item, ("number", at + 1));

        private (string Icon, string Tint, string Name) Looks(AutoSlot slot)
        {
            if (slot == AutoSlot.Skill) return ("energy", "skill", ActionWords(ActionSlot.Skill));
            if (slot == AutoSlot.Arts) return ("star", "star", ActionWords(ActionSlot.Arts));
            var at = slot - AutoSlot.Equip1;
            var type = _slots != null && at < _slots.Slots.Length ? _slots.Slots[at].Type : Contracts.ItemType.Physical;
            return (UnitPage.ItemIcon(type), type.ToString().ToLowerInvariant(), ItemWords(at));
        }

        private string SaysOf(AutoSlot slot, AutoPlan plan)
        {
            if (slot >= AutoSlot.Equip1 && _book!.Item(slot - AutoSlot.Equip1) == null) return TextIds.EmptySays;
            var ruled = _book!.HasRule(plan, slot);
            return plan.Modes[(int)slot] switch
            {
                AutoMode.Off => ruled ? TextIds.OffRuleSays : TextIds.OffSays,
                _ when ruled => TextIds.RuleSays,
                AutoMode.BossOnly => TextIds.BossSays,
                _ => TextIds.OnSays,
            };
        }

        /// <summary>Why this rule does nothing now. Null: it works.</summary>
        private string? Rests(AutoPlan plan, AutoRule rule) =>
            !_book!.Can(rule.Action) ? rule.Action >= ActionSlot.Equip1 ? TextIds.RestsEmpty : TextIds.RestsTier
            : plan.Modes[(int)AutoBook.SlotOf(rule.Action)] == AutoMode.Off ? TextIds.RestsOff : null;

        /// <summary>The number of the old condition says something in the new one too: a share of health stays that share.</summary>
        private static bool Fits(AutoRule rule, AutoCondition condition) => rule.Condition == condition || IsHealth(rule.Condition) && IsHealth(condition);

        private static bool IsHealth(AutoCondition condition) => condition == AutoCondition.OwnHealthUnder || condition == AutoCondition.OwnHealthAtLeast || condition == AutoCondition.AnyAllyHealthUnder;

        private static int IndexOf<T>(IReadOnlyList<T> all, T one)
        {
            for (var i = 0; i < all.Count; i++)
                if (EqualityComparer<T>.Default.Equals(all[i], one)) return i;
            return -1;
        }
    }
}
