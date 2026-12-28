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
        private const float StaysSeconds = 2.2f, GoesSeconds = .4f, StrikesSeconds = .16f, ComesSeconds = .12f, ThereSeconds = .04f, LinkSeconds = .3f;

        /// <summary>The second Arts, and how much larger each one more is, up to the largest.</summary>
        private const float Smallest = .84f, Grows = .07f, Largest = 1.05f;

        // At the size of one: how much larger the number comes, how far the words come from, what is beside and between them.
        private const float Strikes = .4f, From = 24, Between = 24, Beside = 36, Glow = 30, Edge = 8, High = 128;

        // Downward from the middle of its place. The title stands on the upper edge of the plate, as the words of the cards on theirs, then the links, then what it gives.
        private const float TitleAt = -56, TitleHigh = 42, LinksAt = -16, BonusAt = 26, BonusHigh = 46, PlateBottom = 64, NumberAt = 6;

        // A chain seen from the side: one link flat, the next one on its edge.
        private const float LinkWide = 50, LinkHigh = 38, LinkStep = 62, JointWide = 32, JointHigh = 14;
        private const int MostLinks = 6;

        // The stamp behind the largest bonus.
        private const float StampHigh = 42, StampBeside = 16, StampAfter = 14;

        /// <summary>A cut-in that hides so much of its place: it waits until that is gone.</summary>
        private const float Hidden = .3f;

        /// <summary>No more Arts than that are between their beginning and their first blow at once.</summary>
        private const int MostWaiting = 16;

        private readonly (int Serial, int Unit, long Links, long Bonus, int Order)[] _waiting = new (int, int, long, long, int)[MostWaiting];
        private readonly string _title, _mostText;
        private readonly FightWords _words;
        private readonly Func<string, string, float> _width;
        private readonly List<Box> _places = new List<Box>();
        private Group _band = null!, _chain = null!, _count = null!, _said = null!;
        private readonly Mark[] _links = new Mark[MostLinks], _empty = new Mark[MostLinks], _bright = new Mark[MostLinks], _joints = new Mark[MostLinks - 1];
        private readonly int _slots;
        private readonly FlowRules _rules;
        private Mark _flame = null!, _plate = null!, _rim = null!, _stamp = null!, _most = null!, _number = null!, _titleMark = null!, _bonusMark = null!;
        private Box _place;
        private string _bonusText = "";
        private long _arts;
        private int _order, _shownOrder;
        private float _age = float.PositiveInfinity, _since, _wide, _numberWide, _wordsWide, _bonusWide, _mostWide, _scale;
        private bool _isMissing, _isMost, _isFitted, _isNew, _isMore, _shines;

        internal ChainPanel(FightWords words, Func<string, string, float> width, FlowRules rules)
        {
            (_words, _width, _title, _mostText, _rules) = (words, width, words[TextIds.Chain], words[TextIds.ChainMost], rules);
            // As many as it takes to the largest bonus. More Arts keep it, and light no more.
            _slots = rules.ArtsChainStepBp <= 0 ? 2 : Math.Min(MostLinks, 1 + (rules.ArtsChainMaxBp + rules.ArtsChainStepBp - 1) / rules.ArtsChainStepBp);
        }

        /// <summary>It stands there now.</summary>
        public bool IsOn => _age < StaysSeconds;

        /// <summary>Where nothing else may lie, for it is seen there now. Null: it is not.</summary>
        internal Box? Taken { get; private set; }

        /// <param name="rows">So far down it may go when its own place is taken: the field over the feet.</param>
        internal void Fit(Sheet sheet, Element element, Box place, float rows, params Box[] taken)
        {
            _band = sheet.Add("Chain/Band", place);
            _flame = _band.Picture("", place, "band", "support");
            Mark Pill(Group group, string name, string tint)
            {
                var isPainted = sheet.Look.Has("pill-" + tint); // with its gold edge, in its own colors, if this look has it
                return group.Picture(name, place, isPainted ? "pill-" + tint : "pill", isPainted ? "sign" : tint);
            }
            _plate = Pill(_band, "/Plate", "well");
            _rim = _band.Picture("/Rim", place, "edge_chosen", "ready");
            _count = sheet.Add("Chain/Count", place);
            _number = _count.Word("/Number", place, element.Role ?? "battle");
            _said = sheet.Add("Chain/Words", place);
            _titleMark = _said.Word("/Title", place, "button", "left", _title);
            _bonusMark = _said.Word("/Bonus", place, "section", "left");
            _bonusMark.WordColor = "new";
            _stamp = _said.Picture("/Stamp", place, "ribbon", "danger");
            _most = _said.Word("/Most", place, "label", "center", _mostText);
            _chain = sheet.Add("Chain/Links", place);
            for (var i = 0; i < MostLinks; i++)
            {
                _empty[i] = Pill(_chain, "/Empty " + (i + 1), "well");
                _links[i] = Pill(_chain, "/Link " + (i + 1), "chosen");
                _bright[i] = _chain.Picture("/Bright " + (i + 1), place, "pill", "crystal");
            }
            for (var i = 0; i < MostLinks - 1; i++) _joints[i] = _chain.Picture("/Joint " + (i + 1), place, "pill", "ready");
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
            Taken = null;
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
                        Strike(e.ActionSerial);
                        break;
                    case BattleEventType.ActionFinished: // it struck nobody
                        Strike(e.ActionSerial);
                        break;
                    case BattleEventType.ActionCancelled:
                        Take(e.ActionSerial);
                        break;
                }
            }
            // Who only helps has no blow: his link counts when his help comes.
            for (var i = 0; i < MostWaiting; i++)
            {
                if (_waiting[i].Order == 0) continue;
                var unit = units[_waiting[i].Unit];
                if (unit.Action.Serial == _waiting[i].Serial && unit.Action.EffectsDone && unit.RunningAction is { } action && action.Hits.Length == 0) Strike(_waiting[i].Serial);
            }
        }

        /// <summary>The same for a tick that nobody sees: what stood there is older than the fight now, and what is said next must be right.</summary>
        internal void Miss(EventLog events, IReadOnlyList<UnitState> units)
        {
            _isMissing = true;
            Read(events, units);
            _isMissing = false;
            _age = float.PositiveInfinity;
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

        private void Strike(int serial)
        {
            var link = Take(serial);
            if (link.Order <= _shownOrder) return; // none, or a slower one that a later link has overtaken
            _shownOrder = link.Order;
            if (_isMissing) return;
            if (IsOn) _isMore = true;
            else (_since, _isNew) = (0, true);
            // The first Arts is none of the links, and still the first of the Arts.
            (_arts, _age) = (link.Links + 1, 0);
            _isMost = link.Bonus >= _rules.ArtsChainMaxBp;
            _bonusText = _words.Table.Text(TextIds.ChainBonus, ("percent", EffectWords.Percent(link.Bonus)));
            if (_isFitted) Paint();
        }

        /// <summary>What it says, and how wide that is.</summary>
        private void Paint()
        {
            _number.Say(_arts);
            _bonusMark.Say(_bonusText);
            _numberWide = _width(_number.Text, _number.Role);
            (_bonusWide, _mostWide) = (_width(_bonusText, _bonusMark.Role), _width(_mostText, _most.Role) + 2 * StampBeside);
            _stamp.On = _most.On = _isMost;
            _rim.On = _isMost;
            var links = Math.Max(_slots, Math.Min(MostLinks, _arts));
            _wordsWide = Math.Max(Math.Max(_width(_title, _titleMark.Role), LinkWide + (links - 1) * LinkStep), _bonusWide + (_isMost ? StampAfter + _mostWide : 0));
            _wide = _numberWide + Between + _wordsWide;
            _scale = Math.Min(Math.Min(Largest, Smallest + Grows * (_arts - 2)), _places[0].Width / (_wide + 2 * (Beside + Glow)));
        }

        /// <param name="tags">With their bars, already where they are in this picture.</param>
        /// <param name="calm">1, or less when the player wants no flashes.</param>
        internal void Draw(float seconds, IReadOnlyList<EnemyTag> tags, FlashGuard guard, LightGate gate, float calm)
        {
            // Under a cut-in nobody would see it strike. Then it waits, and strikes when that goes.
            var isOn = IsOn && gate.Hides(LightSheet.CutIn, Light(_place)) < Hidden;
            _count.On = _said.On = isOn;
            if (!isOn)
            {
                Taken = null;
                _band.On = _chain.On = false;
                return;
            }
            if (_isNew || _isMore || !IsFree(_place, tags))
            {
                var place = _place;
                _place = Free(tags); // with each link again in its own place, if that is free by then
                if (_isNew || !_shines || !place.Equals(_place)) _shines = guard.AskHere(Light(_place), StaysSeconds - _age);
                else if (_isMore) guard.Change(Light(_place), StaysSeconds); // it stays longer, and goes then
                _isNew = _isMore = false;
            }
            Taken = Room(_place);

            float comes = Soft(_since / ComesSeconds), strikes = 1 - Soft(_age / StrikesSeconds), goes = Part((StaysSeconds - _age) / GoesSeconds);
            var there = .55f + .45f * goes; // small rather than thin: its dark rim must hold to the end, as that of the numbers
            float left = _place.MiddleX - _wide / 2, y = _place.MiddleY, size = _scale * there;
            float Across(float x) => _place.MiddleX + (x - _place.MiddleX) * size;

            // The number strikes from above: it is larger upward and to the left only, for below it is the ring, and at the right are the words.
            var more = size * Strikes * strikes;
            var aside = Math.Min(_numberWide / 2 * more, Math.Max(0, Across(left) - _numberWide / 2 * more - _place.X));
            Lay(_count, _number, new Box(left, y - High / 2, _numberWide, High), Across(left + _numberWide / 2) - aside, y + NumberAt * size - High / 2 * more, size + more);
            var words = left + _numberWide + Between;
            var middle = Across(words + _wordsWide / 2) + From * (1 - comes) * _scale;
            _said.X = middle - _said.Box.MiddleX;
            _said.Y = y - _said.Box.MiddleY;
            _said.Scale = size;
            float saidX = _said.Box.MiddleX - _wordsWide / 2, saidY = _said.Box.MiddleY;
            _titleMark.Box = new Box(saidX, saidY + TitleAt - TitleHigh / 2, _wordsWide, TitleHigh);
            _bonusMark.Box = new Box(saidX, saidY + BonusAt - BonusHigh / 2, _bonusWide, BonusHigh);
            _stamp.Box = new Box(_bonusMark.Box.Right + StampAfter, _bonusMark.Box.MiddleY - StampHigh / 2, _mostWide, StampHigh);
            _most.Box = _stamp.Box.Grown(-3);
            _count.Alpha = .75f + .25f * goes;
            _said.Alpha = Part(_since / ThereSeconds) * _count.Alpha;

            _band.On = _shines;
            _band.Alpha = Math.Min(Part(_since / ThereSeconds), Part(2 * goes));
            _flame.Alpha = .6f * calm;
            float wide = (_wide + 2 * Beside) * size, glow = Glow * size, top = y + TitleAt * size, high = (PlateBottom - TitleAt) * size;
            _plate.Box = new Box(_place.MiddleX - wide / 2, top, wide, high);
            _rim.Box = _plate.Box.Grown((3 + 7 * strikes) * size); // at the largest bonus each blow goes through its rim
            _flame.Box = new Box(_plate.Box.X - glow, top, wide + 2 * glow, high + 6 * size);
            Links(Across(words), y + LinksAt * size, size, _scale, 1 - goes);

            _age += seconds;
            _since += seconds;
        }

        /// <summary>
        /// One gold link for each Arts, the newest one just closing, and empty ones up to the largest bonus. Beyond that each Arts still adds one, a bright one, and when there is no
        /// room for more it makes the next old one bright. At the end the chain breaks: the links fly apart.
        /// </summary>
        private void Links(float x, float y, float size, float whole, float breaks)
        {
            _chain.On = true;
            _chain.Alpha = Part(_since / ThereSeconds) * (1 - breaks * breaks * breaks);
            var all = (int)Math.Max(_slots, Math.Min(MostLinks, _arts));
            var brightened = (int)Math.Min(MostLinks, Math.Max(0, _arts - Math.Max(_slots, MostLinks)));
            var newest = _arts <= Math.Max(_slots, MostLinks) ? _arts - 1 : (_arts - 1 - Math.Max(_slots, MostLinks)) % MostLinks;
            for (var i = 0; i < MostLinks; i++)
            {
                var isThere = i < all;
                var isBright = isThere && i < _arts && (i >= _slots || i < brightened);
                _empty[i].On = isThere && i >= _arts;
                _links[i].On = isThere && i < _arts && !isBright;
                _bright[i].On = isBright;
                var larger = whole * (1 + (i == newest ? .6f * (1 - Soft(_age / LinkSeconds)) : 0));
                float middleX = x + (LinkWide / 2 + i * LinkStep + (i - (all - 1) / 2f) * 44 * breaks) * whole, middleY = y - (i % 2 == 0 ? 80 : 44) * breaks * whole;
                middleX = Math.Min(_place.Right - LinkWide / 2 * larger, Math.Max(_place.X + LinkWide / 2 * larger, middleX)); // not over a button
                _empty[i].Box = _links[i].Box = _bright[i].Box = new Box(middleX - LinkWide * larger / 2, middleY - LinkHigh * larger / 2, LinkWide * larger, LinkHigh * larger);
                if (i == MostLinks - 1) continue;
                _joints[i].On = i < all - 1 && breaks == 0;
                _joints[i].Tint = i + 1 < _arts ? "ready" : "off";
                _joints[i].Box = new Box(x + (LinkWide / 2 + i * LinkStep + (LinkStep - JointWide) / 2) * size, y - JointHigh / 2 * size, JointWide * size, JointHigh * size);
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
