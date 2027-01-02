using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using Game.UiKit;
using Element = Game.UiKit.Element;

namespace Game.BattleOverlay
{
    /// <summary>
    /// All that lies over a fight, without Unity: cards, items, the strip of the boss, numbers, words and fingers. It reads the state and the
    /// events of the sim after each tick and gives it inputs, and nothing else. The view paints <see cref="Sheet"/>.
    /// </summary>
    public sealed class Overlay
    {
        private const int Rings = 4;

        /// <summary>How much larger the ring of the next blow is when it beats, and how far the Arts Chain stays away from it.</summary>
        private const float RingGrows = 8, ChainApart = 38;
        private const float RingSeconds = 0.35f, NoFlash = 0.25f, PlateSeconds = 0.87f, LastSeconds = 1.55f, OpeningFade = 10;

        /// <summary>Ticks after the last wave has fallen: the strip and the rules of the boss come with the light, the large word strikes when the line has just gone, for both stand in the sky.</summary>
        private const float BossFrom = 62, LastFrom = 78, LineGoes = 6;

        /// <summary>Who has seen the word of the last battle for so many seconds has read it.</summary>
        private const float LastRead = .9f;

        /// <summary>In ticks. So long after a cut-in the word of the last battle still waits: when the next one follows at once, it would strike between the two and be gone again.</summary>
        private const float LastWaits = 18;

        /// <summary>In ticks from the start of the last battle. By then it has stood whole, or it does not come any more: nobody needs to hear of a battle that he has long been fighting, and the ring of the next blow and the Arts Chain wait for its place.</summary>
        private const float LastBy = 90;

        private static LightBox LightOf(Box box) => new LightBox(box.X, box.Y, box.Right, box.Bottom);

        /// <summary>A joined heal or buff for everybody shines over all cards.</summary>
        private const int AllFrom = 3;

        /// <summary>In ticks. So long the button shows what was tapped while a server has not said so. Then it shows how it is.</summary>
        private const double AutoWaits = 90;

        private readonly Func<string, string, float> _width;
        private readonly ScreenLayout _layout;
        private readonly Figure[] _mine;
        private readonly string _stage;
        private readonly bool[] _gifted;
        private readonly float[] _plateSince;

        // Made anew when the glass changes.
        private Dictionary<string, (Element Element, Box Box)> _places = null!;
        private FieldLayout _field = null!;
        private CardPanel[] _cards = null!;
        private ItemPanel?[] _items = null!;
        private BossPanel[] _bosses = null!;
        private EnemyTag[] _tags = null!;
        private Group[] _columns = null!, _plates = null!;
        private readonly Group[] _rings = new Group[Rings];
        private readonly float[] _ringSince = new float[Rings];
        private Group _dark = null!, _endDark = null!, _way = null!, _opening = null!, _auto = null!, _speed = null!, _menu = null!, _hand = null!;
        private Mark _autoSign = null!, _wayMark = null!, _handIcon = null!, _wayCount = null!, _wayGone = null!;
        private Mark[] _wayStops = null!;
        private Box _wayLine;
        private BigWord _last = null!, _victory = null!, _defeat = null!;
        private VictoryLight _shine = null!;
        private CardBurst _glow = null!;
        private Group? _reading;
        private TouchPlace _read;
        private Box _strip;
        private readonly LootPanel _loot;
        private readonly Board _board = new Board();
        private readonly Berth[] _berths;
        private readonly bool[] _isOld;
        private float _now, _glowSince = float.PositiveInfinity;
        private double _lastSince = double.NegativeInfinity, _lastBy;
        private double _autoUntil;
        private int _nextRing;
        private bool? _autoWanted, _autoSent;
        private SavedSpeed? _speeds;

        /// <param name="layout">fight.layout.json.</param>
        /// <param name="width">How wide words are in a role of the look.</param>
        /// <param name="player">Whose cards these are, by BattleInput.PlayerSlot.</param>
        /// <param name="tally">What was counted already, of a fight that goes on in the middle.</param>
        public Overlay(Fight fight, FightWords words, ScreenLayout layout, Look look, Func<string, string, float> width, string stage, int player = 0, Tally? tally = null)
        {
            Fight = fight;
            Words = words;
            Look = look;
            _layout = layout;
            _width = width;
            _stage = stage;
            _mine = fight.Figures.Where(f => !f.IsEnemy && f.Unit.Setup.PlayerSlot == player).ToArray();
            _gifted = new bool[fight.State.Units.Length];
            _plateSince = Enumerable.Repeat(float.PositiveInfinity, _mine.Length * Hands.Items).ToArray();
            _berths = _plateSince.Select(_ => new Berth(210, 220, 230, true)).ToArray();
            _isOld = new bool[_plateSince.Length];
            Numbers = new Numbers(fight, words, width);
            _loot = new LootPanel(width);
            Balls = new Balls(fight, _mine);
            Gifts = new Gifts(fight, words, width);
            Chain = new ChainPanel(words, width, fight.Rules.Flow);
            var isSolo = fight.Source == null && fight.Figures.Where(f => !f.IsEnemy).All(f => f.Unit.Setup.PlayerSlot == player);
            Hands = new Hands(fight, _mine, isSolo);
            Gestures = new Gestures(Under, ColumnAt, Hands);
            Tally = tally ?? new Tally(fight);
            Hands.Button += Press;
            Hands.Refused += Refuse;
            Hands.Touched += (_, x, y) => Ring(x, y);
            End.Changed += phase =>
            {
                if (phase != EndPhase.Fighting) Gestures.CancelAll(); // whoever still rests there wants to read nothing now
                else _loot.Clear();
            };
            // It can tick before the first Fit: a fight of the server waits for no picture. So whatever Read writes to exists by now.
            fight.Ticked += Read;
            fight.Skipped += Miss;
            fight.Flies += () => Numbers.Any || Gifts.Any || _plateSince.Any(since => since < PlateSeconds);
        }

        public Fight Fight { get; }
        public FightWords Words { get; }
        public Look Look { get; }
        public Hands Hands { get; }
        public Gestures Gestures { get; }
        public Tally Tally { get; }
        public EndFlow End { get; } = new EndFlow();

        /// <summary>Another one after the glass changed.</summary>
        public Sheet Sheet { get; private set; } = null!;
        public Numbers Numbers { get; }

        /// <summary>What the hits give to the Arts, on its way.</summary>
        public Balls Balls { get; }

        /// <summary>The green words over our heads.</summary>
        public Gifts Gifts { get; }

        /// <summary>How many Arts of different players hang together now.</summary>
        public ChainPanel Chain { get; }
        public IReadOnlyList<CardPanel> Cards => _cards;

        /// <summary>By column and row: column + number of cards x row. Null: nothing is worn there.</summary>
        public IReadOnlyList<ItemPanel?> Items => _items;
        public IReadOnlyList<BossPanel> Bosses => _bosses;
        public IReadOnlyList<EnemyTag> Tags => _tags;
        public IReadOnlyList<Figure> Mine => _mine;

        /// <summary>1, or less when the player wants no flashes (spec 14.4).</summary>
        public float Calm { get; set; } = 1;

        /// <summary>The player wants less shaking (spec 14.4).</summary>
        public bool IsStill { get; set; }

        /// <summary>Somebody plays by himself, or will with the next tick: a tap counts at once, also while the fight stands still.</summary>
        public bool IsAuto => _autoWanted ?? IsAutoInTheSim;

        private bool IsAutoInTheSim
        {
            get
            {
                foreach (var figure in _mine)
                    for (var slot = AutoSlot.Skill; slot <= AutoSlot.Equip3; slot++)
                        if (figure.Unit.Auto[slot] != AutoMode.Off) return true;
                return false;
            }
        }

        /// <summary>The Menu button: the page with pause, tallies and Leave.</summary>
        public event Action? MenuAsked;

        public void Stop()
        {
            Fight.Ticked -= Read;
            Hands.Stop();
            Fight.Skipped -= Miss;
            Tally.Stop();
        }

        /// <summary>Puts everything on this glass. Fingers that lie on it are forgotten, what the fight told is not.</summary>
        public void Fit(Glass glass, FieldLayout field)
        {
            Gestures.CancelAll();
            _field = field;
            Fight.Gate.Fit(field);
            var placing = new Placing(glass, _layout);
            _places = _layout.Elements.ToDictionary(e => e.Id, e => (e, placing.Rect(e)));
            var sheet = Sheet = new Sheet(Look, glass);

            // From the back to the front: the light of the field, what lies over figures, the controls, the words, fingers.
            _dark = sheet.Add("Dark", new Box(0, 0, glass.Width, field.FieldHeight + 40));
            _dark.Picture("", _dark.Box, "ground", "shade");
            // Under all that can be read.
            Balls.FitField(sheet, field);
            // Under the bars over the heads, should there ever be no free place.
            Chain.Fit(sheet, At("Chain").Element, At("Chain").Box, Math.Min(field.BandBottom, At("Rules/1").Box.Y), At("Menu").Box, At("Speed").Box, At("Next blow").Box.Grown(ChainApart));
            _tags = Fight.Figures.Where(f => f.IsEnemy && !(f.IsGiant && Words.IsGiant(f.Id))).Select(f => new EnemyTag(sheet, f, Words, _width)).ToArray();
            _plates = _mine.SelectMany((f, column) => Enumerable.Range(0, Hands.Items).Select(row => Plate(sheet, f, column, row))).ToArray();
            Gifts.Fit(sheet);
            Numbers.Fit(sheet);
            _loot.Fit(sheet, At("Loot").Box);
            Moments(sheet);

            sheet.NextLayer();
            _menu = Put(sheet, "Menu");
            _speed = Put(sheet, "Speed");
            _speed.On = Hands.IsSolo; // together nobody turns the time
            sheet.Add("Strip", At("Strip").Box).Add(At("Strip").Element, At("Strip").Box, Look);
            _strip = At("Strip").Box;
            var bosses = Fight.Figures.Where(f => f.IsGiant).ToArray();
            for (var i = 0; i < _mine.Length; i++) Balls.Goal(sheet, _mine[i].Unit.Index, At("Card " + (i + 1)).Box, false);
            foreach (var boss in bosses) Balls.Goal(sheet, boss.Unit.Index, At("Boss/Element").Box, true);
            Balls.FitStrip(sheet, new Box(0, At("Boss/Name").Box.Y, glass.Width, glass.Height - At("Boss/Name").Box.Y));
            var were = _bosses;
            _bosses = bosses.Select((f, i) => new BossPanel(sheet, At, f, Fight.Rules, Words, i, Fight.State.Units, _width, were?[i])).ToArray();
            _auto = Put(sheet, "Auto");
            _autoSign = _auto.Picture("/On", new Box(_auto.Box.Right - 32, _auto.Box.Y - 24, 44, 44), "icon_tick", "chosen", "mark");
            sheet.NextLayer();
            _cards = _mine.Select((f, i) => new CardPanel(sheet, At("Card " + (i + 1)).Element, At("Card " + (i + 1)).Box, f, Words, Fight.State.Units, Fight.Rules)).ToArray();
            sheet.NextLayer();
            _items = new ItemPanel?[_mine.Length * Hands.Items];
            for (var i = 0; i < _items.Length; i++)
            {
                var (column, row) = (i % _mine.Length, i / _mine.Length);
                if (_mine[column].Unit.Config.ActionIn(ActionSlot.Equip1 + row) == null)
                {
                    EmptyPlace(sheet, i, At("Item " + (row * 4 + column + 1)).Box, _mine[column].Id, row);
                    continue;
                }
                var (element, box) = At("Item " + (row * 4 + column + 1));
                _items[i] = new ItemPanel(sheet, element, box, _mine[column], ActionSlot.Equip1 + row, Fight.Rules.Flow, Words, _width);
            }
            sheet.NextLayer();
            _columns = _mine.Select((_, i) => Column(sheet, i)).ToArray();
            for (var i = 0; i < _mine.Length; i++) Balls.Edge(sheet, _mine[i].Unit.Index, At("Card " + (i + 1)).Box);
            _glow = new CardBurst(sheet, _mine.Select((_, i) => At("Card " + (i + 1)).Box).ToArray());

            _endDark = sheet.Add("End", new Box(0, 0, glass.Width, glass.Height));
            _endDark.Picture("", _endDark.Box, "ground", "scrim");
            var (place, middle) = At("Words");
            _last = new BigWord(sheet, "Last", Words[TextIds.Last], place, middle, WordWay.Strike, "danger", _width);
            _victory = new BigWord(sheet, "Victory", Words[TextIds.Victory], place, middle, WordWay.Spin, "title", _width, () => _shine = new VictoryLight(sheet, middle));
            _defeat = new BigWord(sheet, "Defeat", Words[TextIds.Defeat], place, middle, WordWay.Sink, "shade", _width);

            _wayCovers = new Covers(Fight.Gate, LightSheet.WayBand, Look, _wayCovers, _way);
            _wordsCover = new Covers(Fight.Gate, LightSheet.Words, Look, _wordsCover, new[] { _endDark }.Concat(_last.Covering).Concat(_victory.Covering).Concat(_defeat.Covering).Concat(_shine.Rays).ToArray());

            _hand = sheet.Add("Hand", new Box(-55, -55, 110, 110));
            _handIcon = _hand.Picture("", _hand.Box, "icon_blade", "sign");
            for (var i = 0; i < Rings; i++)
            {
                _rings[i] = sheet.Add("Touch " + (i + 1), new Box(-90, -90, 180, 180));
                _rings[i].Picture("", _rings[i].Box, "tap_ring", "ready");
                _ringSince[i] = float.PositiveInfinity;
            }
            sheet.NextLayer();
            _reading = null;
            Draw(0);
        }

        /// <summary>
        /// What the server gave for this victory: it falls from the last enemy and is counted at the top. Before the end, after a defeat and a second time it is not heard: the glass never shows
        /// what could be taken back.
        /// </summary>
        public void Give(LootGiven given)
        {
            if (Fight.State.Outcome != BattleOutcome.Victory || End.Phase == EndPhase.Results || _field == null) return;
            Figure? last = null;
            foreach (var figure in Fight.Figures)
                if (figure.IsEnemy && (last == null || figure.IsGiant || !last.IsGiant)) last = figure;
            var place = Fight.PlaceOnGlass(_field, last!);
            _loot.Give(given, Math.Min(_field.Width * .7f, Math.Max(120, place.X)), place.FeetY - 50, (_field.Width - 1080) / 2 + 110);
        }

        /// <summary>The counters are there.</summary>
        public bool IsLootShown => _loot.IsOn;

        /// <summary>Once for each picture, after the fight has passed its time.</summary>
        /// <param name="seconds">On a real clock.</param>
        public void Draw(float seconds)
        {
            _now += seconds;
            // A picture that took long is no finger that rested: as the clock of the fight does it.
            var felt = Math.Min(seconds, FightClock.LongestFrame);
            Gestures.Pass(felt);
            Hands.Pass(felt, _isPulled ??= column => Gestures.PullOf(column) > 0);
            End.Pass(seconds, Fight.State.Outcome);
            SendAuto();
            var time = Fight.Clock.Time;
            var tick = Fight.State.Tick + (Fight.Clock.IsHeld || Fight.Moment.Kind != MomentKind.None ? 0 : Fight.Clock.Blend);
            var dark = Fight.WayDark;

            // Down once and up once, over the whole field.
            if (dark > 0 != _dark.On || (dark < 1 && _wasBlack)) Fight.Flashes.Change();
            _wasBlack = dark >= 1;
            _dark.On = dark > 0;
            _dark.Alpha = dark * .94f;
            DrawMoment(time);
            var clear = 1 - Math.Max(Math.Max(dark, _way.On ? _way.Alpha : 0), _opening.On ? _opening.Alpha : 0); // the names of the enemies come after the name of the stage
            StepBack(seconds);
            clear *= _ahead;
            foreach (var boss in _bosses) boss.Draw(seconds, _now, tick, time, Fight.Moment.Kind == MomentKind.None || time - Fight.Moment.Since > BossFrom, !_way.On && !_last.IsOn); // the ring hangs in the same sky as the line and the large word
            // Who gives way to whom: README.md. What stands still, the names of the enemies, the Arts Chain, great numbers, names of items, all other numbers.
            StandStill();
            Numbers.Hold(_board, time);
            var faces = _board.Spared;
            SpareOverHeads();
            foreach (var tag in _tags) tag.Draw(Fight, _field, time, clear, _board);
            _board.Spared = faces;
            Chain.Draw(Fight.Clock.IsHeld ? 0 : felt, tick - Fight.State.Tick, _tags, Fight.Flashes, Fight.Gate, Calm, !_way.On && !_loot.IsOn && !_last.IsOn, Fight.IsOver);
            foreach (var tag in _tags) tag.GiveWayTo(Chain.Taken);
            if (Chain.Taken is { } chain)
            {
                Numbers.GiveWayTo(chain);
                _board.Take(chain);
            }
            _loot.Draw(seconds, Calm, Fight.Flashes, _buttonsAhead);
            Numbers.Pass(_field, time, _ahead);
            Numbers.Put(_board, time, true);
            DrawPlates(seconds, time);
            Numbers.Put(_board, time, false);
            Gifts.Draw(Fight.Clock.IsHeld ? 0 : seconds, _field, time, _board, _dark.On || _last.IsOn); // and not under the large word
            // The recording counts through cut-ins. Only what the player stops himself stops it.
            var burns = (Fight.Clock.Holds & (Hold.Player | Hold.Reading)) != 0 ? 0 : seconds;
            Balls.Draw(burns, Calm);
            for (var i = 0; i < _cards.Length; i++) _cards[i].Draw(seconds, burns, _now, Hands, Gestures, i, tick, Calm, Fight.Flashes);
            for (var i = 0; i < _items.Length; i++) _items[i]?.Draw(seconds, Hands, Gestures, new TouchPlace(PlaceKind.Item, i % _mine.Length, i / _mine.Length), tick);
            Buttons();
            DrawEnd();
            _wayCovers!.GoThroughTheGate();
            _wordsCover!.GoThroughTheGate();
            DrawFingers(seconds);
            Reading();
        }

        /// <summary>
        /// While the painting of an ability stands the glass is his: the names and bars of the enemies, the numbers and the three buttons step back, and come again when it goes. The fight is held under it, so no
        /// number loses its time. The band of a friend covers little, and they stay.
        /// </summary>
        private void StepBack(float seconds)
        {
            var isCovered = Fight.Gate.Hides(LightSheet.CutIn, new LightBox(0, 0, _field.Width, _field.FieldHeight)) > OfAPainting;
            _ahead = Step(_ahead, isCovered);
            _buttonsAhead = Step(_buttonsAhead, _isOverButtons && (_last.HasAPlace || _victory.HasAPlace || _defeat.HasAPlace));
            float Step(float now, bool isBack) => Math.Min(1, Math.Max(0, now + ((isBack ? -1 : 1) * seconds / StepsBackSeconds)));
        }

        /// <summary>So much of the field, or of the place of a large word, is under a cut-in: then the word waits.</summary>
        private const float OfACutIn = .05f;

        private const float OfAPainting = .3f, StepsBackSeconds = .1f;
        private float _ahead = 1, _buttonsAhead = 1; // those at the top also make room for a large word on a low glass

        private Func<int, bool>? _isPulled;

        /// <summary>What a finger finds at this place.</summary>
        public TouchPlace Under(float x, float y)
        {
            if (End.Phase != EndPhase.Fighting) return default;
            for (var i = 0; i < 3; i++)
            {
                var group = i == 0 ? _auto : i == 1 ? _speed : null;
                var box = group == null ? At("Menu").Box : group.Box;
                if ((group == null || group.On) && box.AtLeast(Look.Size(Parts.Tap), Look.Size(Parts.Tap)).Holds(x, y))
                    return new TouchPlace(PlaceKind.Button, 0, (int)(i == 0 ? FightButton.Auto : i == 1 ? FightButton.Speed : FightButton.Menu));
            }
            var column = ColumnAt(x, y);
            if (column < 0) return default;
            var card = At("Card 1").Box;
            if (y < card.Y - 20) return default;
            // No gaps between the parts: a thumb that lands between two of them meant the nearer one.
            var row = 0;
            var top = At("Item 1").Box;
            var next = At("Item 5").Box.Y - top.Y;
            if (y < (card.Bottom + top.Y) / 2) return new TouchPlace(PlaceKind.Card, column);
            row = Math.Min(Hands.Items - 1, (int)Math.Max(0, (y - top.Y + (next - top.Height) / 2) / next));
            return y > top.Y + next * Hands.Items || _items[row * _mine.Length + column] == null ? default : new TouchPlace(PlaceKind.Item, column, row);
        }

        /// <summary>The card, the items and a little above: also for an item that is dropped on a face.</summary>
        public int ColumnAt(float x, float y)
        {
            var first = At("Card 1").Box;
            var step = At("Card 2").Box.X - first.X;
            var column = (int)Math.Floor((x - first.X + (step - first.Width) / 2) / step);
            return column < 0 || column >= _mine.Length || y < first.Y - 60 ? -1 : column;
        }

        /// <summary>A tap that lies on no control. After the last blow it goes on.</summary>
        public void TapAnywhere() => End.Skip();

        /// <summary>A finger came down where nothing can be pressed: for whoever lies over the field and goes when he is tapped, as a cut-in does.</summary>
        public event Action? FieldTapped;

        /// <summary>The same with its place.</summary>
        public void TapAnywhere(float x, float y)
        {
            TapAnywhere();
            if (Under(x, y).Kind == PlaceKind.None) FieldTapped?.Invoke();
        }

        private (Element Element, Box Box) At(string id) => _places[id];

        private Group Put(Sheet sheet, string id) => sheet.Add(At(id).Element, At(id).Box);

        /// <summary>A tick that nobody sees, after the line was gone for a while. The chain goes on in it, and what stood there is old.</summary>
        private void Miss() => Chain.Miss(Fight.Events, Fight.State.Units);

        private void Read()
        {
            var now = Fight.Clock.Time;
            if (Fight.Source == null || _autoSent == IsAutoInTheSim || now > _autoUntil)
            {
                if (_autoWanted == _autoSent) _autoWanted = null; // it is in the state now
                _autoSent = null;
            }
            Numbers.Read(now);
            Balls.Read();
            Gifts.Read();
            Chain.Read(Fight.Events, Fight.State.Units);
            var events = Fight.Events;
            Array.Clear(_gifted, 0, _gifted.Length);
            for (var i = 0; i < events.Count; i++)
            {
                var e = events[i];
                if (e.Type == BattleEventType.WaveStarted && e.Kind == Fight.State.WaveCount - 1 && Fight.State.WaveCount > 1) (_lastSince, _lastBy) = (now + LastFrom, now + BattleView.Moment.BetweenTicks + LastBy);
                if (e.Type == BattleEventType.ActionStarted && e.Kind >= (int)ActionSlot.Equip1 && e.Kind <= (int)ActionSlot.Equip3)
                    for (var c = 0; c < _mine.Length; c++)
                        if (_mine[c].Unit.Index == e.Source) _plateSince[c * Hands.Items + e.Kind - (int)ActionSlot.Equip1] = 0;
                if ((e.Type == BattleEventType.Healed || e.Type == BattleEventType.BuffStarted || e.Type == BattleEventType.BarrierStarted) && e.Target >= 0) _gifted[e.Target] = true;
            }
            var gifted = 0;
            foreach (var figure in _mine)
                if (_gifted[figure.Unit.Index]) gifted++;
            if (gifted < AllFrom || Fight.State.Tick <= 1) return;
            _glowSince = 0;
            _glowAsks = true; // when it is drawn: a hit of the same tick asks first
        }

        private void Press(FightButton button)
        {
            if (button == FightButton.Speed)
            {
                Fight.Clock.NextSpeed();
                if (Hands.IsSolo && _speeds != null) _speeds.Speed = Fight.Clock.Speed;
            }
            else if (button == FightButton.Menu) MenuAsked?.Invoke();
            else
            {
                _autoWanted = !IsAuto;
                SendAuto();
            }
        }

        /// <summary>
        /// Only right before a tick: whoever taps twice while the fight stands still has said nothing. And one at a time, because what the sim
        /// has not played yet is not in its state.
        /// </summary>
        private void SendAuto()
        {
            if (_autoWanted is not { } on || _autoSent != null || Fight.Clock.IsHeld || Fight.Moment.Kind != MomentKind.None || Fight.IsOver) return;
            foreach (var figure in _mine)
            {
                // On: as the player set this unit up. Whoever has everything off there means all of it.
                var hasOwn = false;
                for (var slot = AutoSlot.Skill; slot <= AutoSlot.Equip3; slot++) hasOwn |= OwnMode(figure, slot) != AutoMode.Off;
                for (var slot = AutoSlot.Skill; slot <= AutoSlot.Equip3; slot++)
                {
                    var mode = !on ? AutoMode.Off : hasOwn ? OwnMode(figure, slot) : AutoMode.On;
                    if (figure.Unit.Auto[slot] == mode) continue;
                    Fight.Press(BattleInput.SetAuto(0, figure.Unit.Setup.PlayerSlot, figure.Unit.Setup.UnitSlot, slot, mode));
                    _autoSent = on;
                }
            }
            if (_autoSent == null) _autoWanted = null; // the sim has it so already
            else _autoUntil = Fight.Clock.Time + AutoWaits;
        }

        private AutoMode OwnMode(Figure figure, AutoSlot slot)
        {
            var modes = figure.Unit.Setup.Auto.Modes;
            return (int)slot < modes.Length ? modes[(int)slot] : Fight.Rules.Auto.NewUnitMode;
        }

        /// <summary>From now on the speed is the one of the last fight, and a new one is kept. Together nobody turns the time.</summary>
        public void Keep(SavedSpeed saved)
        {
            if (!Hands.IsSolo) return;
            _speeds = saved;
            // One that the config no longer has: the first one.
            var first = Fight.Clock.Speed;
            while (Fight.Clock.Speed != saved.Speed)
            {
                Fight.Clock.NextSpeed();
                if (Fight.Clock.Speed == first) return;
            }
        }

        private void Refuse(TouchPlace place, ActionRefusal why)
        {
            if (place.Kind == PlaceKind.Card) _cards[place.Column].Refuse();
            else _items[place.Row * _mine.Length + place.Column]?.Refuse();
        }

        private void Buttons()
        {
            // One lay on the face of a hero. A finger finds them in their places all the same.
            _auto.Alpha = _ahead;
            _menu.Alpha = _speed.Alpha = _ahead * _buttonsAhead;
            _speed["/Label"].Say(Fight.Clock.Speed, "", "x");
            // After the last blow they do nothing any more.
            _speed.On = Hands.IsSolo && End.Phase == EndPhase.Fighting;
            _auto.On = End.Phase == EndPhase.Fighting;
            _speed.Scale = Gestures.IsDown(new TouchPlace(PlaceKind.Button, 0, (int)FightButton.Speed)) ? .96f : 1;
            var auto = IsAuto;
            // On is a sign and another plate, not only another color.
            _auto[""].Tint = auto ? "chosen" : "button";
            _autoSign.On = auto;
            _auto["/Icon"].Alpha = auto ? .8f + .2f * CardPanel.Wave(_now, 1.6f) : 1; // it stays bright: gray would say that it is off
            _auto.Scale = Gestures.IsDown(new TouchPlace(PlaceKind.Button, 0, (int)FightButton.Auto)) ? .96f : 1;
        }

        private Group Column(Sheet sheet, int column)
        {
            var card = At("Card " + (column + 1)).Box;
            var foot = At("Item " + (9 + column)).Box;
            var box = new Box(card.X, card.Y, card.Width, foot.Bottom - card.Y).Grown(6);
            var group = sheet.Add("Column " + (column + 1), box);
            group.Picture("", box, "edge_chosen", "chosen");
            group.Picture("/Tick", new Box(box.MiddleX - 36, card.Y + 70, 72, 72), "icon_plus", "chosen");
            group.On = false;
            return group;
        }

        /// <summary>Nothing is worn there. A quiet plate says what belongs there, or the lower third of the first battles is a bare ground (T-266). No finger does anything with it.</summary>
        private void EmptyPlace(Sheet sheet, int i, Box box, string unit, int row)
        {
            if (!(Words.PlaceOf(unit, row) is { } place)) return;
            var group = sheet.Add("Empty " + (i + 1), box);
            group.Picture("", box, "card-waiting", "");
            group.Picture("/Sign", new Box(box.MiddleX - 34, box.Y + 16, 68, 68), "icon_" + place.Icon, "faded");
            group.Word("/Name", new Box(box.X + 10, box.Bottom - 48, box.Width - 20, 40), "smallQuiet", "center", place.Name);
            group.Alpha = .6f;
        }

        private Group Plate(Sheet sheet, Figure figure, int column, int row)
        {
            var name = figure.Unit.Config.ActionIn(ActionSlot.Equip1 + row) is { } action ? Words.Facts(action).Name : "";
            var box = new Box(0, 0, _width(name, "small") + 48, 50);
            var group = sheet.Add("Used " + (column + 1) + "." + (row + 1), box);
            var kind = figure.Unit.Config.Element;
            group.Picture("", box, "pill", kind == Sim.Element.Neutral ? "title" : "element_" + kind.ToString().ToLowerInvariant(), "box");
            group.Picture("/Dark", box.Grown(-5), "pill", "well");
            group.Word("/Name", box.Grown(-4), "small", "center", name);
            group.On = false;
            return group;
        }

        /// <summary>What does not move takes its place first. And faces are left free where that can be.</summary>
        private void StandStill()
        {
            _board.Clear(new Box(8, 8, _field.Width - 16, Math.Max(_field.BandBottom, _field.FieldHeight - 20) - 8));
            _board.Take(At("Menu").Box);
            if (_speed.On) _board.Take(_speed.Box);
            _board.Take(_auto.Box);
            _board.Take(_autoSign.Box);
            foreach (var boss in _bosses)
            {
                if (boss.IsRingShown) _board.Take(At("Next blow").Box.Grown(RingGrows));
                if (boss.IsShown) _board.Take(boss.StripBox);
                if (boss.AreRulesShown) _board.Take(boss.RulesBox);
            }
            if (_way.On) _board.Take(_way["/Band"].Box);
            if (_loot.IsOn) _board.Take(_loot.Place);
            if (_last.IsOn) _board.Take(_last.Place);
            for (var i = 0; i < Fight.Figures.Count; i++)
            {
                var figure = Fight.Figures[i];
                if (!figure.Unit.Present || !figure.Unit.Alive) continue;
                var place = Fight.PlaceOnGlass(_field, figure);
                if (figure.IsGiant)
                {
                    _board.Spare(new Box(place.X - place.Height * .05f, place.HeadY, place.Height * .32f, place.Height * .3f));
                    continue;
                }
                _board.Spare(new Box(place.X - place.Height * HeadWide / 2, place.HeadY, place.Height * HeadWide, place.Height * HeadHigh));
            }
        }

        /// <summary>Over the head of one of us stands what he loses. The name of an enemy that leaves his face goes beside it and not there. Only for the names: they ask first.</summary>
        private void SpareOverHeads()
        {
            if (!Array.Exists(_tags, tag => tag.LeavesFaces)) return;
            for (var i = 0; i < Fight.Figures.Count; i++)
            {
                var figure = Fight.Figures[i];
                if (figure.IsGiant || !figure.Unit.Present || !figure.Unit.Alive) continue;
                var place = Fight.PlaceOnGlass(_field, figure);
                // On the body of an enemy stands what he loses (Numbers), so no name lies there either.
                if (figure.IsEnemy) _board.Spare(new Box(place.X - OverHeadsWide / 2, Math.Max(place.HeadY, place.FeetY - place.Height) + place.Height * HeadHigh, OverHeadsWide, OverHeads));
                else _board.Spare(new Box(place.X - OverHeadsWide / 2, place.HeadY - OverHeads, OverHeadsWide, OverHeads));
            }
        }

        private const float OverHeads = 80, OverHeadsWide = 150;

        /// <summary>Of a figure, in parts of its height.</summary>
        internal const float HeadWide = .46f, HeadHigh = .42f;

        /// <summary>The name of an item stands over the head of whoever uses it. The first that is there stays, the next one goes beside or over it.</summary>
        private void DrawPlates(float seconds, double time)
        {
            for (var i = 0; i < _plates.Length; i++)
            {
                _plateSince[i] += Fight.Clock.IsHeld ? 0 : seconds;
                // One for each hero, the newest, and none under the dark of the way.
                _plates[i].On = _plateSince[i] < PlateSeconds && !_dark.On && !IsNewerBeside(i);
                if (!_plates[i].On) _berths[i].Leave();
            }
            for (var isNew = 0; isNew < 2; isNew++)
                for (var i = 0; i < _plates.Length; i++)
                    if (_plates[i].On && _isOld[i] == (isNew == 0)) DrawPlate(i, time);
            for (var i = 0; i < _plates.Length; i++) _isOld[i] = _plates[i].On;
        }

        private bool IsNewerBeside(int i)
        {
            var first = i / Hands.Items * Hands.Items;
            for (var k = first; k < first + Hands.Items; k++)
                if (_plateSince[k] < _plateSince[i] || (_plateSince[k] == _plateSince[i] && k > i && _plateSince[k] < PlateSeconds)) return true;
            return false;
        }

        /// <summary>So much nearer to the head a name may come.</summary>
        private const float Nearer = 8;

        private void DrawPlate(int i, double time)
        {
            var (since, group) = (_plateSince[i], _plates[i]);
            var place = Fight.PlaceOnGlass(_field, _mine[i / Hands.Items]);
            // It comes out of its middle and goes back there, never larger than its place. Never half gone: nobody can read that.
            group.Scale = 1 - .25f * Math.Max(0, 1 - since / .12f) - .5f * Math.Max(0, 1 - (PlateSeconds - since) / .12f);
            var wants = new Box(place.X - group.Box.Width / 2, place.HeadY - 62, group.Box.Width, group.Box.Height);
            // The name of an enemy often hangs a little into its place. Then it comes a little nearer to the head, before it goes aside (T-250).
            if (_berths[i].Put(_board, wants, time, gap: Nearer) is { } box) (group.X, group.Y) = (box.X, box.Y);
            else group.On = false;
        }

        private void Moments(Sheet sheet)
        {
            var (element, box) = At("Way");
            // It hangs at the top: the name of the stage, the line, which battle. The band behind it is dark before the field is.
            _way = sheet.Add("Way", box);
            _wayLine = new Box(box.X, box.MiddleY + 171, box.Width, 12);
            var ends = new Box(box.X - 74, _wayLine.Y - 66, box.Width + 145, 50);
            var count = new Box(box.X, box.MiddleY + 209, box.Width, 50);
            _way.Picture("/Band", new Box(0, 0, sheet.Glass.Width, count.Bottom + 24), "ground", "scrim");
            _way.Word("/Stage", box, "section", "center", _stage);
            _wayCount = _way.Word("/Count", count, element.Role ?? "label", "center", "-");
            _way.Picture("/Line", _wayLine.Grown(3), "bar", "edge");
            _wayGone = _way.Picture("/Gone", _wayLine, "bar_fill", "ready");
            // The party walks to the left, so the first battle stands at the right.
            var waves = Fight.State.WaveCount;
            _wayStops = Enumerable.Range(0, waves).Select(i => _way.Picture("/Stop " + (i + 1), Stop(i, waves).Grown(i == waves - 1 ? 10 : 2), "orb", "edge")).ToArray();
            // Who waits at the end is worth more than the others.
            _way.Picture("/End", Stop(waves - 1, waves).Grown(2), "icon_raid", "danger");
            _way.Word("/Start", new Box(ends.MiddleX, ends.Y, ends.Width / 2, ends.Height), "button", "right", Words[TextIds.Start]);
            _way.Word("/Last", new Box(ends.X, ends.Y, ends.Width / 2, ends.Height), "button", "left", Words[TextIds.Last]);
            _wayMark = _way.Picture("/Mark", Stop(0, waves).Grown(15), "icon_blade", "sign");
            (element, box) = At("Opening");
            _opening = sheet.Add("Opening", box);
            _opening.Word("/Stage", new Box(box.X - 100, box.Y - 40, box.Width + 200, 80), "title", "center", _stage);
            _opening.Word("/Count", new Box(box.X, box.Y + 46, box.Width, 50), element.Role ?? "label", "center", Words.Table.Text(TextIds.Opening, ("wave", 1), ("waves", waves)));
            _saidWave = -1;
        }

        private Covers? _wayCovers, _wordsCover;
        private int _saidWave;
        private bool _wasBlack, _glowAsks;
        private float _glowShines = 1;

        private Box Stop(int wave, int waves) => new Box(_wayLine.Right - (waves < 2 ? 0 : _wayLine.Width * wave / (waves - 1)) - 17, _wayLine.MiddleY - 17, 34, 34);

        private void DrawMoment(double time)
        {
            var moment = Fight.Moment;
            var age = (float)(time - moment.Since);
            _opening.On = moment.Kind == MomentKind.Opening;
            if (_opening.On) _opening.Alpha = Math.Min(1, Math.Min(age / OpeningFade, (moment.Ticks - age) / OpeningFade));
            _way.On = moment.Kind == MomentKind.Between;
            if (_way.On)
            {
                // The line is gone when the large word strikes: both stand in the sky.
                _way.Alpha = Math.Min(moment.LineAtTime(time), moment.LeadsToTheLast ? (float)Math.Min(1, Math.Max(0, (moment.Since + LastFrom - time) / LineGoes)) : 1);
                var at = _wayLine.Right - _wayLine.Width * moment.MarkAtTime(time);
                _wayMark.Box = new Box(at - 32, _wayLine.MiddleY - 32, 64, 64);
                _wayGone.Box = new Box(at, _wayLine.Y, _wayLine.Right - at, _wayLine.Height);
                for (var i = 0; i < _wayStops.Length; i++)
                {
                    var isPassed = _wayStops[i].Drawn.MiddleX > at + 1;
                    (_wayStops[i].Picture, _wayStops[i].Tint) = isPassed ? ("orb_on", "ready") : ("orb", "edge");
                }
                if (_saidWave != moment.Wave)
                {
                    _saidWave = moment.Wave;
                    _wayCount.Say(Words.Table.Text(TextIds.Opening, ("wave", moment.Wave + 1), ("waves", moment.Waves)));
                }
            }
            var since = (float)(time - _lastSince) / SimInfo.TicksPerSecond;
            // Never over a cut-in: both are red and both say something. It waits until that is gone, and whoever could not read it yet sees it from the beginning (T-274). In a room no cut-in holds the
            // time, so what the last gate lets through is asked too.
            var isBehind = (Fight.Clock.Holds & Hold.CutIn) != 0 || Fight.Gate.Hides(LightSheet.CutIn, new LightBox(0, 0, _field.Width, _field.FieldHeight)) > OfACutIn || Fight.Gate.Hides(LightSheet.CutIn, LightOf(_last.Place)) > OfACutIn;
            if (isBehind && since >= -LastWaits / SimInfo.TicksPerSecond)
            {
                var again = time + LastWaits;
                _lastSince = since < LastRead && again + LastSeconds * SimInfo.TicksPerSecond <= _lastBy ? again : double.NegativeInfinity;
                since = -1;
            }
            if (End.Phase != EndPhase.Fighting) since = -1;
            if (_last.NeedsAPlace(since)) PutInTheSky(_last);
            _last.Draw(since, LastSeconds - BigWord.Length(0, WordWay.Strike), Calm, Fight.Flashes, IsStill);
        }

        /// <summary>
        /// The large words stand in the sky: under the buttons and over the highest head (R120: the word of a victory hid a hero completely). Where there is not room enough for all of it the buttons step back
        /// for it, as they do for a painting.
        /// </summary>
        private void PutInTheSky(BigWord word)
        {
            var foot = _field.BandTop;
            for (var i = 0; i < Fight.Figures.Count; i++)
            {
                var figure = Fight.Figures[i];
                if (figure.Unit.Present && figure.Unit.Alive) foot = Math.Min(foot, Fight.PlaceOnGlass(_field, figure).HeadY);
            }
            foot -= OverHead;
            var top = Math.Max(At("Menu").Box.Bottom, _loot.IsOn ? _loot.Place.Bottom : 0) + UnderButtons;
            _isOverButtons = foot - top < word.Wants;
            word.Stand(_isOverButtons ? Sheet.Glass.Above + UnderButtons : top, foot);
        }

        private const float OverHead = 14, UnderButtons = 8;
        private bool _isOverButtons;

        private void DrawEnd()
        {
            var isWon = End.Outcome == BattleOutcome.Victory;
            if ((isWon ? _victory : _defeat) is var word && word.NeedsAPlace(End.WordComes)) PutInTheSky(word);
            _shine.Draw(isWon ? End.WordSince : -1, Calm, _victory.Lower);
            _victory.Draw(isWon ? End.WordComes : -1, EndFlow.WordStays, Calm, Fight.Flashes);
            _defeat.Draw(isWon ? -1 : End.WordComes, EndFlow.WordStays, Calm, Fight.Flashes);
            _endDark.On = End.Dark > 0;
            _endDark.Alpha = End.Dark;
        }

        private void Ring(float x, float y)
        {
            var i = _nextRing;
            _nextRing = (i + 1) % Rings;
            (_rings[i].X, _rings[i].Y, _ringSince[i]) = (x, y, 0);
        }

        private void DrawFingers(float seconds)
        {
            for (var i = 0; i < Rings; i++)
            {
                var way = Math.Min(1, _ringSince[i] / RingSeconds);
                _rings[i].On = way < 1;
                _rings[i].Scale = .5f + .6f * way;
                _rings[i].Alpha = 1 - way;
                _ringSince[i] += seconds;
            }

            if (_glowAsks) _glowShines = Calm < 1 || !Fight.Flashes.Ask() ? NoFlash : 1; // too faint to be a flash, and still to be seen
            _glowAsks = false;
            _glow.Draw(_glowSince, Math.Min(Calm, _glowShines));
            _glowSince += seconds;

            var isDragged = Gestures.TryDrag(out var item, out var x, out var y, out var over) && Hands.Dragged.Equals(item);
            for (var i = 0; i < _columns.Length; i++)
            {
                _columns[i].On = isDragged && Hands.Takes(i);
                _columns[i].Alpha = i == over ? 1 : .55f + .25f * CardPanel.Wave(_now, .9f);
            }
            _hand.On = isDragged;
            if (!isDragged) return;
            var facts = _items[item.Row * _mine.Length + item.Column]!.Facts;
            (_handIcon.Picture, _hand.X, _hand.Y) = (facts.Picture, x, y - 40); // over the finger, not under it
        }

        /// <summary>The text of an item or of what works on a unit, over the field as long as the finger rests.</summary>
        private void Reading()
        {
            // A lesson says what to do with this card. What works on him, or that nothing does, would lie over the giant and say something else (T-270).
            var place = Hands.IsTaught && Hands.Reading.Kind == PlaceKind.Card ? default : Hands.Reading;
            if (place.Equals(_read) && (_reading != null || place.Kind == PlaceKind.None)) return;
            if (_reading != null) Sheet.Remove(_reading);
            _reading = null;
            _read = place;
            if (place.Kind != PlaceKind.None) Open(place);
        }

        /// <summary>Apart from the above, which runs in each picture: what the small functions in here share is garbage.</summary>
        private void Open(TouchPlace place)
        {
            var (element, box) = At("Reading");
            var e = element.Copy();
            var figure = _mine[place.Column];
            var lines = place.Kind == PlaceKind.Item
                ? Words.Lines(figure.Unit.Config.ActionIn(Hands.SlotOf(place))!, Fight.Rules).ToArray()
                : Words.Running(figure.Unit, Fight.State.Tick, Fight.State.Units, Fight.Rules).ToArray();
            e.Text = place.Kind == PlaceKind.Item ? _items[place.Row * _mine.Length + place.Column]!.Facts.Name : Words.NameOf(figure.Id);
            if (lines.Length == 0) lines = new[] { Words[TextIds.NoEffects] };
            // As high as its words need, from the edge of the glass to the cards at most. Then the last ones are counted.
            var role = Look.Role(ReadingRole);
            float room = _field.FieldHeight - Sheet.Glass.Above, row = role.Size * Wrap.Lead;
            var shown = lines.Length;
            int Rows(string text) => Wrap.Lines(text, box.Width - ReadingSides, t => _width(t, ReadingRole)).Count;
            // Where one sentence needs two rows, a free one shows where the next begins. If there is room for that.
            var between = lines.Any(l => Rows(l) > 1) ? "\n\n" : "\n";
            string Text() => string.Join(between, shown == lines.Length ? lines : lines.Take(shown).Append(Words.Table.Text(TextIds.AndMore, ("count", lines.Length - shown))));
            float High() => ReadingRest + row * Rows(Text());
            if (High() > room) between = "\n";
            while (shown > 1 && High() > room) shown--;
            e.Text2 = Text();
            var high = Math.Max(ReadingLeast, High());
            var top = Math.Max(Sheet.Glass.Above, Math.Min(box.MiddleY - high / 2, _field.FieldHeight - high));
            _reading = Sheet.Add(e, new Box(box.X, top, box.Width, high));
        }

        // Of the pop-up of the kit: how its words are written, and what is beside them, and over and under them. ScreenshotTests.EveryTextOfAnItemHasRoom looks whether that is so.
        private const string ReadingRole = "body";
        private const float ReadingSides = 96, ReadingRest = 180, ReadingLeast = 300;
    }
}
