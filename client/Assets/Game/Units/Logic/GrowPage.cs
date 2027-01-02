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
        public override bool HasScene => true;

        /// <summary>
        /// After the answer, in milliseconds: the material flies to the figure, which lights up once; then the word, and while it stands there the bar runs through the levels and every number counts up to what it
        /// is now, with the gain beside it. All of it in less than 2.5 s (the recording takes 9), and a tap ends it. What the figure says stays a little longer and holds nobody up.
        /// </summary>
        public const float Threads = 600, Flash = 900, RunFrom = 900, RunFor = 1300, End = 2400, SaysFor = 3000, WonFor = 1000;

        /// <summary>For so long after the show the main button does not hear: a tap that was meant for the show came too late, or was the second half of a double tap.</summary>
        public const float Deaf = 500;

        /// <summary>So soon after the answer a tap on the main button is the second half of a double tap, and ends nothing.</summary>
        private const float DoubleTap = 300;
        private const float FlashFrom = Threads - 200;
        private const int MostSteps = 5;

        private GrowSheet? _before;

        /// <summary>How it was before, after the show too: what he won stays beside the values until the next tap. Level and bar say after a moment what the same again would bring.</summary>
        private GrowSheet? _won;
        private float _wonFor;
        private bool WonNow => _won != null && _wonFor > 0;
        private string _word = "", _says = "";
        private float _since, _deaf, _saysFor;

        /// <summary>How long no finger came, and that what lies there was laid ready again and not chosen: a tap of the same quick series never pays for it.</summary>
        private float _rested;
        private bool _byItself;

        /// <summary>The main button does not hear: a tap now belongs to the series that ended the show. Each tap starts the rest anew.</summary>
        private bool _dull;
        private bool Rests => _deaf > 0 || _byItself && _rested < Deaf;
        private int _steps, _phase, _asked;
        private float[][] _from = Array.Empty<float[]>();
        private (string Art, string? Tint)[] _used = Array.Empty<(string, string?)>();

        /// <summary>What is on it now. Null: the server has not said it yet.</summary>
        protected abstract GrowSheet? Sheet();

        /// <summary>What is missing, in a few words on the button. Null: it can be done.</summary>
        protected abstract string? Missing { get; }

        /// <summary>The words of the button when all is there.</summary>
        protected abstract string Does { get; }

        /// <summary>Why it does not go, with more words than the button has room for. Null: the button says it all.</summary>
        protected virtual string? Why => null;

        /// <summary>It happens seldom and is a size larger: the stars, the light, and rays that turn behind him.</summary>
        protected virtual bool IsGreat => false;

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

        /// <summary>What it costs now, and what is chosen for it.</summary>
        private string? _pays;

        public sealed override string? Main => Missing ?? Does;
        public sealed override string? MainMeans => _pays;

        /// <summary>Dull too while it does not hear (T-280): what is dull never pays. What is gold pays at the first tap; on a slow line it stays gold until the answer is there, and a second tap in between pays nothing more.</summary>
        public sealed override bool MainReady => Missing == null && !Running && !Rests;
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

        /// <summary>Once there was a show, nothing slides in any more: word and material change places at once, and no hole is left between them.</summary>
        private bool _shown;

        public sealed override IEnumerable<Element> Parts()
        {
            foreach (var e in All())
            {
                if (_shown) e.Held = true;
                yield return e;
            }
        }

        private IEnumerable<Element> All()
        {
            var sheet = Sheet();
            if (sheet == null)
            {
                yield return Make.Part("Coming/Name", "name-plate", "top", 40, 615, 424, 58, e => e.State = State.Loading);
                yield return Make.Part("Coming/Values", "panel", "amid", 40, 886, 520, 460, e => e.State = State.Loading);
                yield return Make.Part("Coming/Places", "panel", "bottom", 4, 1552, 1072, 333, e => e.State = State.Loading);
                yield break;
            }
            _dull = Rests;
            _pays = sheet.Cost + " " + string.Join(" ", sheet.Places.Select(p => p.Card?.Means ?? p.Icon + p.Text)); // the frame asks for it after the parts
            // Anew for each thing that he chooses.
            var brings = _before != null || _won != null || Missing != null || Still?.Invoke() == true ? "" : string.Join(" ", sheet.Values.Select(v => Grows(v) ? v.Then : null));
            if (brings != _brings) (_brings, _beat, _beating) = (brings, 0, brings == "" ? Array.Empty<int>() : Enumerable.Range(0, sheet.Values.Length).Where(i => Grows(sheet.Values[i])).ToArray());
            foreach (var e in Frame(sheet)) yield return e;
            foreach (var e in Moving(sheet)) yield return e;
            if (_before != null && _phase == 0)
                foreach (var e in Lights()) yield return e;
            if (WordStands)
            {
                // Over his head, beside the values: it belongs to him.
                yield return Make.Part("Word/Band", "art", "top", 560, 508, 516, 112, e =>
                {
                    (e.Art, e.Tint) = ("band_points", "support");
                    e.HitNumbers = new float[] { 560, 508, 516, 640 }; // a tap on the word or on him ends the show
                });
                yield return Word();
            }
            if (_saysFor <= 0 || _before != null && _phase == 0) yield break;
            // Over his head, beside the title: it lies neither on him nor on the values. It goes by itself.
            yield return Make.Part("Says", "panel", "top", 650, 384, 420, 112);
            yield return Make.Text("Says/Words", "top", 664, 390, 392, 100, _says, "body", "center", true);
        }

        public sealed override void Tapped(string id)
        {
            var rests = Rests;
            (_rested, _won) = (0, null); // he goes on
            if (Running)
            {
                if (id == MenuFrame.Main && _since < DoubleTap) return; // the second half of a double tap
                // Nobody has to wait for it: any tap shows how it ends, and does what it says as well. Only not the one that pays: that button shows
                // a price only now.
                (_before, _saysFor) = (null, 0);
                Show();
                if (id == MenuFrame.Main)
                {
                    _deaf = Deaf;
                    return;
                }
            }
            if (id == MenuFrame.Main && rests) return; // he has to let go of it first, and sees that (Tick)
            var step = id.Split('/');
            switch (step[0])
            {
                case MenuFrame.Main:
                    if (Missing == null) Do();
                    else if (Why is { } why) Desk.Open(new MessagePopUp(Does, why, Desk.Words.Text(TextIds.Shut)));
                    break;
                case "Place":
                    _byItself = false;
                    Choose(int.Parse(step[1]));
                    break;
                case "Fill":
                    _byItself = false;
                    Fill();
                    break;
                case "Less":
                    _byItself = false;
                    Step(-1);
                    break;
                case "More":
                    _byItself = false;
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
            _rested += milliseconds;
            if (!Running && _dull != Rests) Show(); // whatever was tapped: the button looks as it hears
            if (WonNow && (_wonFor -= milliseconds) <= 0)
            {
                Show();
                return;
            }
            if (_saysFor > 0 && (_before == null || _phase > 0) && (_saysFor -= milliseconds) <= 0 && _before == null)
            {
                Show();
                return;
            }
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
            var ran = Run;
            _since += milliseconds;
            Hear(_since - milliseconds, ran);
            var sheet = Sheet();
            if (_since >= End || sheet == null)
            {
                (_won, _wonFor, _before) = (_before, WonFor, null);
                _deaf = Deaf;
                Show();
                return;
            }
            var phase = _since < Flash ? 0 : 1;
            if (phase != _phase)
            {
                _phase = phase;
                Show();
                return;
            }
            foreach (var e in _phase == 0 ? Behind().Concat(Lights()) : Moving(sheet)) Change(e);
            if (_phase == 0) return;
            Change(Word());
            if (_since < Flash + 400) Change(Hops(TeamStrip.Stage(sheet.Unit, sheet.Element, sheet.Ascended, sheet.Picture, sheet.PictureTint).First(e => e.Id == "Picture")));
            if (IsGreat && !IsQuiet) Change(Rays());
        }

        /// <summary>The light, the word, and each step at the moment it is reached. before, ran: how far the show was one picture ago.</summary>
        private void Hear(float before, float ran)
        {
            bool Now(float at) => before < at && _since >= at;
            if (Now(FlashFrom)) Cues.Say(Cue.Flash);
            if (Now(Flash)) Cues.Say(Cue.GrowWord);
            for (var i = 1; i <= _steps; i++)
                if (ran < (float)i / _steps && Run >= (float)i / _steps) Cues.Say(Cue.LevelUp);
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
            // The quiet version begins where the word comes: nothing flies, flashes or jumps, and the values count.
            (_since, _phase) = IsQuiet ? (Flash - .01f, 1) : (0, 0);
            (_saysFor, _shown, _won, _byItself) = (SaysFor, true, null, true);
            Cues.Say(Cue.Grow);
            _from = Enumerable.Range(0, before.Places.Length).Where(i => before.Places[i].Icon != null || before.Places[i].Card != null).Select(PlaceAt).ToArray();
            _used = before.Places.Where(p => p.Icon != null || p.Card != null).Select(p => p.Card?.Art is { } art ? (art, (string?)null) : ("icon_" + (p.Card?.Icon ?? p.Icon), "sign")).ToArray();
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

        /// <summary>How far bar and numbers have run, 0 to 1.</summary>
        private float Run => _before == null ? 1 : Math.Max(0, Math.Min(1, (_since - RunFrom) / RunFor));

        /// <summary>He has more levels than before the step. A boost or a break says its own word, and never that his level went up.</summary>
        private bool Rises => (_before ?? _won)?.Level is { } before && Sheet()?.Level is { } now && now.Now > before.Now;

        /// <summary>How full a bar is that begins anew with each step: to its end, from nothing again, and in the end to where it is now.</summary>
        private float Filling(float from, float to)
        {
            if (Run >= 1) return to;
            // At the highest level the last step leaves it full: it does not run through once more.
            var way = from + (_steps - from + (to < 1 ? to : 0)) * Run;
            return way - (float)Math.Floor(way);
        }

        /// <summary>The large word has the place of the material.</summary>
        private bool WordStands => _before != null && _phase == 1;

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
                if (e.Id == "Platform" && IsGreat && WordStands && !IsQuiet) yield return Rays();
                if (e.Id == "Platform") yield return Make.Part("Quiet", "art", "top", 0, 526, 556, PlaneEnds(s) - 526, q => q.Art = "grow_panel");
                if (e.Id == "Picture" && _before != null && _phase == 0)
                    foreach (var light in Behind()) yield return light;
                yield return e.Id == "Picture" ? Hops(e) : e;
            }
            if (s.Element != null) yield return Make.Part("Element", "element-badge", "top", 36, 551, 54, 54, e => e.Icon = s.Element);
            yield return Make.Text("Name", "top", s.Element != null ? 97 : 36, 551, s.Element != null ? 310 : 370, 56, s.Name, "label");
            for (var i = 0; i < s.Lines.Length; i++)
            {
                var y = 615 + 68 * i;
                var line = s.Lines[i];
                yield return Make.Part("Line/" + i, "name-plate", "top", 40, y, 404, 58);
                yield return Make.Text("Line/" + i + "/Name", "top", 66, y + 4, 190, 50, line.Name, "small");
                if (_before == null && !WonNow && Grows(line)) yield return Make.Part("Line/" + i + "/Arrow", "art", "top", 446, y + 17, 24, 24, e => (e.Art, e.Tint) = ("icon_next", "gain"));
            }
            if (!WordStands) yield return Make.Part("Info", "icon-button", "top", 632, 540, 70, 70, e => (e.Form, e.Icon) = ("round", "info"));
            yield return Make.Text("ValuesTitle", "top", 40, ValuesAt(s), 520, 42, s.ValuesTitle, "rule");
            for (var i = 0; i < s.Values.Length; i++)
            {
                yield return Make.Text("Value/" + i + "/Name", "top", 58, ValueAt(s, i), 150, 44, s.Values[i].Name, i < UnitPage.ValueRoles.Length ? UnitPage.ValueRoles[i] : "label");
                if (_before == null && _won == null && Grows(s.Values[i])) yield return Arrow(s, i, 0);
            }
            if (s.PlatesTitle != null) yield return Make.Text("PlatesTitle", "top", 40, PlatesAt(s), 520, 42, s.PlatesTitle, "rule");
            for (var i = 0; i < s.Plates.Length; i++)
            {
                // What it opens is told with the word, and not while the material still flies.
                var (text, then, tint, later) = _before != null && _phase == 0 && i < _before.Plates.Length ? (_before.Plates[i].Item1, null, _before.Plates[i].Item3, false) : s.Plates[i];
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
            if (s.Level != null) yield return Make.Part("Level/Plate", "name-plate", "amid", TeamStrip.GrowMiddle - 100, 1208, 200, 54);
            if (s.Tag != null && _before == null) yield return Make.Part("Tag", "second-button", "amid", 656, 1268, 380, 76, e => (e.Text, e.Role, e.Tint) = (s.Tag, "small", "title"));
            if (s.HasSteps)
            {
                yield return Make.Part("Less", "icon-button", "bottom", 580, 1388, 124, 124, e => (e.Icon, e.Tint) = ("minus", s.AtLeast ? "off" : null));
                yield return Make.Part("More", "icon-button", "bottom", 940, 1388, 124, 124, e => (e.Icon, e.Tint) = ("plus", s.AtMost ? "off" : null));
            }

            yield return Make.Part("Panel", "panel", "bottom", 4, 1562, 1072, 323);
            yield return Make.Text("PlacesTitle", "bottom", 40, 1566, 1000, 48, s.PlacesTitle, "label");
            // What nobody can use is no place with a lock, but one line that says why.
            var open = s.Places.TakeWhile(p => !p.Closed).ToArray();
            for (var i = 0; i < open.Length; i++) yield return Place(i, _before != null ? new GrowPlace() : open[i]);
            if (_before != null) yield break; // no word under what flies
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
                    (e.Means, e.Form, e.Art, e.Icon, e.Icons, e.Tint, e.Text, e.Count, e.Max) = (card.Means, card.Form, card.Art, card.Icon, card.Icons, card.Tint, card.Text, card.Count, card.Max);
                    return;
                }
                if (place.Icon != null)
                {
                    (e.Means, e.Icon, e.Text, e.Tint) = (place.Icon, place.Icon, place.Text, place.Short ? "danger" : place.Tint ?? "edge");
                    return;
                }
                (e.Means, e.Icon, e.Text) = ("free", "plus", Desk.Words.Text(TextIds.Select));
            });
        }

        /// <summary>What stands behind a value: what it would be, what it has just won, or that it cannot be more.</summary>
        /// <param name="before">In the show and as long as what he won is told. Else null.</param>
        /// <param name="less">Say also what went down. Null: say nothing of it, as of the XP when they went into levels.</param>
        private string? Then(GrowValue v, GrowValue? before, bool? less = true)
        {
            if (_before == null && before == null) return v.Then is { } then && then != v.Now ? v.WriteThen(then) : v.Full ? Desk.Words.Text(TextIds.Max) : null;
            if (_before != null && _phase == 0 || before == null || less == null || v.Now == before.Now) return null;
            return v.Now > before.Now ? "+" + v.WriteThen(v.Now - before.Now) : less == true ? "-" + v.WriteThen(before.Now - v.Now) : null;
        }

        /// <summary>Everything that changes in the show. While nothing runs it shows how it is and how it would be.</summary>
        private IEnumerable<Element> Moving(GrowSheet s)
        {
            var run = Run;
            long At(GrowValue now, GrowValue? before) => before == null ? now.Now : before.Now + (long)((now.Now - before.Now) * run);
            for (var i = 0; i < s.Lines.Length; i++)
            {
                var (y, v) = (615 + 68 * i, s.Lines[i]);
                yield return Make.Text("Line/" + i + "/Now", "top", 226, y + 4, 194, 50, v.Write(At(v, _before?.Lines.ElementAtOrDefault(i))), "number", "right");
                yield return Make.Text("Line/" + i + "/Then", "top", Grows(v) ? 472 : 452, y + 4, 90, 50, Then(v, (_before ?? (WonNow ? _won : null))?.Lines.ElementAtOrDefault(i), i > 0 && s.Anew && Rises ? (bool?)null : false), _before == null && !WonNow && v.Full ? "full" : "gain");
            }
            for (var i = 0; i < s.Values.Length; i++)
            {
                var (y, v) = (ValueAt(s, i), s.Values[i]);
                yield return Make.Text("Value/" + i + "/Now", "top", 190, y, 178, 44, v.Write(At(v, _before?.Values.ElementAtOrDefault(i))), "number", "right");
                yield return Make.Text("Value/" + i + "/Then", "top", 424, y, 126, 44, Then(v, (_before ?? _won)?.Values.ElementAtOrDefault(i)), _before == null && _won == null && v.Full ? "full" : "gain");
            }
            if (s.Star is { } star)
            {
                if (_before == null && _won == null && Grows(star)) yield return Make.Part("Star/Arrow", "art", "top", 472, 565, 24, 24, e => (e.Art, e.Tint) = ("icon_next", "gain"));
                yield return Make.Part("Star", "art", "top", 412, 547, 56, 56, e => (e.Art, e.Tint) = ("icon_star", "star"));
                yield return Make.Text("Star/Now", "top", 412, 551, 56, 52, star.Write(At(star, _before?.Star)), "onStar", "center");
                yield return Make.Text("Star/Then", "top", 500, 551, 50, 52, _before == null && !WonNow ? Then(star, null) : null, "gain"); // in the show the first line says it
            }
            if (s.Level is { } level) yield return Make.Text("Level", "amid", TeamStrip.GrowMiddle - 95, 1210, 190, 50, level.Write(At(level, _before?.Level)), "number", "center");
            var full = _before == null ? s.Full : s.Anew && Rises ? Filling(_before.Full, s.Full) : _before.Full + (s.Full - _before.Full) * run;
            var more = _before == null && !WonNow ? Math.Max(0, s.FullThen - s.Full) : 0;
            yield return Make.Part("Bar", "progress-bar", "bottom", 24, 1512, s.HasSteps || s.Next == null ? 1032 : 660, 35, e => (e.Value, e.Lost, e.Max) = (Math.Min(1, full), Math.Min(1, more), s.Steps));
            // How far it is now comes with the end of the bar.
            var next = _before != null && run < 1 ? _before.Next : s.Next;
            yield return (s.HasSteps ? Make.Text("Next", "bottom", 710, 1404, 224, 92, next, "small", "center", true) : Make.Text("Next", "bottom", 700, 1506, 356, 46, next, "small", "right"));
        }

        /// <summary>How long a fire burns, and when its ribbon leaves. The fires begin one after the other, and the ribbon of the last one arrives with Threads, however many there are.</summary>
        private const float FireFor = 340, RibbonAfter = 60, BurstFor = 380;
        private float FireEvery => _from.Length < 2 ? 0 : Math.Min(160, 240f / (_from.Length - 1));
        private float RibbonFor => Threads - RibbonAfter - FireEvery * Math.Max(0, _from.Length - 1);

        /// <summary>The colors of the ribbons, one for each place.</summary>
        private static readonly string[] Colors = { "main", "heal", "magic", "defense", "danger" };

        /// <summary>
        /// The fire runs over the places that had something on them, each sends a ribbon of its color to the figure, and when they arrive it glows once and a ring goes out. No place gets brighter twice
        /// (R85): each fire burns once, and there is one glow.
        /// </summary>
        private IEnumerable<Element> Lights()
        {
            // It is measured from the foot of the page and he stands amid it: on a phone higher than drawn he is so much further up (T-279).
            var above = Math.Max(0, Desk.GlassHigh - (Placing.DrawnHeight - Placing.DrawnAbove - Placing.DrawnBelow)) / 2;
            var (toX, toY) = (TeamStrip.GrowMiddle, TeamStrip.GrowFeet - above); // at his feet: from there the light takes it up, and no trail crosses a face, whoever he is and however short the phone
            for (var i = 0; i < _from.Length; i++)
            {
                var burns = (_since - FireEvery * i) / FireFor;
                var fire = burns <= 0 || burns >= 1 ? 2 : Math.Max(2, 210 * (float)Math.Sin(Math.PI * burns));
                var (x, y) = (_from[i][0] + 80, _from[i][1] + 80);
                yield return Make.Part("Fire/" + i, "art", "bottom", x - fire / 2, y + 90 - fire * 1.2f, fire, fire * 1.2f, e => e.Art = "grow_fire");
                // And it bursts: a star of its color comes out behind the fire, once (R85), each at another place.
                var bursts = (_since - FireEvery * i - RibbonAfter) / BurstFor;
                var star = bursts <= 0 || bursts >= 1 ? 2 : Math.Max(2, (IsGreat ? 310 : 260) * (float)Math.Sin(Math.PI * bursts));
                yield return Make.Part("Burst/" + i, "art", "bottom", x - star / 2, y - star / 2, star, star, e => (e.Art, e.Tint) = ("burst", Colors[i % Colors.Length]));
                // In a bow, each to another side, and the ribbon lies along it.
                var side = i % 2 == 0 ? -160 : 120;
                (float X, float Y) On(float at) => (x + (toX - x) * at + (float)Math.Sin(Math.PI * at) * side, y + (toY - y) * at);
                // The thing itself lies there until the fire takes it, and flies at the head of its trail.
                var flies = Math.Max(0, Math.Min(1, (_since - FireEvery * i - RibbonAfter) / (RibbonFor - 90)));
                for (var tail = 0; tail < 3; tail++)
                {
                    var t = Math.Max(0, Math.Min(1, (_since - FireEvery * i - RibbonAfter - 45 * tail) / (RibbonFor - 90)));
                    var (now, next) = (On(t), On(t + .02f));
                    var wide = t >= 1 || t <= 0 ? 2 : (190 - 40 * tail) * (1 - .55f * t);
                    var turn = (float)(Math.Atan2(next.Y - now.Y, next.X - now.X) * 180 / Math.PI);
                    yield return Make.Part("Light/" + i + "/" + tail, "art", "bottom", now.X - wide / 2f, now.Y - wide / 10f, wide, wide / 5f, e => (e.Art, e.Tint, e.Turn) = ("grow_ribbon", Colors[i % Colors.Length], turn));
                }
                // From the foot of the page, as the places: on a short phone it ends a little higher on him, and begins exactly where it lay.
                var (at, size) = (On(flies), flies >= 1 ? 2 : 150 - 90 * flies);
                yield return Make.Part("Used/" + i, "art", "bottom", at.X - size / 2, at.Y - size / 2, size, size, e => (e.Art, e.Tint) = _used[i]);
            }
        }

        /// <summary>He takes it in: a light and a ring in the color of his element come once, behind him and never over him (R120).</summary>
        private IEnumerable<Element> Behind()
        {
            var (x, y) = (TeamStrip.GrowMiddle, TeamStrip.GrowFeet - 230);
            var flash = (float)Math.Sin(Math.PI * Math.Max(0, Math.Min(1, (_since - FlashFrom) / (Flash - FlashFrom))));
            var tint = _before?.Element is { } element && element != "neutral" ? "element_" + element : "lost";
            foreach (var (id, art, most) in new[] { ("Glow", "grow_glow", IsGreat ? 980 : 760), ("Flash", "tap_ring", IsGreat ? 460 : 400) })
            {
                var wide = Math.Max(2, most * flash);
                yield return Make.Part(id, "art", "amid", x - wide / 2, y - wide / 2, wide, wide, e =>
                {
                    (e.Art, e.Tint) = (art, tint);
                    if (id == "Glow") e.HitNumbers = new float[] { 560, 620, 516, 540 }; // a tap on him ends the show, also while the material flies
                });
            }
        }

        /// <summary>So many of his pixels high: the highest brow, that of u07 on a short phone, stays under the band with the word.</summary>
        private const int Jump = 9;

        /// <summary>He jumps once when the word comes, by whole pixels of his (three of the glass), and stands again. Not in the quiet version.</summary>
        private Element Hops(Element he)
        {
            var at = _before == null || IsQuiet ? 0 : Math.Max(0, Math.Min(1, (_since - Flash) / 320));
            he.Numbers[1] -= 3 * (float)Math.Round(Jump * Math.Sin(Math.PI * at));
            return he;
        }

        /// <summary>A large star behind him that turns slowly and grows a little: it never goes brighter or darker while it stands.</summary>
        private Element Rays()
        {
            var wide = 860 + 120 * Run;
            return Make.Part("Rays", "art", "amid", TeamStrip.GrowMiddle - wide / 2, TeamStrip.GrowFeet - 230 - wide / 2, wide, wide, e => (e.Art, e.Tint, e.Turn) = ("burst", "main", 40 * Run));
        }

        /// <summary>What was done, letter by letter, over his head and beside the values. A letter stays where it came.</summary>
        private Element Word()
        {
            // A long one is smaller, from its first letter on, and each stands in the middle of the band.
            const float From = 572, Room = 492;
            var role = PlayerNames.Role(Desk.Look, _word, Room * 1.04f, "mainBig", "title", "section"); // Wide is on the safe side, and the letters take a little less
            var wide = PlayerNames.Wide(_word) * Desk.Look.Role(role).Size * .93f;
            var left = Math.Max(0, (Room - wide) / 2);
            return Make.Text("Word", "top", From + left, 510, Room - left, 108, IsQuiet ? _word : Letters(_word, _since - Flash, WordComes), role);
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

        /// <summary>The player wants fewer flashes. As Still.</summary>
        public static Func<bool>? Calm { get; set; }

        /// <summary>Either of the two: nothing flies, flashes or jumps.</summary>
        private static bool IsQuiet => Still?.Invoke() == true || Calm?.Invoke() == true;

        private const float BeatFor = 1200, WordComes = 260;
        private float _beat;
        private Beat _due;

        private static bool Grows(GrowValue value) => value.Then is { } then && then != value.Now;

        private static Element Arrow(GrowSheet s, int i, float more) => Make.Part("Value/" + i + "/Arrow", "art", "top", 380 - more, ValueAt(s, i) + 6 - more, 32 + 2 * more, 32 + 2 * more, e => (e.Art, e.Tint) = ("icon_next", "gain"));
    }
}
