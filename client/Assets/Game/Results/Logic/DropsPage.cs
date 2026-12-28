using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.App;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.Results
{
    /// <summary>The second page: closed chests land one after the other and open into what dropped, below them the Luck bonus and what the player holds now.</summary>
    public sealed class DropsPage : EndPage
    {
        /// <summary>After the page has come in: the first chest falls, each next one a little later, and then they open.</summary>
        public const float FirstMs = 600, EachMs = 90, FallMs = 260, StandMs = 1200;

        private const int Row = 5;
        private const float Step = 184, Tile = 168, Fall = 90;

        private readonly StageLoot _loot;
        private readonly int _chests;
        private float _time;
        private bool _open;

        public DropsPage(FightResult fight, FinishBattleReply reply) : base(fight)
        {
            _loot = reply.Loot ?? new StageLoot();
            _chests = Math.Max(Fit(_loot.Own, 3).Length, Fit(_loot.Luck, 2).Length);
            _open = _chests == 0;
        }

        private float OpensAt => FirstMs + (_chests - 1) * EachMs + FallMs + StandMs;

        /// <summary>So many chests stand on the ground, of the longer row.</summary>
        private int Fallen => Math.Max(0, Math.Min(_chests, 1 + (int)Math.Floor((_time - FirstMs - FallMs) / EachMs)));

        public override Task LoadAsync() => LoadConfigAsync();

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            yield return Place(false);
            // The name makes room for the button that goes on with this stage or the next.
            var keeps = Desk.Player.Loaded && Quests.ByItself.IsOffered(Desk);
            foreach (var e in Strip("Stage", 392, 60, Quests.Stages.Name(Desk, Fight.Stage), x: keeps ? 10 : 150)) yield return e;
            if (keeps) yield return Make.Part("Keep", "second-button", "top", 744, 374, 320, 96, e => (e.Icon, e.Text) = ("auto", words.Text(Quests.TextIds.KeepGoing)));
            foreach (var e in Things("Drop", TextIds.Drops, TextIds.DropsNone, 520, _loot.Own, 3)) yield return e;
            foreach (var e in Things("Luck", TextIds.Luck, TextIds.LuckNone, 1168, _loot.Luck, 2)) yield return e;
            // A tap up here ends the show. The buttons at the foot work all the time.
            if (!_open) yield return Make.Part(Anywhere + "/Up", "art", "top", 0, 600, 1, 1, e => (e.Art, e.HitNumbers) = ("line", new[] { 0f, 500, 1080, 1050 }));
            foreach (var e in Totals()) yield return e;
            foreach (var e in Buttons()) yield return e;
        }

        public override void Tick(float milliseconds)
        {
            if (_open) return;
            var down = Fallen;
            _time += milliseconds;
            if (Fallen > down) Cues.Say(Cue.Chest);
            _open = _time >= OpensAt;
            if (_open) Cues.Say(Cue.ChestOpen);
            Show();
        }

        public override void Tapped(string id)
        {
            if (id == Anywhere + "/Up")
            {
                _open = true;
                Cues.Say(Cue.ChestOpen);
                Show();
            }
            else if (id == "Keep") AskToKeepGoing(Fight.Stage, Fight.Team);
            else if (id.StartsWith("Drop/", StringComparison.Ordinal)) Tell(_loot.Own, 3, id);
            else if (id.StartsWith("Luck/", StringComparison.Ordinal)) Tell(_loot.Luck, 2, id);
            else base.Tapped(id);
        }

        /// <summary>Pictures alone do not say what a thing is.</summary>
        private void Tell(DropThing[] things, int rows, string id)
        {
            var thing = Fit(things, rows)[int.Parse(id.Substring(5))];
            Desk.Open(new MessagePopUp(Game.Menu.Things.Name(Desk.Words, thing.Id), Desk.Words.Text(TextIds.Count, ("count", Written.Number(thing.Count))), Desk.Words.Text(Menu.TextIds.Close)));
        }

        private IEnumerable<Element> Things(string id, string title, string none, float y, DropThing[] all, int rows)
        {
            foreach (var e in Strip(id, y, 68, Desk.Words.Text(title), "section")) yield return e;
            var things = Fit(all, rows);
            if (things.Length == 0) yield return Make.Text(id + "/None", "top", 90, y + 100, 900, 60, Desk.Words.Text(none), "quiet", "center");
            for (var i = 0; i < things.Length; i++)
            {
                var (x, top) = (88 + Step * (i % Row), y + 88 + Step * (i / Row));
                var thing = things[i];
                if (_open)
                    yield return Make.Part(id + "/" + i, "item-card", "top", x, top, Tile, Tile, e =>
                        (e.Icon, e.Tint, e.Text) = (Game.Menu.Things.Icon(thing.Id), Game.Menu.Things.Tint(thing.Id), Desk.Words.Text(TextIds.Count, ("count", Written.Number(thing.Count)))));
                else
                {
                    var way = Math.Min(1, Math.Max(0, (_time - FirstMs - i * EachMs) / FallMs));
                    if (way > 0) yield return Make.Part(id + "/Chest " + i, "art", "top", x + 28, top + 40 - Fall * (1 - way * way), 112, 112, e => (e.Art, e.Tint) = ("icon_chest", "support"));
                }
            }
        }

        /// <summary>What the player holds of each thing that is counted: before the chests open without what is in them.</summary>
        private IEnumerable<Element> Totals()
        {
            yield return Make.Part("Total/Band", "panel", "bottom", 10, 1893, 1060, 172);
            yield return Make.Part("Total", "name-plate", "bottom", 40, 1934, 226, 90, e => (e.Text, e.Role, e.Tint) = (Desk.Words.Text(TextIds.Total), "section", "title"));
            var counted = _loot.Own.Concat(_loot.Luck).Where(t => t.Kind == DropKind.Currency || t.Kind == DropKind.Material).GroupBy(t => t.Id).Take(5).ToArray();
            for (var i = 0; i < counted.Length; i++)
            {
                var (thing, x) = (counted[i].Key, 290 + 154 * i);
                var now = Desk.Player.Count(thing) - (_open ? 0 : counted[i].Sum(t => (long)t.Count));
                yield return Make.Part("Total/" + thing + "/Icon", "art", "bottom", x + 34, 1908, 84, 84, e => (e.Art, e.Tint) = ("icon_" + Game.Menu.Things.Icon(thing), Game.Menu.Things.Tint(thing)));
                yield return Make.Text("Total/" + thing, "bottom", x, 1996, 152, 50, Desk.Words.Text(TextIds.Count, ("count", Written.Number(Math.Max(0, now), 100_000))), "number", "center");
            }
        }

        /// <summary>As the server gave them, one picture each. More than there is room for: the same ones together.</summary>
        private static DropThing[] Fit(DropThing[] things, int rows)
        {
            things = things.Where(t => t.Kind != DropKind.Nothing).ToArray();
            return things.Length <= rows * Row ? things : things.GroupBy(t => (t.Kind, t.Id)).Select(g => new DropThing { Kind = g.Key.Kind, Id = g.Key.Id, Count = g.Sum(t => t.Count) }).Take(rows * Row).ToArray();
        }
    }
}
