using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;
using Game.Units;
using State = Game.UiKit.State;

namespace Game.FirstSession
{
    /// <summary>One of three heroes, for ever: the one who is looked at stands large on the stone, the three faces below turn to each.</summary>
    internal sealed class StarterView : StepView
    {
        /// <summary>So long he is greeted.</summary>
        private const float Greets = 2200;

        /// <summary>The figure and the stone, against their size in SessionPage.</summary>
        private const float Large = 1.12f;

        private const float Foot = 1140;

        private string? _shown;
        private float _since = 10_000;
        private float? _joined;

        public override string Target => base.Target + " " + Shown;

        private string Shown => _shown ?? Session.Starters.FirstOrDefault() ?? "";
        public override bool Holds => _joined != null;
        protected override bool HasGo => _joined == null;

        public override IEnumerable<Element> Parts()
        {
            var unit = Shown;
            if (unit == "")
            {
                foreach (var e in Go(Text(TextIds.GoOn))) yield return e; // nobody to choose from: it asks the server again
                yield break;
            }
            var element = Things.ElementOf(Desk.Config, unit);
            foreach (var e in _joined != null ? Head(Text(TextIds.StarterJoins, ("hero", Name(unit))), null) : Head(Text(TextIds.StarterTitle), Text(TextIds.StarterLine))) yield return e;
            yield return Aura(0);
            yield return Burst();
            foreach (var e in Hero(unit, 540, Foot, Large, Hop(0), "Figure")) yield return e;
            var role = UnitCards.Row(Desk, unit) is { } row && Desk.Words.HasText(TextIds.Role + SessionPage.WordOf(row.Role)) ? Text(TextIds.Role + SessionPage.WordOf(row.Role)) : null;
            yield return Make.Part("About", "panel", "bottom", 60, 1322, 960, 222, e => e.Tint = "panel");
            yield return Make.Part("Element", "element-badge", "bottom", 96, 1352, 88, 88, e => e.Icon = element);
            yield return Make.Text("Name", "bottom", 206, 1338, 780, 72, Name(unit), "title");
            yield return Make.Text("Role", "bottom", 206, 1402, 780, 50, role, "rule");
            yield return Make.Text("About/Line", "bottom", 100, 1456, 886, 76, Desk.Words.HasText(TextIds.Hero + unit) ? Text(TextIds.Hero + unit) : null, "body", "left", true);
            if (_joined != null) yield break;
            var many = Session.Starters.Length;
            for (var i = 0; i < many; i++)
            {
                var id = Session.Starters[i];
                yield return Make.Part("Hero/" + id, "unit-card", "bottom", 540 - 135 * many + 270 * i + 12, 1562, 246, 246, e =>
                {
                    (e.Means, e.Art, e.Icon, e.Text) = (id, Things.Face(id), Things.ElementOf(Desk.Config, id), Name(id).Split(' ')[0]);
                    if (id == unit) e.State = State.Selected;
                });
            }
            foreach (var e in Go(Text(TextIds.StarterGo, ("hero", Name(unit).Split(' ')[0])))) yield return e;
        }

        public override IEnumerable<Element> Moving(float since)
        {
            if (Shown == "")
            {
                yield return Glow(since);
                yield break;
            }
            yield return Aura(since);
            yield return Burst();
            yield return Figure(Shown, 540, Foot, Large, Hop(since), "Figure");
            foreach (var e in base.Moving(since)) yield return e;
        }

        private float Hop(float since) => _joined is { } joined ? Joy(joined - 150) : _since < 420 && !SessionPage.IsStill ? 50 * (float)Math.Sin(_since / 420 * Math.PI) : Calm(since);

        /// <summary>A soft light behind the hero. It says nothing about the element: that has its badge.</summary>
        private Element Aura(float since)
        {
            var size = 1240 + (SessionPage.IsStill ? 0 : 60 * (float)Math.Sin(since * Math.PI * 2 / 3200));
            return Picture("Aura", "rune", "field", 540, 800, size, size, "ready");
        }

        /// <summary>The light as he steps to the player's side. Beside the glass while there is none.</summary>
        private Element Burst()
        {
            var way = _joined is { } joined ? Math.Min(1, joined / 700) : 1;
            var size = way >= 1 ? 10 : 400 + 1100 * way;
            return Picture("Burst", "light_ring", "field", way >= 1 ? 4000 : 540, 830, size, size, "ready");
        }

        public override void Tapped(string id)
        {
            if (_joined != null) return;
            if (id == "Go" && Shown == "") Desk.Refresh();
            else if (id == "Go") Desk.Open(new ForEverPopUp(Shown, Choose));
            else if (id.StartsWith("Hero/", StringComparison.Ordinal)) Turn(id.Substring(5));
        }

        public override void Swiped(int way)
        {
            var all = Session.Starters;
            if (_joined == null && all.Length > 0) Turn(all[(Array.IndexOf(all, Shown) + way + all.Length) % all.Length]);
        }

        private void Turn(string unit)
        {
            if (unit == Shown) return;
            (_shown, _since) = (unit, 0);
            Page.Draw();
        }

        public override void Tick(float milliseconds)
        {
            _since += milliseconds;
            if (_joined == null) return;
            _joined += milliseconds;
            if (_joined < Greets) return;
            _joined = null;
            Page.Next();
        }

        private void Choose()
        {
            var unit = _shown = Shown;
            Page.Send(new ChooseStarterRequest { RequestId = Guid.NewGuid(), Seen = Session.Seen, Unit = unit }, (s, r) => s.ChooseStarter(r), () => _joined = 0);
        }
    }

    /// <summary>The question before a choice that cannot be taken back.</summary>
    internal sealed class ForEverPopUp : MenuPopUp
    {
        private readonly string _unit;
        private readonly Action _yes;

        public ForEverPopUp(string unit, Action yes) => (_unit, _yes) = (unit, yes);

        public override IEnumerable<Element> Parts()
        {
            yield return Make.Part("Box", "pop-up", "middle", 60, 560, 960, 1000, e => (e.Text, e.Text2) = (Desk.Words.Text(TextIds.StarterAsk, ("hero", Things.Name(Desk.Words, _unit))), Desk.Words.Text(TextIds.StarterAskLine)));
            yield return Make.Part("Asked", "unit-card", "middle", 350, 880, 380, 380, e => (e.Means, e.Art, e.Icon) = (_unit, Things.Face(_unit), Things.ElementOf(Desk.Config, _unit)));
            yield return Make.Part("Close", "second-button", "middle", 110, 1376, 410, 130, e => e.Text = Desk.Words.Text(TextIds.StarterNo));
            yield return Make.Part("Yes", "main-button", "middle", 560, 1376, 410, 130, e => e.Text = Desk.Words.Text(TextIds.StarterYes));
        }

        public override void Tapped(string id)
        {
            if (id != "Close" && id != "Yes") return;
            Desk.Close(this);
            if (id == "Yes") _yes();
        }
    }
}
