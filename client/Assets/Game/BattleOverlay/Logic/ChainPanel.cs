using System;
using System.Collections.Generic;
using System.Globalization;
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

        /// <summary>The number at the second Arts, and how much larger it is with each one more, up to the largest. What is beside it stands still.</summary>
        private const float Smallest = .87f, Grows = .02f, Largest = .99f;

        // At the size of one: how much larger the number comes, how far the words come from, what is beside and between them, how far the light goes beyond the frame.
        private const float Strikes = .4f, From = 24, Between = 22, Beside = 38, GlowAside = 20, GlowOver = 12, Edge = 8, High = 128;

        // Up and down from the middle of its place, which is that of the Menu button. Two rows, so that the ring below it has air: the name with the links, and what they give.
        private const float RowAt = -26, TitleHigh = 44, BonusAt = 22, BonusHigh = 50, PlateHigh = 124, NumberAt = 3;

        /// <summary>At the largest bonus its frame is the thick one, and so much larger. With each blow a little more for a moment.</summary>
        private const float MostLarger = 6, FrameStrikes = 5;

        // A chain seen from the side: one link flat, the next one on its edge.
        private const float LinkWide = 64, LinkHigh = 48, LinkStep = 74, JointWide = 32, JointHigh = 20, LinksAfter = 22, Loose = 3, Falls = 4;
        private const int MostPlaces = 5, MostMeasured = 50;
        private const string Closed = "chain_link", Hollow = "chain_link_off", Broken = "chain_link_open", Joint = "chain_joint", HollowJoint = "chain_joint_off";

        // The gold plate behind the word for the largest bonus.
        private const float StampHigh = 54, StampBeside = 28, StampAfter = 14;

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
        private readonly Mark[] _links = new Mark[MostPlaces], _joints = new Mark[MostPlaces - 1];
        private readonly int _slots; // links in the row
        private readonly FlowRules _rules;
        private Mark _flame = null!, _plate = null!, _stamp = null!, _most = null!, _number = null!, _titleMark = null!, _bonusMark = null!;
        private Box _place;
        private string _bonusText = "", _frame = "", _mostFrame = "", _mostPlate = "", _darkPlate = "";
        private long _arts;
        private int _lit, _newest; // links that are closed, and the first of them that closes now
        private int _order, _shownOrder;
        private float _age = float.PositiveInfinity, _since, _wide, _numberWide, _seat, _digitWide, _titleWide, _wordsWide, _bonusWide, _bonusMost, _mostWide, _scale, _large;
        private bool _isMissing, _isMost, _isFitted, _isNew, _isMore, _shines;

        internal ChainPanel(FightWords words, Func<string, string, float> width, FlowRules rules)
        {
            (_words, _width, _title, _mostText, _rules) = (words, width, words[TextIds.Chain], words[TextIds.ChainMost], rules);
            // As many as the bonus has steps. When all are closed there is no more to get, and further Arts change only the number.
            _slots = Math.Min(MostPlaces, Steps());
        }

        /// <summary>It stands there now.</summary>
        public bool IsOn => _age < StaysSeconds;

        /// <summary>Where nothing else may lie, for it is seen there now. Null: it is not.</summary>
        public Box? Taken { get; private set; }

        /// <param name="rows">So far down it may go when its own place is taken: the field over the feet.</param>
        internal void Fit(Sheet sheet, Element element, Box place, float rows, params Box[] taken)
        {
            _band = sheet.Add("Chain/Band", place);
            _flame = _band.Picture("/Glow", place, "chain_glow", "support");
            // The frame of the Menu button beside it, on the dark of the panels: the same metal and quieter. The one of the pop-ups is a third thicker.
            string Frame(string name, string tint) => sheet.Look.Has(name + "-" + tint) ? name + "-" + tint : name;
            (_frame, _mostFrame) = (Frame("panel", "panel"), Frame("popup", "raised"));
            _plate = _band.Picture("/Plate", place, _frame, "sign");
            _count = sheet.Add("Chain/Count", place);
            _number = _count.Word("/Number", place, element.Role ?? "battle");
            _digitWide = 0;
            for (var digit = 0; digit < 10; digit++) _digitWide = Math.Max(_digitWide, _width(digit.ToString(CultureInfo.InvariantCulture), _number.Role));
            _said = sheet.Add("Chain/Words", place);
            _titleMark = _said.Word("/Title", place, "button", "left", _title); // as the word on the button
            _bonusMark = _said.Word("/Bonus", place, "section", "left");
            _bonusMark.WordColor = "new";
            _bonusMost = 0;
            for (var i = 1; i <= Math.Min(Steps(), MostMeasured); i++) _bonusMost = Math.Max(_bonusMost, _width(Bonus(Math.Min(_rules.ArtsChainMaxBp, (long)i * _rules.ArtsChainStepBp)), _bonusMark.Role));
            (_mostPlate, _darkPlate) = (Frame("pill", "chosen"), Frame("pill", "well"));
            _stamp = _said.Picture("/Stamp", place, _darkPlate, "sign");
            _most = _said.Word("/Most", place, "button", "center", _mostText);
            _chain = sheet.Add("Chain/Links", place);
            for (var i = 0; i < MostPlaces; i++) _links[i] = _chain.Picture("/Link " + (i + 1), place, Hollow, "sign");
            for (var i = 0; i < MostPlaces - 1; i++) _joints[i] = _chain.Picture("/Joint " + (i + 1), place, HollowJoint, "sign");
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
            var lit = _isMost ? _slots : Math.Min(_slots - 1, Math.Max(1, Steps(link.Bonus)));
            (_newest, _lit) = (_since == 0 ? 0 : _lit, lit);
            _bonusText = Bonus(link.Bonus);
            if (_isFitted) Paint();
        }

        private string Bonus(long bp) => _words.Table.Text(TextIds.ChainBonus, ("percent", EffectWords.Percent(bp)));

        /// <summary>How many steps the bonus has.</summary>
        private int Steps() => _rules.ArtsChainStepBp <= 0 ? 1 : Math.Max(1, (_rules.ArtsChainMaxBp + _rules.ArtsChainStepBp - 1) / _rules.ArtsChainStepBp);

        /// <summary>How many places so much is worth: one for each step, or in proportion when there are more steps than places.</summary>
        private int Steps(long bonus) => (int)(bonus * _slots / Math.Max(1, Math.Max(_rules.ArtsChainMaxBp, (long)_slots * _rules.ArtsChainStepBp)));

        /// <summary>What it says, and how wide that is.</summary>
        private void Paint()
        {
            _number.Say(_arts);
            _bonusMark.Say(_bonusText);
            _numberWide = _width(_number.Text, _number.Role);
            (_bonusWide, _mostWide) = (_width(_bonusText, _bonusMark.Role), _width(_mostText, _most.Role) + 2 * StampBeside);
            _plate.Picture = _isMost ? _mostFrame : _frame;
            _titleWide = _width(_title, _titleMark.Role);
            _wordsWide = Math.Max(_titleWide + LinksAfter + RowWide, Math.Max(_bonusWide, _bonusMost) + StampAfter + _mostWide); // with the place for the widest bonus and for MAX from the beginning
            _seat = Math.Max(_numberWide, _digitWide * (_arts < 10 ? 1 : _arts < 100 ? 2 : 3)) * Largest;
            _wide = _seat + Between + _wordsWide;
            _scale = Math.Min(1, _places[0].Width / (_wide + 2 * (Beside + MostLarger + FrameStrikes + GlowAside)));
            _large = Math.Min(Largest, Smallest + Grows * (_arts - 2));
        }

        private float RowWide => LinkWide + (_slots - 1) * LinkStep;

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
            var there = .4f + .6f * goes; // small rather than thin: its dark rim must hold to the end, as that of the numbers
            float left = _place.MiddleX - _wide / 2, y = _place.MiddleY, size = _scale * there;
            float Across(float x) => _place.MiddleX + (x - _place.MiddleX) * size;

            // The number strikes from above: it is larger upward and to the left only, for below it is the ring, and at the right are the words.
            float large = size * _large, more = large * Strikes * strikes, middleOfSeat = Across(left + _seat / 2);
            var aside = Math.Min(_numberWide / 2 * more, Math.Max(0, middleOfSeat - _numberWide / 2 * (large + more) - _place.X));
            Lay(_count, _number, new Box(left, y - High / 2, _numberWide, High), middleOfSeat - aside, y + NumberAt * size - High / 2 * more, large + more);
            var words = left + _seat + Between;
            var middle = Across(words + _wordsWide / 2) + From * (1 - comes) * _scale;
            _said.X = middle - _said.Box.MiddleX;
            _said.Y = y - _said.Box.MiddleY;
            _said.Scale = size;
            float saidX = _said.Box.MiddleX - _wordsWide / 2, saidY = _said.Box.MiddleY;
            _titleMark.Box = new Box(saidX, saidY + RowAt - TitleHigh / 2, _titleWide, TitleHigh);
            _bonusMark.Box = new Box(saidX, saidY + BonusAt - BonusHigh / 2, _bonusWide, BonusHigh);
            _stamp.Box = new Box(_bonusMark.Box.Right + StampAfter, _bonusMark.Box.MiddleY - StampHigh / 2, _mostWide, StampHigh);
            _most.Box = _stamp.Box.Grown(-2);
            // Before there is a MAX, its place is a dark one. When the chain is over it is no longer the most.
            _most.On = _isMost && goes >= 1;
            _stamp.On = goes >= 1;
            _stamp.Picture = _isMost ? _mostPlate : _darkPlate;
            _stamp.Alpha = _isMost ? 1 : .38f;
            _count.Alpha = .75f + .25f * goes;
            _said.Alpha = Part(_since / ThereSeconds) * _count.Alpha;

            _band.On = _shines;
            _band.Alpha = Part(_since / ThereSeconds); // to the end nothing behind it shows through its words
            _flame.Alpha = Math.Min(1, .5f + .1f * (_arts - 2)) * calm; // it glows more with every one
            var larger = _isMost ? MostLarger + FrameStrikes * strikes : 0; // at the largest bonus each blow goes through its frame
            float wide = (_wide + 2 * (Beside + larger)) * size, high = (PlateHigh + 2 * larger) * size;
            _plate.Box = new Box(_place.MiddleX - wide / 2, y - high / 2, wide, high);
            _flame.Box = new Box(_plate.Box.X - GlowAside * size, _plate.Box.Y - GlowOver * size, wide + 2 * GlowAside * size, high + 2 * GlowOver * size);
            Links(Across(words + _wordsWide - RowWide), y + RowAt * size, size, 1 - goes);

            _age += seconds;
            _since += seconds;
        }

        /// <summary>
        /// A gold link with a crystal for each step of the bonus, the newest one just closing, and iron ones without for what is still to come. At the end the chain breaks: the crystals
        /// are gone, the links it had are open and fall a little, and all of it stays on the plate.
        /// </summary>
        private void Links(float x, float y, float size, float breaks)
        {
            _chain.On = true;
            _chain.Alpha = _band.Alpha;
            var closes = .35f * (1 - Soft(_age / LinkSeconds));
            for (var i = 0; i < MostPlaces; i++)
            {
                var isLit = i < _lit && breaks == 0;
                _links[i].On = i < _slots;
                _links[i].Picture = isLit ? Closed : i < _lit ? Broken : Hollow;
                var larger = size * (isLit && i >= _newest ? 1 + closes : 1);
                float middleX = x + (LinkWide / 2 + i * LinkStep + (i - (_slots - 1) / 2f) * Loose * breaks) * size;
                var falls = i < _lit && breaks > 0 ? (i % 2 == 0 ? Falls : -Falls) * breaks * size : 0;
                _links[i].Box = new Box(middleX - LinkWide * larger / 2, y + falls - LinkHigh * larger / 2, LinkWide * larger, LinkHigh * larger);
                if (i == MostPlaces - 1) continue;
                _joints[i].On = i < _slots - 1 && breaks == 0;
                _joints[i].Picture = i + 1 < _lit ? Joint : HollowJoint;
                _joints[i].Box = new Box(x + (LinkWide / 2 + (i + .5f) * LinkStep - JointWide / 2) * size, y - JointHigh / 2 * size, JointWide * size, JointHigh * size);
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
