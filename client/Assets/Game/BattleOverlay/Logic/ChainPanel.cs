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
        /// <summary>It stands as long as another Arts can still join, for the rule and not a clock of its own ends a chain. LeastSeconds: a slow blow may come when that is over already.</summary>
        private const float LeastSeconds = 1.2f, GoesSeconds = .7f, StrikesSeconds = .16f, ComesSeconds = .12f, ThereSeconds = .04f, LinkSeconds = .3f;

        /// <summary>The number at the second Arts, and how much larger it is with each one more, up to the largest. What is beside it stands still.</summary>
        private const float Smallest = .92f, Grows = .02f, Largest = 1.03f;

        // At the size of one: how much larger the number comes, how far the words come from, what is beside and between them, how far the light goes beyond the frame.
        private const float Strikes = .6f, From = 24, Between = 18, Beside = 32, GlowAside = 4, GlowOver = 3, Edge = 8, High = 128;

        // Up and down from the middle of its place, which is that of the Menu button. Two rows, so that the ring below it has air: the name with the links, and what they give.
        private const float RowAt = -30, TitleHigh = 44, BonusAt = 15, BonusHigh = 45, PlateHigh = 150, NumberAt = 0;

        /// <summary>At the largest bonus its frame is the thick one, and so much larger. With each blow a little more for a moment.</summary>
        private const float MostLarger = 5, FrameStrikes = 4;

        // A chain seen from the side: one link flat, the next one on its edge.
        private const float LinkWide = 92, LinkHigh = 69, LinkStep = 98, JointWide = 32, JointHigh = 26, LinksAfter = 24, GemSize = 90;

        /// <summary>The links stand over the bar of the time, in the middle of what is left. MAX stands behind the name, so far away from it.</summary>
        private const float LinksUp = 9, MostAfter = 20;

        // The time that is left for another Arts: a line that runs out along the lower edge of the frame, with a clock at its end.
        private const float TimeHigh = 28, TimeAside = 36, TimeRim = 4, ClockSize = 50, ClockOver = 6;

        // At the end the middle one of its links snaps: its halves are so far apart at once, so much farther then, and all of the chain sinks so far.
        private const float HalfWide = 69, Snapped = 6, Parting = 7, Falls = 14;

        // Crystals of the ruins grow on both ends of the frame, higher with each step of the bonus. No button has them.
        private const float CrystalWide = 54, CrystalHigh = 93, CrystalOut = 19;
        private const int MostPlaces = 5, MostMeasured = 50;
        private const string Closed = "chain_link", Hollow = "chain_link_off", LeftOver = "chain_gray_left", RightOver = "chain_gray_right", Joint = "chain_joint", HollowJoint = "chain_joint_off";

        // The gold plate behind the word for the largest bonus.
        private const float StampHigh = 42, StampBeside = 24;

        /// <summary>So much of its going belongs to the break of the chain, at full size.</summary>
        private const float Snaps = .65f;

        /// <summary>A cut-in that hides so much of its place: it waits until that is gone.</summary>
        private const float Hidden = .3f;

        /// <summary>No more Arts than that are between their beginning and their first blow at once.</summary>
        private const int MostWaiting = 16;

        private readonly (int Serial, int Unit, long Links, long Bonus, int Order)[] _waiting = new (int, int, long, long, int)[MostWaiting];
        private readonly string _title, _mostText, _overText;
        private readonly FightWords _words;
        private readonly Func<string, string, float> _width;
        private readonly List<Box> _places = new List<Box>();
        private Group _band = null!, _chain = null!, _count = null!, _said = null!;
        private readonly Mark[] _links = new Mark[MostPlaces], _joints = new Mark[MostPlaces - 1], _halves = new Mark[2], _gems = new Mark[MostPlaces];
        private readonly int _slots; // links in the row
        private readonly FlowRules _rules;
        private Mark _flame = null!, _plate = null!, _embers = null!, _track = null!, _time = null!, _clock = null!, _leftCrystal = null!, _rightCrystal = null!, _stamp = null!, _most = null!, _number = null!, _titleMark = null!, _bonusMark = null!, _overMark = null!;
        private Box _place;
        private string _bonusText = "", _frame = "", _mostFrame = "";
        private long _arts;
        private int _lit, _newest; // links that are closed, and the first of them that closes now
        private int _order, _shownOrder;
        private int _ticks, _openUntil; // ticks heard, and the last one in which another Arts still joins
        private bool _isUp;
        private float _open; // seconds in which another Arts still joins: from the ticks of the fight, which can run on when nobody sees this
        private float _least, _goes, _over; // seconds that a blow stands in any case, that are left of the break, and that have gone since the fight was over
        private readonly string[] _gemOf = new string[MostPlaces]; // the element of whoever added it
        private float _left, _toldLeft; // seconds until it is gone, and how many of them the guard of all light knows
        private float _age, _since, _wide, _numberWide, _seat, _digitWide, _titleWide, _wordsWide, _bonusWide, _bonusMost, _mostWide, _scale, _large;
        private bool _isMissing, _isMost, _isFitted, _isNew, _isMore, _shines;

        internal ChainPanel(FightWords words, Func<string, string, float> width, FlowRules rules)
        {
            (_words, _width, _title, _mostText, _overText, _rules) = (words, width, words[TextIds.Chain], words[TextIds.ChainMost], words[TextIds.ChainOver], rules);
            // As many as the bonus has steps. When all are closed there is no more to get, and further Arts change only the number.
            _slots = Math.Min(MostPlaces, Steps());
        }

        /// <summary>It stands there now.</summary>
        public bool IsOn => _isUp;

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
            _embers = _band.Picture("/Embers", place, "chain_embers", "sign");
            _track = _band.Picture("/Track", place, "bar", "sign"); // as the bars of the boss
            _time = _band.Picture("/Time", place, "bar_fill", "ready");
            _clock = _band.Picture("/Clock", place, "icon_clock", "sign");
            _leftCrystal = _band.Picture("/Crystal 1", place, "chain_crystal_left", "sign");
            _rightCrystal = _band.Picture("/Crystal 2", place, "chain_crystal_right", "sign");
            _count = sheet.Add("Chain/Count", place);
            _number = _count.Word("/Number", place, element.Role ?? "battle");
            _digitWide = 0;
            for (var digit = 0; digit < 10; digit++) _digitWide = Math.Max(_digitWide, _width(digit.ToString(CultureInfo.InvariantCulture), _number.Role));
            _said = sheet.Add("Chain/Words", place);
            _titleMark = _said.Word("/Title", place, "button", "left", _title); // as the word on the button
            _bonusMark = _said.Word("/Bonus", place, "section", "left");
            _bonusMark.WordColor = "new";
            _overMark = _said.Word("/Over", place, "section", "left", _overText);
            _overMark.WordColor = "offText";
            _bonusMost = _width(_overText, _overMark.Role);
            for (var i = 1; i <= Math.Min(Steps(), MostMeasured); i++) _bonusMost = Math.Max(_bonusMost, _width(Bonus(StepBonus(i)), _bonusMark.Role));
            _stamp = _said.Picture("/Stamp", place, Frame("pill", "chosen"), "sign");
            _most = _said.Word("/Most", place, "button", "center", _mostText);
            _chain = sheet.Add("Chain/Links", place);
            for (var i = 0; i < MostPlaces; i++) _links[i] = _chain.Picture("/Link " + (i + 1), place, Hollow, "sign");
            for (var i = 0; i < MostPlaces - 1; i++) _joints[i] = _chain.Picture("/Joint " + (i + 1), place, HollowJoint, "sign");
            for (var i = 0; i < MostPlaces; i++) _gems[i] = _chain.Picture("/Gem " + (i + 1), place, "chain_gem", "sign");
            for (var side = 0; side < 2; side++) _halves[side] = _chain.Picture("/Half " + (side + 1), place, side == 0 ? "chain_half_left" : "chain_half_right", "sign");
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
            _ticks++;
            for (var i = 0; i < events.Count; i++)
            {
                var e = events[i];
                switch (e.Type)
                {
                    case BattleEventType.ArtsChained:
                        _order++;
                        _openUntil = _ticks + _rules.ArtsChainTicks; // one that has not struck yet holds the chain already
                        _waiting[_order % MostWaiting] = (e.ActionSerial, e.Source, e.Amount, e.Extra, _order);
                        break;
                    case BattleEventType.Hit:
                        Strike(e.ActionSerial, units);
                        break;
                    case BattleEventType.ActionFinished: // it struck nobody
                        Strike(e.ActionSerial, units);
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
                if (unit.Action.Serial == _waiting[i].Serial && unit.Action.EffectsDone && unit.RunningAction is { } action && action.Hits.Length == 0) Strike(_waiting[i].Serial, units);
            }
        }

        /// <summary>The same for a tick that nobody sees: what stood there is older than the fight now, and what is said next must be right.</summary>
        internal void Miss(EventLog events, IReadOnlyList<UnitState> units)
        {
            _isMissing = true;
            Read(events, units);
            _isMissing = false;
            _isUp = false;
        }

        private static string GemOf(Sim.Element element) => element switch
        {
            Sim.Element.Fire => "element_fire-element_fire",
            Sim.Element.Water => "element_water-element_water",
            Sim.Element.Earth => "element_earth-element_earth",
            Sim.Element.Light => "element_light-element_light",
            Sim.Element.Dark => "element_dark-element_dark",
            _ => "chain_gem",
        };

        /// <summary>How long it still stands. Together nobody turns the time.</summary>
        /// <param name="part">So much of the next tick is over.</param>
        private void Look(float part)
        {
            _open = Math.Max(0, (_openUntil + 1 - _ticks - part) / SimInfo.TicksPerSecond - _over);
            _left = _goes + (_goes < GoesSeconds ? 0 : Math.Max(_least, _open));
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

        private void Strike(int serial, IReadOnlyList<UnitState> units)
        {
            var link = Take(serial);
            if (link.Order <= _shownOrder) return; // none, or a slower one that a later link has overtaken
            _shownOrder = link.Order;
            if (_isMissing) return;
            if (IsOn) _isMore = true;
            else (_since, _isNew) = (0, true);
            // The first Arts is none of the links, and still the first of the Arts.
            (_arts, _age, _least, _goes, _isUp) = (link.Links + 1, 0, LeastSeconds, GoesSeconds, true);
            _isMost = link.Bonus >= _rules.ArtsChainMaxBp;
            var lit = _isMost ? _slots : Math.Min(_slots - 1, Math.Max(1, Steps(link.Bonus)));
            (_newest, _lit) = (_since == 0 ? 0 : _lit, lit);
            for (var i = _newest; i < _lit; i++) _gemOf[i] = GemOf(units[link.Unit].Config.Element);
            _bonusText = Bonus(link.Bonus);
            if (_isFitted) Paint();
        }

        private string Bonus(long bp) => _words.Table.Text(TextIds.ChainBonus, ("percent", EffectWords.Percent(bp)));

        private long StepBonus(int step) => Math.Min(_rules.ArtsChainMaxBp, (long)step * _rules.ArtsChainStepBp);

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
            _wordsWide = Math.Max(_titleWide + MostAfter + _mostWide, Math.Max(_bonusWide, _bonusMost)) + LinksAfter + RowWide; // with the place for the widest bonus and for MAX from the beginning
            _seat = Math.Max(_numberWide, _digitWide * (_arts < 10 ? 1 : _arts < 100 ? 2 : 3)) * Largest;
            _wide = _seat + Between + _wordsWide;
            _scale = Math.Min(1, _places[0].Width / (_wide + 2 * (Beside + MostLarger + FrameStrikes + CrystalOut)));
            _large = Math.Min(Largest, Smallest + Grows * (_arts - 2));
        }

        private float RowWide => LinkWide + (_slots - 1) * LinkStep;

        /// <param name="tags">With their bars, already where they are in this picture.</param>
        /// <param name="calm">1, or less when the player wants no flashes.</param>
        /// <param name="part">So much of the next tick is over.</param>
        /// <param name="isFree">The way to the next battle does not stand in its place.</param>
        /// <param name="isEnded">The fight is: then its ticks end no chain any more.</param>
        internal void Draw(float seconds, float part, IReadOnlyList<EnemyTag> tags, FlashGuard guard, LightGate gate, float calm, bool isFree, bool isEnded)
        {
            if (isEnded) _over += seconds;
            Look(part);
            // Under a cut-in nobody would see it strike. Then it waits, and strikes when that goes. The chain itself does not wait.
            var isOn = IsOn && isFree && gate.Hides(LightSheet.CutIn, Light(_place)) < Hidden;
            _count.On = _said.On = isOn;
            if (!isOn)
            {
                if (_age > 0) _least -= seconds; // it was seen already
                Taken = null;
                _band.On = _chain.On = false;
                return;
            }
            if (_isNew || _isMore || !IsFree(_place, tags))
            {
                var place = _place;
                _place = Free(tags); // with each link again in its own place, if that is free by then
                if (_isNew || !_shines || !place.Equals(_place)) (_shines, _toldLeft) = (guard.AskHere(Light(_place), _left), _left);
                _isNew = _isMore = false;
            }
            if (_shines && _left > _toldLeft + .1f) // it stays longer, and goes then
            {
                guard.Change(Light(_place), _left);
                _toldLeft = _left;
            }
            Taken = Room(_place);

            float comes = Soft(_since / ComesSeconds), strikes = 1 - Soft(_age / StrikesSeconds), goes = Part(_left / GoesSeconds);
            // First it breaks where all can see it, then it goes. Small rather than thin: its dark rim must hold to the end, as that of the numbers.
            var there = .4f + .6f * Part(goes / (1 - Snaps));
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
            _stamp.Box = new Box(saidX + _titleWide + MostAfter, saidY + RowAt - StampHigh / 2, _mostWide, StampHigh);
            _most.Box = _stamp.Box.Grown(-2);
            // When the chain breaks all of it loses its color in the same moment, and one word says so where the bonus was: that is no longer given.
            var isOver = goes < 1;
            _overMark.On = isOver;
            _titleMark.On = _bonusMark.On = !isOver;
            _stamp.On = _most.On = _isMost && !isOver;
            _plate.Tint = _leftCrystal.Tint = _rightCrystal.Tint = isOver ? "off" : "sign";
            _number.WordColor = isOver ? "offText" : "";
            _overMark.Box = new Box(saidX, saidY - BonusHigh / 2, _bonusMost, BonusHigh);
            _count.Alpha = .75f + .25f * goes;
            _said.Alpha = Part(_since / ThereSeconds) * _count.Alpha;

            _band.On = _shines;
            _band.Alpha = Part(_since / ThereSeconds); // to the end nothing behind it shows through its words
            _flame.On = !isOver;
            _flame.Alpha = Math.Min(1, .5f + .1f * (_arts - 2)) * calm; // it glows more with every one
            var larger = _isMost ? MostLarger + FrameStrikes * strikes : 0; // at the largest bonus each blow goes through its frame
            float wide = (_wide + 2 * (Beside + larger)) * size, high = (PlateHigh + 2 * larger) * size;
            _plate.Box = new Box(_place.MiddleX - wide / 2, y - high / 2, wide, high);
            _flame.Box = new Box(_plate.Box.X - GlowAside * size, _plate.Box.Y - GlowOver * size, wide + 2 * GlowAside * size, high + 2 * GlowOver * size);
            // At the largest bonus the plate itself begins to glow, and more with every blow after that. It does not beat, for a light that beats is a flash.
            _embers.On = _isMost && !isOver;
            _embers.Alpha = Math.Min(1, .7f + .1f * (_arts - _slots - 1)) * calm * Part(_since / ThereSeconds);
            _embers.Box = new Box(_plate.Box.X + 13, _plate.Box.Y + 17, _plate.Box.Width - 26, _plate.Box.Height - 28); // inside its metal, which has one width at every size
            var openShare = Part(_open * SimInfo.TicksPerSecond / Math.Max(1, _rules.ArtsChainTicks));
            _track.On = !isOver;
            _track.Box = new Box(_plate.Box.X + TimeAside * size, _plate.Box.Bottom - (TimeHigh * .72f) * size, _plate.Box.Width - 2 * TimeAside * size, TimeHigh * size);
            _clock.On = !isOver;
            _clock.Box = new Box(_track.Box.Right - ClockSize * size, _track.Box.MiddleY - (ClockSize / 2 + ClockOver) * size, ClockSize * size, ClockSize * size);
            _time.On = openShare > 0 && !isOver;
            _track.Box = new Box(_track.Box.X, _track.Box.Y, _track.Box.Width - ClockSize * .85f * size, _track.Box.Height);
            _time.Box = _track.Box.Grown(-TimeRim);
            _time.Box = new Box(_time.Box.X, _time.Box.Y, Math.Max(4, _time.Box.Width * openShare), _time.Box.Height);
            Crystal(_leftCrystal, _plate.Box.X + (CrystalWide / 2 - CrystalOut) * size, size);
            Crystal(_rightCrystal, _plate.Box.Right - (CrystalWide / 2 - CrystalOut) * size, size);
            Links(Across(words + _wordsWide - RowWide), y - LinksUp * size, size, Part((1 - goes) / Snaps));

            _age += seconds;
            _toldLeft -= seconds;
            if (_goes == GoesSeconds && Math.Max(_least, _open) > 0) _least -= seconds;
            else _goes -= seconds;
            _isUp = _goes > 0;
            _since += seconds;
        }

        /// <summary>They stand on the lower edge of the frame.</summary>
        private void Crystal(Mark mark, float middleX, float size)
        {
            float high = size * (.55f + .45f * _lit / _slots), foot = _plate.Box.Bottom;
            mark.Box = new Box(middleX - CrystalWide / 2 * high, foot - CrystalHigh * high, CrystalWide * high, CrystalHigh * high);
        }

        /// <summary>
        /// A gold link with a crystal for each step of the bonus, the newest one just closing, and dull iron ones without for what is still to come. At the end the chain breaks: all
        /// gold is gray at once, the middle one of its links is in two, and what hangs on both sides sinks. All of it stays on the plate.
        /// </summary>
        private void Links(float x, float y, float size, float breaks)
        {
            _chain.On = true;
            _chain.Alpha = _band.Alpha;
            var closes = .25f * (1 - Soft(_age / LinkSeconds));
            var (isBroken, snaps, sinks) = (breaks > 0, _lit / 2, Falls * breaks * breaks);
            for (var i = 0; i < MostPlaces; i++)
            {
                var isLit = i < _lit;
                var larger = size * (isLit && i >= _newest ? 1 + closes : 1);
                var middleX = x + (LinkWide / 2 + i * LinkStep) * size;
                var middleY = y + (isBroken && isLit ? sinks * .3f * size : 0);
                _links[i].On = i < _slots && !(isBroken && i == snaps);
                _links[i].Picture = !isLit ? Hollow : isBroken ? i < snaps ? LeftOver : RightOver : Closed;
                _links[i].Box = new Box(middleX - LinkWide * larger / 2, middleY - LinkHigh * larger / 2, LinkWide * larger, LinkHigh * larger);
                _gems[i].On = isLit && !isBroken;
                _gems[i].Picture = _gemOf[i] ?? "chain_gem";
                _gems[i].Box = new Box(middleX - GemSize / 2 * larger, middleY - GemSize / 2 * larger, GemSize * larger, GemSize * larger);
                if (i == snaps)
                    for (var side = 0; side < 2; side++)
                    {
                        _halves[side].On = isBroken;
                        var apart = (side == 0 ? -1 : 1) * (Snapped + Parting * breaks);
                        _halves[side].Box = new Box(middleX + (apart - (side == 0 ? HalfWide : 0)) * size, y + (sinks - LinkHigh / 2) * size, HalfWide * size, LinkHigh * size);
                    }
                if (i == MostPlaces - 1) continue;
                _joints[i].On = i < _slots - 1 && !isBroken;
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
