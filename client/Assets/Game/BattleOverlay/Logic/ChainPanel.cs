using System;
using System.Collections.Generic;
using Game.BattleView;
using Game.Sim;
using Game.UiKit;
using Element = Game.UiKit.Element;

namespace Game.BattleOverlay
{
    /// <summary>
    /// The Arts Chain, counted loudly (spec 13.2, add-on 6.6): how many Arts of different players hang together, and by how much this blow is harder. It strikes
    /// with the first blow of each link, is larger with every one and goes. For everybody in the fight, whoever did it.
    /// It stands in the middle of the upper edge, between the two buttons and over the ring of the next blow. When a head with its bar comes there, it stands elsewhere.
    /// </summary>
    public sealed class ChainPanel
    {
        private const float StaysSeconds = 2.2f, GoesSeconds = .2f, StrikesSeconds = .16f, ComesSeconds = .12f, ThereSeconds = .05f, LinkSeconds = .3f;

        /// <summary>The second Arts, and how much larger each one more is, up to the largest.</summary>
        private const float Smallest = .8f, Grows = .1f, Largest = 1.1f;

        // At the size of one: how much larger the number comes, how far the words come from, what is beside and between them, how high the number and the plate are.
        private const float Strikes = .4f, From = 46, Between = 22, Beside = 38, Glow = 34, Edge = 8, High = 128, PlateHigh = 126;

        // The links over the upper edge of the plate.
        private const float LinkWide = 60, LinkHigh = 34, LinkStep = 46, Down = 5;
        private const int MostLinks = 6;

        /// <summary>No more Arts than that are between their beginning and their first blow at once.</summary>
        private const int MostWaiting = 16;

        private readonly (int Serial, int Unit, long Links, long Bonus, int Order)[] _waiting = new (int, int, long, long, int)[MostWaiting];
        private readonly string _title;
        private readonly FightWords _words;
        private readonly Func<string, string, float> _width;
        private readonly List<Box> _places = new List<Box>();
        private Group _band = null!, _chain = null!, _count = null!, _said = null!;
        private readonly Mark[] _links = new Mark[MostLinks];
        private readonly int _slots;
        private readonly FlowRules _rules;
        private Mark _flame = null!, _plate = null!, _number = null!, _titleMark = null!, _bonusMark = null!;
        private Box _place;
        private string _bonusText = "";
        private long _arts;
        private int _order, _shownOrder;
        private float _age = float.PositiveInfinity, _since, _wide, _numberWide, _wordsWide, _scale;
        private bool _isFitted, _isNew, _isMore, _shines;

        internal ChainPanel(FightWords words, Func<string, string, float> width, FlowRules rules)
        {
            (_words, _width, _title, _rules) = (words, width, words[TextIds.Chain], rules);
            // As many as it takes to the largest bonus. More Arts keep it, and light no more.
            _slots = rules.ArtsChainStepBp <= 0 ? 2 : Math.Min(MostLinks, 1 + (rules.ArtsChainMaxBp + rules.ArtsChainStepBp - 1) / rules.ArtsChainStepBp);
        }

        /// <summary>It stands there now.</summary>
        public bool IsOn => _age < StaysSeconds;

        /// <param name="rows">So far down it may go when its own place is taken: the field over the feet.</param>
        internal void Fit(Sheet sheet, Element element, Box place, float rows, params Box[] taken)
        {
            _band = sheet.Add("Chain/Band", place);
            _flame = _band.Picture("", place, "band", "support");
            var isGold = sheet.Look.Has("pill-well"); // the painted one with its gold edge, if this look has it
            _plate = _band.Picture("/Plate", place, isGold ? "pill-well" : "pill", isGold ? "" : "well");
            _chain = sheet.Add("Chain/Links", place);
            for (var i = 0; i < MostLinks; i++) _links[i] = _chain.Picture("/Link " + (i + 1), place, "edge_chosen", "off");
            _count = sheet.Add("Chain/Count", place);
            _number = _count.Word("/Number", place, element.Role ?? "battle");
            _said = sheet.Add("Chain/Words", place);
            _titleMark = _said.Word("/Title", place, "section", "left", _title);
            _bonusMark = _said.Word("/Bonus", place, "button", "left");
            _bonusMark.WordColor = "new";
            // Its own place, and then all others from the top down, first in the middle.
            _places.Clear();
            _places.Add(place);
            var glass = sheet.Glass.Width;
            for (var y = place.Y; y + place.Height <= rows; y += 40)
                foreach (var x in new[] { place.X, Edge, glass - Edge - place.Width })
                {
                    var at = new Box(x, y, place.Width, place.Height);
                    if (Array.TrueForAll(taken, t => t.Within(Room(at)) == null)) _places.Add(at);
                }
            _place = place;
            _isFitted = true;
            _isNew = IsOn;
            _band.On = _chain.On = _count.On = _said.On = false;
            if (IsOn) Paint();
        }

        /// <summary>After each tick of the sim.</summary>
        internal void Read(EventLog events, IReadOnlyList<UnitState> units)
        {
            for (var i = 0; i < events.Count; i++)
            {
                var e = events[i];
                switch (e.Type)
                {
                    case BattleEventType.ArtsChained:
                        _order++;
                        _waiting[_order % MostWaiting] = (e.ActionSerial, e.Source, e.Amount, e.Extra, _order);
                        break;
                    case BattleEventType.Hit:
                        Strike(e.ActionSerial, true);
                        break;
                    case BattleEventType.ActionFinished: // it struck nobody
                        Strike(e.ActionSerial, false);
                        break;
                    case BattleEventType.ActionCancelled:
                        Take(e.ActionSerial);
                        break;
                }
            }
            // Who only helps has no blow: his link counts when his help comes. Nothing of his hits harder, so it tells what the next Arts would get.
            for (var i = 0; i < MostWaiting; i++)
            {
                if (_waiting[i].Order == 0) continue;
                var unit = units[_waiting[i].Unit];
                if (unit.Action.Serial == _waiting[i].Serial && unit.Action.EffectsDone && unit.RunningAction is { } action && action.Hits.Length == 0) Strike(_waiting[i].Serial, false);
            }
        }

        private (int Serial, int Unit, long Links, long Bonus, int Order) Take(int serial)
        {
            for (var i = 0; i < MostWaiting; i++)
            {
                if (_waiting[i].Order == 0 || _waiting[i].Serial != serial) continue;
                var it = _waiting[i];
                _waiting[i] = default;
                return it;
            }
            return default;
        }

        private void Strike(int serial, bool isBlow)
        {
            var link = Take(serial);
            if (link.Order <= _shownOrder) return; // none, or a slower one that a later link has overtaken
            _shownOrder = link.Order;
            if (IsOn) _isMore = true;
            else (_since, _isNew) = (0, true);
            // The first Arts is none of the links, and still the first of the Arts.
            (_arts, _age) = (link.Links + 1, 0);
            var next = Math.Min(_rules.ArtsChainMaxBp, (link.Links + 1) * _rules.ArtsChainStepBp);
            _bonusText = _words.Table.Text(!isBlow ? TextIds.ChainNext : link.Bonus >= _rules.ArtsChainMaxBp ? TextIds.ChainMost : TextIds.ChainBonus, ("percent", EffectWords.Percent(isBlow ? link.Bonus : next)));
            if (_isFitted) Paint();
        }

        /// <summary>What it says, and how wide that is.</summary>
        private void Paint()
        {
            _number.Say(_arts);
            _bonusMark.Say(_bonusText);
            _numberWide = _width(_number.Text, _number.Role);
            _wordsWide = Math.Max(_width(_title, _titleMark.Role), _width(_bonusText, _bonusMark.Role));
            _wide = _numberWide + Between + _wordsWide;
            _scale = Math.Min(Math.Min(Largest, Smallest + Grows * (_arts - 2)), _places[0].Width / (_wide + 2 * (Beside + Glow)));
        }

        /// <param name="tags">With their bars, already where they are in this picture.</param>
        /// <param name="calm">1, or less when the player wants no flashes.</param>
        internal void Draw(float seconds, IReadOnlyList<EnemyTag> tags, FlashGuard guard, float calm)
        {
            var isOn = IsOn;
            _count.On = _said.On = isOn;
            if (!isOn)
            {
                _band.On = _chain.On = false;
                return;
            }
            if (_isNew || _isMore || !IsFree(_place, tags))
            {
                var place = _place;
                if (_isNew || !IsFree(place, tags)) _place = Free(tags);
                if (_isNew || !place.Equals(_place)) _shines = guard.AskHere(Light(_place), StaysSeconds - _age);
                else if (_isMore && _shines) guard.Change(Light(_place), StaysSeconds); // it stays longer, and goes then
                _isNew = _isMore = false;
            }

            float comes = Soft(_since / ComesSeconds), strikes = 1 - Soft(_age / StrikesSeconds), goes = Part((StaysSeconds - _age) / GoesSeconds);
            var there = .55f + .45f * goes; // small rather than thin: its dark rim must hold to the end, as that of the numbers
            float left = _place.MiddleX - _wide / 2, y = _place.MiddleY + Down, size = _scale * there;
            float Across(float x) => _place.MiddleX + (x - _place.MiddleX) * size;

            // The number strikes from above: it is larger upward and to the left only, for below it is the ring, and at the right are the words.
            var more = size * Strikes * strikes;
            var aside = Math.Min(_numberWide / 2 * more, Math.Max(0, Across(left) - _numberWide / 2 * more - _place.X));
            Lay(_count, _number, new Box(left, y - High / 2, _numberWide, High), Across(left + _numberWide / 2) - aside, y - High / 2 * more, size + more);
            var words = left + _numberWide + Between;
            var middle = Across(words + _wordsWide / 2) + From * (1 - comes) * _scale;
            _said.X = middle - _said.Box.MiddleX;
            _said.Y = y - _said.Box.MiddleY;
            _said.Scale = size;
            _titleMark.Box = new Box(_said.Box.MiddleX - _wordsWide / 2, _said.Box.MiddleY - 50, _wordsWide, 54);
            _bonusMark.Box = new Box(_said.Box.MiddleX - _wordsWide / 2, _said.Box.MiddleY + 6, _wordsWide, 46);
            _count.Alpha = .75f + .25f * goes;
            _said.Alpha = _chain.Alpha = Part(_since / ThereSeconds) * _count.Alpha;

            _band.On = _shines;
            _band.Alpha = Math.Min(Part(_since / ThereSeconds), goes);
            _flame.Alpha = .6f * calm;
            float wide = (_wide + 2 * Beside) * _scale * (.5f + .5f * comes), glow = Glow * _scale, high = PlateHigh * _scale;
            _plate.Box = new Box(_place.MiddleX - wide / 2, y - high / 2, wide, high);
            _flame.Box = new Box(_plate.Box.X - glow, y - high / 2 - 8 * _scale, wide + 2 * glow, high + 16 * _scale);
            Links(y - high / 2 - 5 * _scale, _place.MiddleX);

            _age += seconds;
            _since += seconds;
        }

        /// <summary>One gold link for each Arts, the newest one just closing, and dark ones up to the largest bonus.</summary>
        private void Links(float y, float middle)
        {
            _chain.On = true;
            var from = middle - (_slots - 1) * LinkStep * _scale / 2;
            for (var i = 0; i < MostLinks; i++)
            {
                _links[i].On = i < _slots;
                if (i >= _slots) continue;
                var isLit = i < _arts;
                var size = _scale * (1 + (i == _arts - 1 ? .8f * (1 - Soft(_age / LinkSeconds)) : 0));
                _links[i].Tint = isLit ? "ready" : "off";
                _links[i].Box = new Box(from + i * LinkStep * _scale - LinkWide * size / 2, y - LinkHigh * size / 2, LinkWide * size, LinkHigh * size);
            }
        }

        private static void Lay(Group group, Mark mark, Box box, float middleX, float middleY, float scale)
        {
            mark.Box = new Box(group.Box.MiddleX - box.Width / 2, group.Box.MiddleY - box.Height / 2, box.Width, box.Height);
            (group.X, group.Y, group.Scale) = (middleX - group.Box.MiddleX, middleY - group.Box.MiddleY, scale);
        }

        /// <summary>Its own place if nobody is there, else the highest free one.</summary>
        private Box Free(IReadOnlyList<EnemyTag> tags)
        {
            for (var i = 0; i < _places.Count; i++)
                if (IsFree(_places[i], tags)) return _places[i];
            return _places[0];
        }

        /// <summary>With what the number needs above it in the moment when it strikes.</summary>
        private static Box Room(Box place) => new Box(place.X, place.Y - High * Largest * Strikes, place.Width, place.Height + High * Largest * Strikes);

        private static LightBox Light(Box place) => new LightBox(place.X, place.Y, place.Right, place.Bottom);

        private static bool IsFree(Box place, IReadOnlyList<EnemyTag> tags)
        {
            var room = Room(place);
            for (var i = 0; i < tags.Count; i++)
            {
                var tag = tags[i].Group;
                if (tag.On && tag.Box.Moved(tag.X, tag.Y).Within(room) != null) return false;
            }
            return true;
        }

        private static float Part(float share) => Math.Min(1, Math.Max(0, share));

        private static float Soft(float share)
        {
            share = 1 - Part(share);
            return 1 - share * share * share;
        }
    }
}
