using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game.App;
using Game.Contracts;
using Game.Net;
using Game.Strings;
using Game.UiKit;
using Grpc.Core;
using MagicOnion;
using GameConfig = Game.Config.GameConfig;

namespace Game.Menu
{
    /// <summary>
    /// The menus at work, and all that a page may ask for. It knows the way, opens and leaves pages and pop-ups, keeps the frame up
    /// to date, sends what the player does to the server and says why something did not work. No Unity in it.
    /// Use it from one thread only, in Unity the main thread.
    /// </summary>
    public sealed class MenuDesk
    {
        private const int PageLayer = 0, PlateLayer = 5, FrameLayer = 10, PopUpLayer = 20, RewardLayer = 40, WaitLayer = 50, CornerLayer = 60;

        /// <summary>A short wait shows nothing: a sheet that comes and goes at once only frightens.</summary>
        public const float WaitsQuietly = 500;

        /// <summary>When the day of the game ends every phone asks for the new one, but not all of them in the same second: some time within this one.</summary>
        public const int DaySpread = 60_000;

        private readonly IMenuGlass _glass;
        private readonly Func<DateTimeOffset> _now;
        private readonly Action<Exception> _report;
        private readonly Layer _page, _plate, _frame, _wait, _cornerLayer;
        private readonly MenuCorner? _corner;
        private readonly TopBar _top;
        private readonly RewardFlight _flight;
        private readonly List<(MenuPopUp PopUp, Layer Layer, MenuPage? Over)> _popUps = new List<(MenuPopUp, Layer, MenuPage?)>();

        /// <summary>Messages that wait until the one in front is closed.</summary>
        private readonly List<MessagePopUp> _next = new List<MessagePopUp>();
        private readonly int _dayLate = 1000 + new Random(Guid.NewGuid().GetHashCode()).Next(DaySpread - 1000);
        private readonly Haste _haste = new Haste();
        private long _dayAsked, _leftIsNew = long.MaxValue;
        private MenuPage? _shown;
        private float? _busy;
        private bool _over;

        /// <summary>The page that is about to come, while the one before leaves: still to be asked for, or asked for already.</summary>
        private MenuPage? _toAsk, _asked;

        /// <summary>The last step was one back: another one has to wait until the page is there.</summary>
        private bool _back;
        private Turn _turn;

        /// <summary>
        /// For which page the code speaks that runs now: its LoadAsync, with all that follows an answer there, or a tap on a window over it. Nobody but the page that is
        /// about to come may lead somewhere else while the one before still leaves. It goes along with every await by itself (ExecutionContext).
        /// </summary>
        private (MenuPage? Page, Func<bool>? To) _wants;
        private readonly AsyncLocal<MenuPage?> _speaks = new AsyncLocal<MenuPage?>();

        /// <param name="config">The shipped one, for what never changes about a unit or a thing. What counts, the server says.</param>
        /// <param name="now">The clock of the server.</param>
        /// <param name="way">Where the player was. It goes on after a fight.</param>
        public MenuDesk(IMenuGlass glass, PlayerStore player, GameConnection server, StringTable words, GameConfig config, Func<DateTimeOffset> now, MenuWay way, Action<Exception> report)
        {
            _glass = glass;
            Player = player;
            Server = server;
            Words = words;
            Config = config;
            Way = way;
            _now = now;
            _report = report;
            _page = new Layer(glass, PageLayer, _haste);
            _page.Tapped += id =>
            {
                if (_popUps.Count > 0) return;
                if (id == MenuFrame.Back) Back();
                else if (id == MenuFrame.Lead && _shown!.LeadsTo is { } lead) Go(lead);
                else if (id == MenuFrame.Main && _shown!.AsksAgain) _ = LoadAsync(_shown);
                else Turns(id == "Before" ? -1 : id == "Next" ? 1 : 0, IsTab(id) ? id : null, () => _shown!.Tapped(id));
            };
            _page.Slid += (id, value) => _shown!.Slid(id, value);
            _page.Swiped += (name, step) =>
            {
                if (_popUps.Count == 0) Turns(step, null, () => _shown!.Swiped(name, step));
            };
            _page.Closed += Enter;
            _plate = new Layer(glass, PlateLayer, _haste);
            _frame = new Layer(glass, FrameLayer, _haste);
            _frame.Tapped += id =>
            {
                if (_popUps.Count > 0 || _shown!.Foot == MenuFoot.Dark) return;
                if (id == TopBar.MoreSign && TopBar.More(Player) is { } more && Way.Place != more.Id) Go(more.Id);
                foreach (var bar in new[] { MenuFrame.TabPrefix, MenuFrame.PlacePrefix })
                    if (id.StartsWith(bar, StringComparison.Ordinal)) Go(id.Substring(bar.Length), null, true);
            };
            _wait = new Layer(glass, WaitLayer, _haste);
            _cornerLayer = new Layer(glass, CornerLayer, _haste);
            _corner = MenuPlaces.Corner?.Invoke();
            if (_corner != null) _corner.On = this;
            _cornerLayer.Tapped += id => _corner?.Tapped(id);
            _top = new TopBar(this, _frame);
            _flight = new RewardFlight(new Layer(glass, RewardLayer, _haste), glass.Look, _top.Arrived);
            player.Changed += PlayerChanged;
            MenuPlaces.MarksChanged += PlayerChanged;
        }

        /// <summary>What the server said about the player. Give it every answer that brings or takes something.</summary>
        public PlayerStore Player { get; }

        /// <summary>For questions: <c>await Desk.Server.Service&lt;IBoxService&gt;().GetMail(...)</c>. What changes something goes through Change.</summary>
        public GameConnection Server { get; }

        /// <summary>Every word a player sees.</summary>
        public StringTable Words { get; }

        /// <summary>The tables of /config as the app was shipped with them: the element of a unit, the slots it has.</summary>
        public GameConfig Config { get; }

        /// <summary>A player who wants less movement: what a tab or a swipe changes is simply there, and the bars at the top do not run.</summary>
        public static Func<bool>? Still { get; set; }

        public MenuWay Way { get; }

        /// <summary>The time of the server.</summary>
        public DateTimeOffset Now => _now();

        /// <summary>The times of the look, for what a page moves itself.</summary>
        public Look Look => _glass.Look;

        /// <summary>How wide the glass is, in the measures of the parts: 1080 on a phone. A page that has a use for more goes left of 0 and right of 1080 by the same.</summary>
        public float GlassWidth => _glass.Width;

        /// <summary>What of its height is ours. 0: not known.</summary>
        public float GlassHigh => _glass.High;

        /// <summary>A small phone or a tablet, where a page may leave something out. It can change while a page stands, so ask in Tick too.</summary>
        public bool IsLow => _glass.High > 0 && _glass.High < 2000;

        /// <summary>The page that stands there, or is about to come.</summary>
        public MenuPage? Page => Way.Now;

        /// <summary>The page is on the glass.</summary>
        public bool IsDrawn => _page.IsDrawn;

        /// <summary>
        /// The one question whether a page is still shown: it stands there or is about to come, or this pop-up is still open. False after the end
        /// of the menus too. Whoever works on after an answer asks it (MenuPage.Stands): by then the player may be somewhere else.
        /// </summary>
        public bool Stands(MenuPage page) => !_over && (page is MenuPopUp ? _popUps.Any(p => p.PopUp == page) : page == Way.Now);

        /// <summary>The pop-up in front, or null.</summary>
        public MenuPopUp? PopUp => _popUps.Count > 0 ? _popUps[_popUps.Count - 1].PopUp : null;

        /// <summary>Something is on its way to the server that changes something. Until its answer nothing else is sent.</summary>
        public bool Busy => _busy != null;

        /// <summary>Puts everything up: Home, or where the player was before a fight.</summary>
        public void Start()
        {
            if (Way.Now == null) Way.Start(MenuFrame.Home, MakePage(MenuPlaces.Find(MenuFrame.Home) ?? throw new InvalidOperationException("nobody brought Home"), null));
            if (MenuPlaces.First?.Invoke(this) is { } first) Way.Push(Way.Place, first);
            Enter();
            _ = LoadPlayerAsync();
        }

        /// <summary>The app came back to the front: everything is asked for again, and the player stays where he is.</summary>
        public void Refresh()
        {
            if (_over) return;
            _ = LoadPlayerAsync();
            if (_shown != null && !_page.Leaving) _ = LoadAsync(_shown);
            else if (_asked != null) _ = LoadAsync(_asked); // it was asked before, and that may be hours ago
            foreach (var (popUp, _, _) in _popUps.ToArray()) _ = LoadAsync(popUp);
        }

        /// <summary>Another scene comes. The way stays.</summary>
        public void End()
        {
            if (_over) return;
            _over = true;
            Player.Changed -= PlayerChanged;
            MenuPlaces.MarksChanged -= PlayerChanged;
            if (!_page.Leaving) _shown?.Covered();
            if (_asked is { } coming)
            {
                // It never came, but it has begun.
                Uncover();
                if (coming != _shown) coming.Left();
            }
            _toAsk = null;
            _shown?.Left();
            foreach (var (popUp, layer, _) in _popUps)
            {
                popUp.Left();
                layer.Drop();
            }
            _popUps.Clear();
            _next.Clear();
            foreach (var layer in new[] { _page, _plate, _frame, _wait, _cornerLayer }) layer.Drop();
            _flight.End();
        }

        /// <summary>With every picture.</summary>
        public void Tick(float milliseconds)
        {
            if (_over) return;
            _haste.Tick(milliseconds);
            _shown?.Tick(milliseconds);
            if (_over) return;
            OtherGlass();
            if (_shown != null) MenuFrame.Tick(this, _shown);
            AskEarly();
            foreach (var (popUp, layer, _) in _popUps.ToArray())
            {
                popUp.Tick(milliseconds);
                MenuFrame.Tick(this, popUp);
                layer.Tick(milliseconds);
            }
            _page.Tick(milliseconds);
            _plate.Tick(milliseconds);
            _frame.Tick(milliseconds);
            _top.Tick(milliseconds);
            _flight.Tick(milliseconds);
            if (_corner?.Tick(milliseconds) == true) DrawCorner();
            _cornerLayer.Tick(milliseconds);
            Clock(Now.ToUnixTimeMilliseconds());
            if (_busy == null) return;
            _busy += milliseconds;
            if (_busy >= WaitsQuietly) Wait(_busy.Value - WaitsQuietly);
        }

        /// <summary>What stands in front of everything has other parts now.</summary>
        public void DrawCorner()
        {
            if (_over || _corner == null) return;
            var parts = _corner.Parts().ToArray();
            if (parts.Length == 0) _cornerLayer.Drop();
            else _cornerLayer.Show(new ScreenLayout("corner", parts), Game.UiKit.Way.PopUp);
        }

        /// <summary>A new day of the game brings new missions and refills, and what says how long something lasts goes on by itself.</summary>
        private void Clock(long now)
        {
            var day = Player.Daily.DayEndsAtMs;
            if (Player.Loaded && day != _dayAsked && now >= day + _dayLate)
            {
                _dayAsked = day; // once, also when the answer does not come or has the old day still
                _ = LoadPlayerAsync();
            }
            if (now < _leftIsNew) return;
            _leftIsNew = long.MaxValue; // whoever writes it now says again when it changes
            PlayerChanged();
        }

        /// <summary>
        /// To a place, by its id. Back leads here again, also from a place that has a tab. Home is always a new beginning. It says why when it is switched off or not open yet. False: nothing happened, also on a second tap
        /// while the page is leaving already. Only the page that is about to come may lead on then, as one that was led to one thing of its list.
        /// </summary>
        public bool Go(string place, object? with = null) => Go(place, with, place == MenuFrame.Home);

        /// <summary>anew: from a bar at the foot. That is a new beginning, with only Home behind it, and it also works while a page is leaving.</summary>
        private bool Go(string place, object? with, bool anew)
        {
            var it = MenuPlaces.Find(place);
            if (it == null || _over) return false;
            if (WhyNot(it) is { } why)
            {
                Refuse(new MessagePopUp(why.Title, why.Text, Words.Text(TextIds.Close)));
                return false;
            }
            if (!anew && _page.Leaving && !ComingSpeaks) return false;
            // Before the page is asked: who taps the tab he is on does not want to go.
            if (it.Go == null && anew && Way.Tab == place && Way.Place == place && Way.Depth == (place == MenuFrame.Home ? 1 : 2)) return false;
            if (it.Go == null && Held(() => Go(place, with, anew))) return false;
            if (it.Go != null)
            {
                it.Go(this);
                return true;
            }
            if (anew)
            {
                Uncover();
                Way.Start(place, MakePage(it, with));
            }
            else
            {
                Uncover();
                Way.Push(place, MakePage(it, with));
            }
            Cues.Say(Cue.Page);
            Leave(false);
            return true;
        }

        /// <summary>To another page of the same feature, such as one unit out of a list.</summary>
        public bool Go(MenuPage page)
        {
            if (_page.Leaving && !ComingSpeaks || _over || Held(() => Go(page))) return false;
            Uncover();
            Way.Push(Way.Place, page);
            Cues.Say(Cue.Page);
            Leave(false);
            return true;
        }

        /// <summary>The page that stands there does not let the player go yet (MenuPage.MayLeave).</summary>
        /// <param name="wants">Where he wanted to go. The last one counts: GoOn.</param>
        private bool Held(Func<bool> wants)
        {
            if (_shown == null || _page.Leaving || _shown.MayLeave()) return false;
            _wants = (_shown, wants);
            return true;
        }

        /// <summary>For a page that held the player back and is through now: to where he wanted to go, by a tab, a button or a step back. False: that place is not there any more.</summary>
        public bool GoOn()
        {
            var (page, wants) = _wants;
            _wants = default;
            return page != null && page == _shown ? wants!() : Back();
        }

        /// <summary>One step back. False: this is Home, or the page holds back.</summary>
        public bool Back()
        {
            if (_over || _page.Leaving && !ComingSpeaks || Held(Back)) return false;
            return StepBack();
        }

        private bool StepBack()
        {
            if (Way.Depth < 2) return false;
            Uncover();
            Way.Pop();
            Cues.Say(Cue.Back);
            Leave(true);
            return true;
        }

        /// <summary>
        /// The player turns round while the next page is still on its way: it never comes, and its answer is dropped. Once: two quick gestures are one step. A page without the Back of the
        /// frame has its own way out, and that is there only when the page is.
        /// </summary>
        private bool TurnRound() => !_back && Way.Now is { HasBack: true } coming && coming.MayLeave() && StepBack();

        /// <summary>The back gesture of the phone: the pop-up first, then the page. False: there is nothing to go back from.</summary>
        public bool BackPressed()
        {
            if (_corner?.GoesBack() == true) return true;
            if (PopUp == null && Held(Back)) return true; // it is told also while Busy
            if (Busy) return true;
            if (PopUp is { } front)
            {
                if (front.FrameCloses) Close(front);
                else if (_popUps[_popUps.Count - 1].Layer.Has(MenuFrame.Close)) Tap(front, _popUps[_popUps.Count - 1].Over, MenuFrame.Close);
                return true;
            }
            if (_page.Leaving) return TurnRound();
            return _shown?.GoesBack() == true || Back();
        }

        /// <summary>
        /// Over everything that is there. The same kind twice opens nothing. Only messages wait for each other: none is lost, and
        /// one about something that was to change comes before the others.
        /// </summary>
        public bool Open(MenuPopUp popUp)
        {
            if (_over) return false;
            if (PopUp is MessagePopUp front && popUp is MessagePopUp next)
            {
                if (front.Covers(next) || _next.Any(m => m.Covers(next))) return false;
                _next.Insert(next.OfAChange ? _next.Count(m => m.OfAChange) : _next.Count, next);
                return true;
            }
            if (PopUp?.GetType() == popUp.GetType()) return false;
            Put(popUp);
            return true;
        }

        /// <summary>Something does not go. It is heard, unless the player knows it already.</summary>
        private void Refuse(MessagePopUp why)
        {
            if (Open(why)) Cues.Say(Cue.Refused);
        }

        /// <summary>The music of what is in front.</summary>
        private void Hear() => Cues.Play(_popUps.Select(p => p.PopUp.Music).LastOrDefault(m => m != null) ?? _shown?.Music ?? Track.Home);

        private void Put(MenuPopUp popUp)
        {
            var layer = new Layer(_glass, PopUpLayer + _popUps.Count, _haste);
            popUp.On = this;
            var over = Way.Now;
            _popUps.Add((popUp, layer, over));
            layer.Tapped += id =>
            {
                if (PopUp != popUp || layer.Leaving || id == "Shade") return;
                if (id == MenuFrame.Close && popUp.FrameCloses) Close(popUp);
                else Tap(popUp, over, id);
            };
            layer.Slid += (id, value) => popUp.Slid(id, value);
            layer.Swiped += (name, step) => popUp.Swiped(name, step);
            layer.Show(MenuFrame.PopUp(this, popUp), Game.UiKit.Way.PopUp);
            Cues.Say(Cue.Open);
            Hear();
            _ = LoadAsync(popUp);
        }

        /// <summary>A tap on a window speaks for the page that it was opened over: that one may be still on its way.</summary>
        private void Tap(MenuPopUp popUp, MenuPage? over, string id)
        {
            var before = _speaks.Value;
            _speaks.Value = over;
            try { popUp.Tapped(id); }
            finally { _speaks.Value = before; }
        }

        /// <summary>It counts as gone from now on, also while one still sees it go.</summary>
        public void Close(MenuPopUp popUp)
        {
            var at = _popUps.FindIndex(p => p.PopUp == popUp);
            if (at < 0) return;
            var layer = _popUps[at].Layer;
            _popUps.RemoveAt(at);
            popUp.Left();
            layer.Leave();
            _haste.Uncovered();
            Cues.Say(Cue.Back);
            Hear();
            if (!(popUp is MessagePopUp) || _next.Count == 0) return;
            var next = _next[0];
            _next.RemoveAt(0);
            Put(next);
        }

        /// <summary>
        /// Sends something that changes something, once: a second tap meanwhile does nothing, and without an answer the player gets
        /// Retry, which sends the very same request. done gets the answer; give what it brings to Player there. A refusal is told to
        /// the player, refused may do something about it: true when it did, then nothing is told.
        /// Sometimes nobody can find out any more whether it happened: then refused is not asked, because it was not refused. All
        /// pop-ups close, so that nothing with an old price can be tapped again, the player reads it and sees how it stands. lost is
        /// for what else a page has to do then. When the menus have ended meanwhile, neither is called, and done is not either.
        /// </summary>
        /// <param name="later">Beside Retry, for whoever keeps the request himself and can send it at another time: lost is his alone then, and nothing is told. Null: there is only Retry.</param>
        public async Task ChangeAsync<TRequest, TReply>(TRequest request, Func<GameConnection, TRequest, UnaryResult<TReply>> call, Action<TReply> done, Func<RpcException, bool>? refused = null, Action? lost = null, (string Word, Action Go)? later = null)
            where TRequest : IChangeRequest
        {
            if (Busy || _over) return;
            _busy = 0;
            TReply reply;
            try { reply = await call(Server, request); }
            catch (RpcException e)
            {
                Ready();
                if (_over) return;
                if (ServerFaults.CodeOf(e) == ErrorCodes.RequestIdReused)
                {
                    if (later == null) Lost(); // who keeps the request himself decides what follows
                    try { lost?.Invoke(); }
                    catch (Exception wrong) { Trouble(wrong); }
                    return;
                }
                try
                {
                    if (ServerFaults.Of(e) == ServerFault.Refused && refused?.Invoke(e) == true) return;
                }
                catch (Exception wrong) { Trouble(wrong); }
                // Nobody knows whether it happened, so there is no way but to ask again.
                Tell(e, () => _ = ChangeAsync(request, call, done, refused, lost, later), true, later);
                return;
            }
            catch (Exception e)
            {
                Ready();
                Trouble(e);
                return;
            }
            Ready();
            if (_over) return; // somebody else may play by now
            // Nobody waits for this: what a page does wrong with the answer would be lost.
            try { done(reply); }
            catch (Exception e) { Trouble(e); }
        }

        /// <summary>The phone or the server does not take the same request any more (WaitingRequests), and there was no answer to it before.</summary>
        private void Lost()
        {
            _next.RemoveAll(m => !m.Stays); // also what only waits behind a message
            while (_popUps.Select(p => p.PopUp).LastOrDefault(p => !(p is MessagePopUp { Stays: true })) is { } open) Close(open);
            Open(new MessagePopUp(Words.Text(TextIds.LostTitle), Words.Text(TextIds.LostBody), Words.Text(TextIds.Close)) { OfAChange = true });
            Refresh();
        }

        /// <summary>
        /// What was claimed flies up from the parts of that name on what is in front, and the counters wait for it. Call it before
        /// the answer goes to Player.
        /// </summary>
        public void Fly(Received received, params string[] from)
        {
            if (received.Lines.Length > 0) Cues.Say(Cue.Claim);
            var layer = _popUps.Count > 0 ? _popUps[_popUps.Count - 1].Layer : _page;
            var places = from.Where(layer.Has).Select(id => Place(layer, id)).ToArray();
            var things = received.Lines.Where(l => l.As != ReceivedAs.GoodsInMail && l.As != ReceivedAs.ItemInMail && l.As != ReceivedAs.UnitInMail).Select(l => l.Id).ToArray();
            if (places.Length == 0 || things.Length == 0) return;
            _top.Hold();
            _flight.Start(things.Select((t, i) => (t, places[i % places.Length])).ToArray());
        }

        /// <summary>Why a place cannot be entered now, in the words of the server, or null. A place without Feature and Needs is always open.</summary>
        public (string Title, string Text)? WhyNot(MenuPlace place)
        {
            if (!Player.Loaded) return null;
            var off = place.Feature == null ? null : Player.Switches.Maintenance ?? Player.Switches.Off.FirstOrDefault(o => o.Kind == SwitchKinds.Feature && o.Name == place.Feature);
            if (off != null) return OffWords(off);
            if (place.Needs is { } what && Player.Progress.Unlocks.FirstOrDefault(u => u.What == what) is { Open: false } needs) return (Words.Text(TextIds.LockedTitle), Missing(needs));
            return null;
        }

        /// <summary>What a button that leads to a place shows about it: how much waits, a flag, and that it is not open.</summary>
        public void Sign(Element button, MenuPlace place)
        {
            if (!Player.Loaded) return;
            if (WhyNot(place) != null)
            {
                button.Tint = "off"; // it still answers: a tap says why
                return;
            }
            button.Mark = place.Mark?.Invoke(Player);
            var flag = place.Flag?.Invoke(Player);
            if (flag != null) button.Flag = Words.Text(flag);
        }

        /// <summary>Such as "3 days", by the clock of the server. The last minute says 1. Everything that stands there is written anew when this changes.</summary>
        public string Left(long untilMs)
        {
            var now = Now.ToUnixTimeMilliseconds();
            var left = TimeSpan.FromMilliseconds(Math.Max(0, untilMs - now));
            if (untilMs > now)
            {
                var one = left.TotalHours >= 24 ? 86_400_000L : left.TotalMinutes >= 60 ? 3_600_000 : 60_000;
                var rest = (long)left.TotalMilliseconds / one * one;
                _leftIsNew = Math.Min(_leftIsNew, rest == 0 ? untilMs : untilMs - rest + 1);
            }
            if (left.TotalHours >= 24) return Words.Text(TextIds.Days, ("count", (int)left.TotalDays));
            if (left.TotalMinutes >= 60) return Words.Text(TextIds.Hours, ("count", (int)left.TotalHours));
            return Words.Text(TextIds.Minutes, ("count", Math.Max(1, (int)left.TotalMinutes)));
        }

        /// <summary>
        /// Tells the player what a refusal or a missing answer means. again: what Retry does. A question can always be asked again.
        /// A change that got no answer must be, and one that was refused would only be refused again.
        /// </summary>
        private void Tell(RpcException fault, Action again, bool changes, (string Word, Action Go)? later = null)
        {
            if (_over || Server.IsSignedOut) return; // the account is deleted, and the start screen says so
            var kind = ServerFaults.Of(fault);
            var code = TextIds.Refused + ServerFaults.CodeOf(fault);
            var (title, text) = kind == ServerFault.NoAnswer ? (Words.Text(TextIds.OfflineTitle), Words.Text(TextIds.OfflineBody))
                : kind == ServerFault.UpdateNeeded ? (Words.Text(TextIds.UpdateTitle), Words.Text(TextIds.UpdateBody))
                : kind == ServerFault.Refused && SwitchedOff.Of(fault) is { } off ? OffWords(off)
                : kind == ServerFault.Refused && Words.HasText(code) ? (Words.Text(TextIds.RefusedTitle), Words.Text(code))
                : (null, null);
            if (title == null)
            {
                _report(fault);
                (title, text) = (Words.Text(TextIds.TroubleTitle), Words.Text(TextIds.TroubleBody));
            }
            var retry = kind == ServerFault.NoAnswer || !changes && kind != ServerFault.UpdateNeeded;
            Refuse(new MessagePopUp(title, text!, changes && retry ? later?.Word : Words.Text(TextIds.Close), retry ? Words.Text(TextIds.Retry) : null, retry ? again : null, changes && retry ? later?.Go : null) { OfAChange = changes, OfAQuestion = !changes });
            // What the player saw is not how it is: ask, so that he sees it. Never after a question, or a server in trouble would be asked for ever.
            if (changes && kind == ServerFault.Refused) _ = LoadPlayerAsync();
        }

        /// <summary>Tells the player what a code of the server means, when it came in an answer and not as a refusal.</summary>
        public void Say(string code)
        {
            if (!Server.IsSignedOut) Refuse(new MessagePopUp(Words.Text(TextIds.RefusedTitle), Words.Text(Words.HasText(TextIds.Refused + code) ? TextIds.Refused + code : TextIds.TroubleBody), Words.Text(TextIds.Close)));
        }

        /// <summary>
        /// Calls LoadAsync of a page or pop-up once more, such as for the next part of a long list. One that is not shown asks nothing: it does
        /// when it comes up again.
        /// </summary>
        public void Load(MenuPage page) => _ = Stands(page) ? LoadAsync(page) : Task.CompletedTask;

        /// <summary>The list of this page begins at its top again, because it is another one now.</summary>
        public void ToTop(MenuPage page)
        {
            foreach (var (popUp, layer, _) in _popUps)
                if (popUp == page) layer.ToTop();
            if (page == _shown && !_page.Leaving) _page.ToTop();
            else if (page == Way.Now) page.ListAt = 0;
        }

        internal float Pushed(MenuPage page) => LayerOf(page)?.ListAt ?? page.ListAt;

        internal void Change(MenuPage page, Element part) => LayerOf(page)?.Change(part);

        /// <summary>Where a page stands, unless it is leaving.</summary>
        private Layer? LayerOf(MenuPage page)
        {
            foreach (var (popUp, layer, _) in _popUps)
                if (popUp == page) return layer;
            return page == _shown && _page.IsOpen && !_page.Leaving ? _page : null;
        }

        internal void ShowAgain(MenuPage page)
        {
            if (_over) return;
            if (page is MenuPopUp)
            {
                foreach (var (popUp, layer, _) in _popUps)
                    if (popUp == page) layer.Show(MenuFrame.PopUp(this, popUp), Game.UiKit.Way.PopUp);
                return;
            }
            if (page != _shown || !_page.IsOpen || _page.Leaving) return;
            _page.Show(MenuFrame.Page(this, page), page.Way, 0, _turn);
            Plate();
        }

        private MenuPage MakePage(MenuPlace place, object? with)
        {
            var page = place.Page!();
            page.With = with;
            return page;
        }

        private void Leave(bool back)
        {
            _back = back;
            Frame();
            if (!_page.IsOpen)
            {
                Enter();
                return;
            }
            if (!_page.Leaving) // else it opens what the way says when it has left
            {
                _shown!.ListAt = _page.ListAt;
                _page.Leave();
                _shown.Covered();
            }
            _toAsk = Way.Now;
        }

        /// <summary>A phone was unfolded, or a window pulled larger: what stands there is asked for its parts once more, because some are as large as the glass has room (T-272).</summary>
        private void OtherGlass()
        {
            var size = (_glass.Width, _glass.High);
            if (size == _size) return;
            var first = _size == default;
            _size = size;
            if (first) return;
            if (_shown != null) ShowAgain(_shown);
            foreach (var (popUp, _, _) in _popUps.ToArray()) ShowAgain(popUp);
        }

        private (float Width, float High) _size;

        /// <summary>
        /// The next page asks the server with the first picture after the tap, so the old one leaves while the server works. Not in the tap itself: whoever calls Go or Back may hand the page
        /// something right after it. Not while a change is on its way: an answer could be from before it, and what the page itself has to send would not go out. And not before the player is
        /// known. Then it asks when it is there.
        /// </summary>
        private void AskEarly()
        {
            if (_toAsk == null || Busy || !Player.Loaded) return;
            var page = _asked = _toAsk;
            _toAsk = null;
            page.On = this;
            _ = MenuFrame.Page(this, page).Elements.Count; // as always it is looked at before it asks: some pages choose there what they ask for
            _ = LoadAsync(page);
        }

        /// <summary>The page that is about to come will not. What it has begun with its question ends, as when one goes from it.</summary>
        private void Uncover()
        {
            var page = _asked;
            (_asked, _toAsk) = (null, null);
            page?.Covered();
        }

        /// <summary>It is the page that is about to come that wants to go on or back.</summary>
        private bool ComingSpeaks => _page.Leaving && _speaks.Value != null && _speaks.Value == Way.Now;

        /// <summary>What is shown anew while the page answers this tap or swipe goes to the side and comes from there.</summary>
        private void Turns(int side, string? tab, Action answer)
        {
            _turn = new Turn(side, tab, Still?.Invoke() == true);
            try { answer(); }
            finally { _turn = default; }
        }

        private bool IsTab(string id) => _page.Has(id) && _page.Part(id) is { Part: "tab" } tab && tab.At != Placing.List;

        private void Enter()
        {
            if (_over) return;
            var page = _shown = Way.Now!;
            var knows = _asked == page;
            _toAsk = _asked = null;
            page.On = this;
            Frame();
            _page.Show(MenuFrame.Page(this, page), page.Way, page.ListAt);
            Hear();
            if (!knows) _ = LoadAsync(page);
        }

        private void Frame()
        {
            if (_shown != null) _frame.Show(MenuFrame.Bars(this, _shown, _top), Game.UiKit.Way.Page);
            _top.Show();
            Plate();
        }

        /// <summary>It says the words of the next page while the old one still leaves. When that one has none, it stays without words until it is there.</summary>
        private void Plate()
        {
            if (!(Way.Now is { } page)) return;
            page.On = this;
            if (MenuFrame.Plate(page) is { } plate) _plate.Show(plate, Game.UiKit.Way.Page);
            else if (page == _shown) _plate.Drop();
            else if (_plate.IsOpen) _plate.Change(MenuFrame.Title, e => (e.Text, e.Text2) = (null, null));
        }

        /// <summary>Something that the frame and the pages show, and that is not of the player, is new.</summary>
        public void Redraw()
        {
            if (!_over) PlayerChanged();
        }

        private void PlayerChanged()
        {
            Frame();
            if (_shown != null) ShowAgain(_shown);
            foreach (var (popUp, _, _) in _popUps.ToArray()) ShowAgain(popUp);
        }

        private Task LoadPlayerAsync() => AskAsync(Player.LoadAsync, () => !_over);

        private Task LoadAsync(MenuPage page) => AskAsync(() => AnsweredAsync(page), () => Stands(page));

        /// <summary>Keeps in mind whether the page has its answer: see MenuPage.Unanswered.</summary>
        private async Task AnsweredAsync(MenuPage page)
        {
            _speaks.Value = page is MenuPopUp ? Way.Now : page; // only in here, and for what follows: the caller keeps his own
            var asked = ++page.TimesAsked;
            void Is(bool unanswered)
            {
                if (asked != page.TimesAsked || page.Unanswered == unanswered) return;
                page.Unanswered = unanswered;
                if (!_over && page == _shown) ShowAgain(page);
            }
            Is(false);
            try { await page.LoadAsync(); }
            catch
            {
                Is(true);
                throw;
            }
        }

        /// <summary>still: whoever asked is still there. Otherwise nobody wants to hear about it.</summary>
        private async Task AskAsync(Func<Task> ask, Func<bool> still)
        {
            try { await ask(); }
            catch (RpcException e)
            {
                if (!_over && still()) Tell(e, () => _ = AskAsync(ask, still), false);
            }
            catch (Exception e)
            {
                if (!_over && still()) Trouble(e);
                else _report(e);
            }
        }

        /// <summary>A fault of our own, such as an answer that cannot be read: it is reported, and the player reads that something went wrong. Also for the work of a page that nobody waits for.</summary>
        public void Trouble(Exception e)
        {
            _report(e);
            Refuse(new MessagePopUp(Words.Text(TextIds.TroubleTitle), Words.Text(TextIds.TroubleBody), Words.Text(TextIds.Close)));
        }

        private (string, string) OffWords(SwitchedOff off) => (Words.Text(TextIds.OffTitle),
            off.UntilMs is { } until && until > Now.ToUnixTimeMilliseconds() ? off.Text + "\n" + Words.Text(TextIds.OffUntil, ("time", Left(until))) : off.Text);

        private string Missing(UnlockInfo needs)
        {
            if (needs.Stage != null) return Words.Text(TextIds.LockedStage, ("stage", Words.HasName("stage." + needs.Stage) ? Words.Name("stage." + needs.Stage) : needs.Stage));
            if (needs.Chapter > 0) return Words.Text(TextIds.LockedChapter, ("chapter", needs.Chapter));
            if (needs.Rank > 0) return Words.Text(TextIds.LockedRank, ("rank", needs.Rank));
            return Words.Text(needs.Unit switch
            {
                UnlockUnit.Awakened => TextIds.LockedAwakened,
                UnlockUnit.AscendedAtCap => TextIds.LockedAscended,
                _ => TextIds.Locked,
            });
        }

        /// <summary>A small sign that goes round, with a word. The picture stays, dark.</summary>
        private void Wait(float since)
        {
            if (!_wait.IsOpen)
                _wait.Show(new ScreenLayout("wait", new[]
                {
                    Make.Part("Shade", "scrim", "fill", 0, 0, 1080, 2340),
                    Make.Part("Sign", "progress-ring", "middle", 460, 1040, 160, 160, e => e.Icon = "clock"),
                    Make.Text("Word", "middle", 240, 1216, 600, 60, Words.Text(TextIds.Wait), "section", "center"),
                }), Game.UiKit.Way.PopUp);
            _wait.Change("Sign", e => e.Value = since % 1000 / 1000);
        }

        private void Ready()
        {
            _busy = null;
            _wait.Drop();
        }

        /// <summary>Where a part is now, in measures from the top. A row that was moved out of sight counts as at the edge.</summary>
        private static Box Place(Layer layer, string id)
        {
            var e = layer.Part(id);
            var r = e.Rect;
            return e.At == Placing.List ? new Box(r.X, Math.Min(1900, Math.Max(380, r.Y - layer.ListAt)), r.Width, r.Height) : r;
        }
    }
}
