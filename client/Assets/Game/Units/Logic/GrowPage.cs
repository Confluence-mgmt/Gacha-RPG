using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.App;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;
using Grpc.Core;

namespace Game.Units
{
    /// <summary>
    /// A page on which something grows: choose what for, see the old and the new values, tap once, watch it happen. The server says
    /// what a step does and what is missing (its preview); here is no rule and no price. Every step goes the same way: Ask gets the preview of what is chosen, and
    /// the main button is dull until that is there and says yes. So a tap never does something that was not on the screen.
    /// </summary>
    public abstract class GrowPage : MenuPage
    {
        /// <summary>
        /// After the answer, in milliseconds, as measured in the recording: light from the places, a flash on the figure, the word beside the values.
        /// Then the figure says something, the values are at their end at once, and the bar runs one step after the other. At each step it
        /// reaches, UpFor long, two words come letter by letter.
        /// </summary>
        public const float Threads = 1000, Flash = 1500, WordFrom = 1400, WordTo = 3000, RunFrom = 2700, StepTime = 900, SaysFrom = 3000, SaysTo = 6000, UpFor = 800, UpComes = 350;

        /// <summary>For so long after the show the main button does not hear: a tap that was meant for the show came too late, or was the second half of a double tap.</summary>
        public const float Deaf = 500;
        private const float FlashFrom = Threads - 200;
        private const float Share = .6f; // of a step in which the bar runs. The rest it stands.
        private const int MostSteps = 5;

        private GrowSheet? _before;
        private string _word = "", _says = "";
        private float _since, _deaf;
        private int _steps, _phase, _asked;
        private float[][] _from = Array.Empty<float[]>();

        /// <summary>What is on it now. Null: the server has not said it yet.</summary>
        protected abstract GrowSheet? Sheet();

        /// <summary>What is missing, in a few words on the button. Null: it can be done.</summary>
        protected abstract string? Missing { get; }

        /// <summary>The words of the button when all is there.</summary>
        protected abstract string Does { get; }

        /// <summary>Why it does not go, with more words than the button has room for. Null: the button says it all.</summary>
        protected virtual string? Why => null;

        /// <summary>The main button, and all is there. It asks before anything is lost that cannot come back.</summary>
        protected abstract void Do();

        /// <summary>A place for material was tapped.</summary>
        protected virtual void Choose(int place) { }
        protected virtual void Fill() { }
        protected virtual void Step(int way) { }
        protected virtual void TagTapped() { }
        protected virtual void InfoTapped() { }

        /// <summary>Loads how the thing is now, and then the preview of what is chosen.</summary>
        protected abstract Task AskAsync(Func<bool> still);

        public sealed override string? Main => Missing ?? Does;
        public sealed override bool MainReady => Missing == null;
        public sealed override bool MainWaits => Waiting;

        /// <summary>How the thing is, or the preview of what is chosen, is on its way.</summary>
        protected virtual bool Waiting => false;

        /// <summary>The values are running: it happened a moment ago.</summary>
        public bool Running => _before != null;

        public sealed override Task LoadAsync() => AgainAsync();

        /// <summary>Something else is chosen: the old preview does not count any more, and an answer to an older question is not heard.</summary>
        protected void Again() => Desk.Load(this);

        private Task AgainAsync()
        {
            var asked = ++_asked;
            return AskAsync(() => asked == _asked);
        }

        public sealed override IEnumerable<Element> Parts()
        {
            var sheet = Sheet();
            if (sheet == null)
            {
                yield return Make.Part("Coming/Name", "name-plate", "top", 40, 615, 424, 58, e => e.State = State.Loading);
                yield return Make.Part("Coming/Values", "panel", "amid", 40, 886, 520, 460, e => e.State = State.Loading);
                yield return Make.Part("Coming/Places", "panel", "bottom", 4, 1552, 1072, 333, e => e.State = State.Loading);
                yield break;
            }
            // Anew for each thing that he chooses.
            var brings = _before != null || Missing != null || Still?.Invoke() == true ? "" : string.Join(" ", sheet.Values.Select(v => Grows(v) ? v.Then : null));
            if (brings != _brings) (_brings, _beat, _beating) = (brings, 0, brings == "" ? Array.Empty<int>() : Enumerable.Range(0, sheet.Values.Length).Where(i => Grows(sheet.Values[i])).ToArray());
            foreach (var e in Frame(sheet)) yield return e;
            foreach (var e in Moving(sheet)) yield return e;
            if (_before == null) yield break;
            if (_phase == 0)
                foreach (var e in Lights()) yield return e;
            if (WordStands)
            {
                // Where the material lay, for it is used up: there the word has the whole width, and lies neither on him nor on the values.
                yield return Make.Part("Word/Band", "panel", "bottom", 4, 1562, 1072, 323);
                // A tap there ends the show, as one on the places does.
                yield return Make.Part("Word/Light", "art", "bottom", 90, 1574, 900, 300, e => (e.Art, e.HitNumbers) = ("strip_light", new float[] { 4, 1562, 1072, 323 }));
                yield return Word();
            }
            if (_phase != 3) yield break;
            // Over his head, beside the title: it lies neither on him nor on the values. It goes by itself at SaysTo.
            yield return Make.Part("Says", "panel", "top", 650, 384, 420, 112);
            yield return Make.Text("Says/Words", "top", 664, 390, 392, 100, _says, "body", "center", true);
        }

        public sealed override void Tapped(string id)
        {
            if (Running)
            {
                if (id == MenuFrame.Main && _since < Threads) return; // the second half of a double tap
                // Nobody has to wait for it: any tap shows how it ends, and does what it says as well. Only not the one that pays: that button shows
                // a price only now.
                _before = null;
                Show();
                if (id == MenuFrame.Main)
                {
                    _deaf = Deaf;
                    return;
                }
            }
            if (id == MenuFrame.Main && _deaf > 0) return;
            var step = id.Split('/');
            switch (step[0])
            {
                case MenuFrame.Main:
                    if (Missing == null) Do();
                    else if (Why is { } why) Desk.Open(new MessagePopUp(Does, why, Desk.Words.Text(TextIds.Shut)));
                    break;
                case "Place":
                    Choose(int.Parse(step[1]));
                    break;
                case "Fill":
                    Fill();
                    break;
                case "Less":
                    Step(-1);
                    break;
                case "More":
                    Step(1);
                    break;
                case "Tag":
                    TagTapped();
                    break;
                case "Info":
                    InfoTapped();
                    break;
            }
        }

        public override void Tick(float milliseconds)
        {
            _deaf -= milliseconds;
            if (_before == null)
            {
                if (_beating.Length == 0) return;
                _beat += milliseconds;
                if (!_due.Tick(milliseconds)) return;
                var more = 5 * (float)Math.Sin(2 * Math.PI * (_beat % BeatFor) / BeatFor);
                if (Sheet() is { } now)
                    foreach (var i in _beating) Change(Arrow(now, i, more));
                return;
            }
            _since += milliseconds;
            var end = Math.Max(SaysTo, RunFrom + StepTime * (_steps - 1 + Share) + UpFor);
            Hear(_since - milliseconds);
            var phase = _since < Flash ? 0 : _since < RunFrom ? 1 : _since < WordTo ? 2 : _since < SaysTo ? 3 : 4;
            var sheet = Sheet();
            if (_since >= end || sheet == null)
            {
                _before = null;
                _deaf = Deaf;
                Show();
                return;
            }
            if (phase != _phase)
            {
                _phase = phase;
                Show();
                return;
            }
            foreach (var e in _phase == 0 ? Lights() : _since >= RunFrom ? Moving(sheet) : Array.Empty<Element>()) Change(e);
            if (_phase == 1) Change(Word());
        }

        /// <summary>The light, the word, and each step at the moment its two words come. before: how far the show was one picture ago.</summary>
        private void Hear(float before)
        {
            bool Now(float at) => before < at && _since >= at;
            if (Now(FlashFrom)) Cues.Say(Cue.Flash);
            if (Now(Flash)) Cues.Say(Cue.GrowWord);
            for (var i = 0; i < _steps; i++)
                if (Now(RunFrom + (i + Share) * StepTime)) Cues.Say(Cue.LevelUp);
        }

        /// <summary>
        /// It is done: the values run from how they were to how they are. before: the sheet right before the answer was put in.
        /// steps: how many it went up, such as levels. from: the places that the material lay on.
        /// </summary>
        protected void Celebrate(GrowSheet before, string word, string says, int steps)
        {
            _before = before;
            (_word, _says) = (word, says);
            _steps = Math.Max(1, Math.Min(MostSteps, steps));
            _since = 0;
            _phase = 0;
            Cues.Say(Cue.Grow);
            _from = Enumerable.Range(0, before.Places.Length).Where(i => before.Places[i].Icon != null || before.Places[i].Card != null).Select(PlaceAt).ToArray();
            Show();
        }

        /// <summary>
        /// Sends a step whose preview is on the screen. The first tap wins, and what the server answers is what is shown. When something is not as it was
        /// seen, the page asks again and the player decides anew: nothing is ever tapped for him.
        /// </summary>
        protected void Send<TRequest, TReply>(TRequest request, Func<Game.Net.GameConnection, TRequest, MagicOnion.UnaryResult<TReply>> call, Action<TReply> done, Action<RpcException> refused, Action lost)
            where TRequest : IChangeRequest => _ = Desk.ChangeAsync(request, call, done, e =>
            {
                refused(e);
                Again();
                return false;
            }, () =>
            {
                lost();
                Again();
            });

        /// <summary>Said, and with that every value is at its end.</summary>
        private bool Told => _before == null || _since >= SaysFrom;

        /// <summary>How far the bar has run, 0 to 1: a step, a short stand, the next step.</summary>
        private float Run
        {
            get
            {
                if (_before == null) return 1;
                var steps = Math.Max(0, (_since - RunFrom) / StepTime);
                var whole = (float)Math.Floor(steps);
                return Math.Min(1, (whole + Math.Min(1, (steps - whole) / Share)) / _steps);
            }
        }

        /// <summary>He has more levels than before the step. A boost or a break says its own word, and never that his level went up.</summary>
        private bool Rises => _before?.Level is { } before && Sheet()?.Level is { } now && now.Now > before.Now;

        /// <summary>How full a bar is that begins anew with each step: to its end, a short stand, from nothing again, and after the last one to where it is now.</summary>
        private float Filling(float from, float to)
        {
            var steps = Math.Max(0, (_since - RunFrom) / StepTime);
            var step = Math.Min(_steps - 1, (int)steps);
            var part = (steps - step) / Share;
            if (part < 1) return (step == 0 ? from : 0) + (1 - (step == 0 ? from : 0)) * part;
            var rest = (_since - RunFrom - (step + Share) * StepTime - FullFor) / (UpFor - FullFor);
            return step < _steps - 1 || rest < 0 ? 1 : Math.Min(1, rest) * to;
        }

        /// <summary>The words of the show stand where the plate with his level is.</summary>
        private bool InTheWords => _before != null && _phase > 0;

        /// <summary>The large word has the place of the material.</summary>
        private bool WordStands => _before != null && (_phase == 1 || _phase == 2);

        private static float[] PlaceAt(int place) => new[] { 32f + 211.5f * place, 1618, 160, 160 };

        /// <summary>Lines, values and plates follow each other, and their dark plate ends with the last of them (T-245): a taller phone shows more of the stage and no empty plane.</summary>
        private static float ValuesAt(GrowSheet s) => 629 + 68 * s.Lines.Length;
        private static float ValueAt(GrowSheet s, int i) => ValuesAt(s) + 52 + 45 * i;
        private static float PlatesAt(GrowSheet s) => ValueAt(s, s.Values.Length) + 16;
        private static float PlateAt(GrowSheet s, int i) => PlatesAt(s) + 48 + 60 * i;
        private static float PlaneEnds(GrowSheet s) => 26 + (s.Plates.Length == 0 ? ValueAt(s, s.Values.Length) : PlateAt(s, s.Plates.Length) - 9);

        private IEnumerable<Element> Frame(GrowSheet s)
        {
            var words = Desk.Words;
            // He stands before the plate of the values: a fist or a long weapon may lie over its edge.
            foreach (var e in TeamStrip.Stage(s.Unit, s.Element, s.Ascended, s.Picture, s.PictureTint))
            {
                if (e.Id == "Platform") yield return Make.Part("Quiet", "art", "top", 0, 526, 556, PlaneEnds(s) - 526, q => q.Art = "grow_panel");
                yield return e;
            }
            if (s.Element != null) yield return Make.Part("Element", "element-badge", "top", 36, 551, 54, 54, e => e.Icon = s.Element);
            yield return Make.Text("Name", "top", s.Element != null ? 97 : 36, 551, s.Element != null ? 310 : 370, 56, s.Name, "label");
            for (var i = 0; i < s.Lines.Length; i++)
            {
                var y = 615 + 68 * i;
                var line = s.Lines[i];
                yield return Make.Part("Line/" + i, "name-plate", "top", 40, y, 404, 58);
                yield return Make.Text("Line/" + i + "/Name", "top", 66, y + 4, 190, 50, line.Name, "small");
                if (_before == null && Grows(line)) yield return Make.Part("Line/" + i + "/Arrow", "art", "top", 446, y + 17, 24, 24, e => (e.Art, e.Tint) = ("icon_next", "gain"));
            }
            yield return Make.Part("Info", "icon-button", "top", 632, 540, 70, 70, e => (e.Form, e.Icon) = ("round", "info"));
            yield return Make.Text("ValuesTitle", "top", 40, ValuesAt(s), 520, 42, s.ValuesTitle, "rule");
            for (var i = 0; i < s.Values.Length; i++)
            {
                yield return Make.Text("Value/" + i + "/Name", "top", 58, ValueAt(s, i), 150, 44, s.Values[i].Name, i < UnitPage.ValueRoles.Length ? UnitPage.ValueRoles[i] : "label");
                if (_before == null && Grows(s.Values[i])) yield return Arrow(s, i, 0);
            }
            if (s.PlatesTitle != null) yield return Make.Text("PlatesTitle", "top", 40, PlatesAt(s), 520, 42, s.PlatesTitle, "rule");
            for (var i = 0; i < s.Plates.Length; i++)
            {
                var (text, then, tint, later) = s.Plates[i];
                var y = PlateAt(s, i);
                yield return Make.Part("Plate/" + i, "name-plate", "top", 28, y, 220, 51, e => (e.Text, e.Role, e.Tint) = (text, "small", tint));
                if (then == null) continue;
                if (later)
                {
                    yield return Make.Text("Plate/" + i + "/Then", "top", 270, y, 270, 51, then, "quiet");
                    continue;
                }
                yield return Make.Part("Plate/" + i + "/Arrow", "art", "top", 261, y + 8, 34, 34, e => (e.Art, e.Tint) = ("icon_next", "ready"));
                yield return Make.Part("Plate/" + i + "/Then", "name-plate", "top", 308, y, 220, 51, e => (e.Text, e.Role, e.Tint) = (then, "small", tint));
            }
            if (s.Level != null && !InTheWords) yield return Make.Part("Level/Plate", "name-plate", "amid", TeamStrip.GrowMiddle - 100, 1208, 200, 54);
            if (s.Tag != null && _before == null) yield return Make.Part("Tag", "second-button", "amid", 656, 1268, 380, 76, e => (e.Text, e.Role, e.Tint) = (s.Tag, "small", "title"));
            if (s.HasSteps)
            {
                yield return Make.Part("Less", "icon-button", "bottom", 580, 1388, 124, 124, e => (e.Icon, e.Tint) = ("minus", s.AtLeast ? "off" : null));
                yield return Make.Part("More", "icon-button", "bottom", 940, 1388, 124, 124, e => (e.Icon, e.Tint) = ("plus", s.AtMost ? "off" : null));
            }

            if (WordStands) yield break; // where the material lay
            yield return Make.Part("Panel", "panel", "bottom", 4, 1562, 1072, 323);
            yield return Make.Text("PlacesTitle", "bottom", 40, 1566, 1000, 48, s.PlacesTitle, "label");
            // What nobody can use is no place with a lock, but one line that says why.
            var open = s.Places.TakeWhile(p => !p.Closed).ToArray();
            for (var i = 0; i < open.Length; i++) yield return Place(i, open[i]);
            if (s.PlacesLine != null) yield return Make.Text("PlacesLine", "bottom", PlaceAt(open.Length)[0] + 8, 1644, 1000 - PlaceAt(open.Length)[0], 108, s.PlacesLine, "body", "left", true);
            if (s.CanFill) yield return Make.Part("Fill", "second-button", "bottom", 24, 1800, 270, 82, e => (e.Text, e.Role) = (words.Text(TextIds.Fill), "label"));
            if (s.CanFill && s.FillText != null && s.Cost == null && _before == null) yield return Make.Text("Fill/Takes", "bottom", 310, 1798, 730, 86, s.FillText, "small", "left", true);
            if (s.Note != null && !s.CanFill) yield return Make.Text("Note", "bottom", 40, 1790, s.CostShort ? 410 : 640, 90, s.Note, "small", "left", true);
            if (s.Cost == null) yield break;
            yield return Make.Part("Cost", "currency-chip", "bottom", 700, 1804, 340, 64, e => (e.Icon, e.Text) = ("gold", s.Cost));
            if (s.CostShort) yield return Make.Text("Cost/Short", "bottom", 452, 1810, 240, 52, words.Text(TextIds.NotEnough), "low", "right");
        }

        private Element Place(int index, GrowPlace place)
        {
            var at = PlaceAt(index);
            var card = place.Card;
            return Make.Part("Place/" + index, card != null ? card.Part : place.Icon != null ? "item-card" : "icon-button", "bottom", at[0], at[1], at[2], at[3], e =>
            {
                if (card != null)
                {
                    (e.Form, e.Art, e.Icon, e.Icons, e.Tint, e.Text, e.Count, e.Max) = (card.Form, card.Art, card.Icon, card.Icons, card.Tint, card.Text, card.Count, card.Max);
                    return;
                }
                if (place.Icon != null)
                {
                    (e.Icon, e.Text, e.Tint) = (place.Icon, place.Text, place.Short ? "danger" : place.Tint ?? "edge");
                    return;
                }
                (e.Icon, e.Text) = ("plus", Desk.Words.Text(TextIds.Select));
            });
        }

        /// <summary>What stands behind a value: what it would be, or that it cannot be more.</summary>
        private string? Then(GrowValue v) => !Told ? null : _before == null && v.Then is { } then && then != v.Now ? v.WriteThen(then) : v.Full ? Desk.Words.Text(TextIds.Max) : null;

        /// <summary>Everything that changes in the show. While nothing runs it shows how it is and how it would be.</summary>
        private IEnumerable<Element> Moving(GrowSheet s)
        {
            var run = Run;
            long At(GrowValue now, GrowValue? before) => Told || before == null ? now.Now : before.Now;
            for (var i = 0; i < s.Lines.Length; i++)
            {
                var (y, v) = (615 + 68 * i, s.Lines[i]);
                yield return Make.Text("Line/" + i + "/Now", "top", 226, y + 4, 194, 50, v.Write(At(v, _before?.Lines.ElementAtOrDefault(i))), "number", "right");
                yield return Make.Text("Line/" + i + "/Then", "top", Grows(v) ? 472 : 452, y + 4, 90, 50, Then(v), v.Full ? "full" : "gain");
            }
            for (var i = 0; i < s.Values.Length; i++)
            {
                var (y, v) = (ValueAt(s, i), s.Values[i]);
                yield return Make.Text("Value/" + i + "/Now", "top", 190, y, 178, 44, v.Write(At(v, _before?.Values.ElementAtOrDefault(i))), "number", "right");
                yield return Make.Text("Value/" + i + "/Then", "top", 424, y, 126, 44, Then(v), v.Full ? "full" : "gain");
            }
            if (s.Star is { } star)
            {
                if (_before == null && Grows(star)) yield return Make.Part("Star/Arrow", "art", "top", 472, 565, 24, 24, e => (e.Art, e.Tint) = ("icon_next", "gain"));
                yield return Make.Part("Star", "art", "top", 412, 547, 56, 56, e => (e.Art, e.Tint) = ("icon_star", "star"));
                yield return Make.Text("Star/Now", "top", 412, 551, 56, 52, star.Write(At(star, _before?.Star)), "onStar", "center");
                yield return Make.Text("Star/Then", "top", 500, 551, 50, 52, Then(star), "gain");
            }
            if (s.Level is { } level && !InTheWords) yield return Make.Text("Level", "amid", TeamStrip.GrowMiddle - 95, 1210, 190, 50, level.Write(At(level, _before?.Level)), "number", "center");
            var full = _before == null ? s.Full : s.Anew && Rises ? Filling(_before.Full, s.Full) : _before.Full + (s.Full - _before.Full) * run;
            var more = _before == null ? Math.Max(0, s.FullThen - s.Full) : 0;
            yield return Make.Part("Bar", "progress-bar", "bottom", 24, 1512, s.HasSteps || s.Next == null ? 1032 : 660, 35, e => (e.Value, e.Lost, e.Max) = (Math.Min(1, full), Math.Min(1, more), s.Steps));
            yield return (s.HasSteps ? Make.Text("Next", "bottom", 710, 1404, 224, 92, s.Next, "small", "center", true) : Make.Text("Next", "bottom", 700, 1506, 356, 46, s.Next, "small", "right"));
            yield return Make.Text("Up", "amid", 715, 1198, 360, 70, Up(), "title");
        }

        /// <summary>Under the feet of the figure, where his level stands when nothing runs: never over the values. A letter stays where it came.</summary>
        private string? Up()
        {
            if (_before == null || !Rises) return null;
            var step = (int)Math.Floor((_since - RunFrom) / StepTime - Share);
            var age = _since - RunFrom - (step + Share) * StepTime;
            if (step < 0 || step >= _steps || age >= UpFor) return null;
            var word = Desk.Words.Text(TextIds.Up);
            return Letters(word, age, UpComes);
        }

        /// <summary>How long a fire burns, and when its ribbon leaves. The fires begin one after the other, and the ribbon of the last one arrives with Threads, however many there are.</summary>
        private const float FireFor = 380, RibbonAfter = 120, BurstFor = 420;

        /// <summary>So long a full bar stands after the last step, before it shows how far the next one is.</summary>
        private const float FullFor = 250;
        private float FireEvery => _from.Length < 2 ? 0 : Math.Min(240, 480f / (_from.Length - 1));
        private float RibbonFor => Threads - RibbonAfter - FireEvery * Math.Max(0, _from.Length - 1);

        /// <summary>The colors of the ribbons, one for each place.</summary>
        private static readonly string[] Colors = { "main", "heal", "magic", "defense", "danger" };

        /// <summary>
        /// The fire runs over the places that had something on them, each sends a ribbon of its color to the figure, and when they arrive it glows once and a ring goes out. No place gets brighter twice
        /// (R85): each fire burns once, and there is one glow.
        /// </summary>
        private IEnumerable<Element> Lights()
        {
            var (toX, toY) = (TeamStrip.GrowMiddle, TeamStrip.GrowFeet - 160);
            var flash = Math.Max(0, Math.Min(1, (_since - FlashFrom) / (Flash - FlashFrom)));
            var glow = Math.Max(2, 640 * (float)Math.Sin(Math.PI * flash));
            yield return Make.Part("Glow", "art", "amid", toX - glow / 2, toY - glow / 2, glow, glow, e => (e.Art, e.Tint) = ("grow_glow", "lost"));
            for (var i = 0; i < _from.Length; i++)
            {
                var burns = (_since - FireEvery * i) / FireFor;
                var fire = burns <= 0 || burns >= 1 ? 2 : 210 * (float)Math.Sin(Math.PI * burns);
                var (x, y) = (_from[i][0] + 80, _from[i][1] + 80);
                yield return Make.Part("Fire/" + i, "art", "bottom", x - fire / 2, y + 90 - fire * 1.2f, fire, fire * 1.2f, e => e.Art = "grow_fire");
                // And it bursts: a star of its color comes out behind the fire, once (R85), each at another place.
                var bursts = (_since - FireEvery * i - RibbonAfter) / BurstFor;
                var star = bursts <= 0 || bursts >= 1 ? 2 : 330 * (float)Math.Sin(Math.PI * bursts);
                yield return Make.Part("Burst/" + i, "art", "bottom", x - star / 2, y - star / 2, star, star, e => (e.Art, e.Tint) = ("burst", Colors[i % Colors.Length]));
                for (var tail = 0; tail < 3; tail++)
                {
                    var t = Math.Max(0, Math.Min(1, (_since - FireEvery * i - RibbonAfter - 45 * tail) / (RibbonFor - 90)));
                    // In a bow, each to another side, and the ribbon lies along it.
                    var side = i % 2 == 0 ? -160 : 120;
                    (float X, float Y) At(float at) => (x + (toX - x) * at + (float)Math.Sin(Math.PI * at) * side, y + (toY - y) * at);
                    var (now, next) = (At(t), At(t + .02f));
                    var wide = t >= 1 || t <= 0 ? 2 : 190 - 40 * tail;
                    var turn = (float)(Math.Atan2(next.Y - now.Y, next.X - now.X) * 180 / Math.PI);
                    yield return Make.Part("Light/" + i + "/" + tail, "art", "amid", now.X - wide / 2f, now.Y - wide / 10f, wide, wide / 5f, e => (e.Art, e.Tint, e.Turn) = ("grow_ribbon", Colors[i % Colors.Length], turn));
                }
            }
            var ring = Math.Max(2, 520 * (float)Math.Sin(Math.PI * flash));
            yield return Make.Part("Flash", "art", "amid", toX - ring / 2, toY - ring / 2, ring, ring, e => (e.Art, e.Tint) = ("tap_ring", "lost"));
        }

        /// <summary>What was done, letter by letter over the whole width, as large as a word of the fight. A letter stays where it came.</summary>
        private Element Word()
        {
            // A long one is smaller, from its first letter on, and each stands in the middle.
            const float From = 20, Room = 1040;
            var role = PlayerNames.Role(Desk.Look, _word, Room, "battle", "mainBig", "title");
            var wide = PlayerNames.Wide(_word) * Desk.Look.Role(role).Size;
            var left = Math.Max(0, (Room - wide * .92f) / 2); // Wide is on the safe side, and the letters take a little less
            return Make.Text("Word", "bottom", From + left, 1630, Room - left, 190, Letters(_word, _since - Flash, WordComes), role);
        }

        private static string Letters(string word, float age, float all) => word.Substring(0, Math.Max(1, Math.Min(word.Length, 1 + (int)(age / all * word.Length))));

        /// <summary>
        /// Something is chosen and can be done: the arrows to the new values beat slowly for as long as it lies there, so that the page goes on inviting. They only get a little larger and
        /// smaller, and stand still for a player who wants less movement.
        /// </summary>
        private int[] _beating = Array.Empty<int>();
        private string _brings = "";

        /// <summary>The player wants less movement. UnitsFeature sets it, a test its own.</summary>
        public static Func<bool>? Still { get; set; }

        private const float BeatFor = 1200, WordComes = 260;
        private float _beat;
        private Beat _due;

        private static bool Grows(GrowValue value) => value.Then is { } then && then != value.Now;

        private static Element Arrow(GrowSheet s, int i, float more) => Make.Part("Value/" + i + "/Arrow", "art", "top", 380 - more, ValueAt(s, i) + 6 - more, 32 + 2 * more, 32 + 2 * more, e => (e.Art, e.Tint) = ("icon_next", "gain"));
    }
}
