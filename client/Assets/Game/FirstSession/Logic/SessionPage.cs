using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Home;
using Game.Menu;
using Game.Net;
using Game.UiKit;
using Grpc.Core;
using MagicOnion;
using Element = Game.UiKit.Element;
using Role = Game.Config.Role;

namespace Game.FirstSession
{
    /// <summary>
    /// The one page of the first session. It shows the step that the server says, and there is one glowing place to tap on it: no tab, no top bar, no
    /// Back. When a step is done it shows the next one. Each step has a view of its own; this page holds what they share.
    /// </summary>
    public sealed class SessionPage : MenuPage
    {
        /// <summary>Unity says it: this player wants less movement, so nothing breathes.</summary>
        public static Func<bool>? Still { get; set; }

        /// <summary>A breath of the light around the one button, in milliseconds.</summary>
        public const float Breath = 1400;

        private StepView? _view, _asked;
        private float _since;

        /// <summary>
        /// What the server has said about his way, as the store of the player holds it. Whoever goes from here drops it: he may win a battle meanwhile, and then the
        /// store still tells of before. It says nothing about whether the page is shown.
        /// </summary>
        private Said? _said = new Said();
        private bool IsOld => _said == null;
        private int _requests;

        private sealed class Said { }

        public override bool HasBack => false;
        public override MenuFoot Foot => MenuFoot.Nothing;
        public override bool HasTopBar => false;
        public override string? Ground => null;
        public override Way Way => Way.Fade;

        /// <summary>For the views.</summary>
        internal MenuDesk D => Desk;
        internal bool IsShown => Stands;
        internal static bool IsStill => Still?.Invoke() == true;
        internal PlayerSession Mine => SessionPlaces.Memory.Mine();
        internal FirstSessionInfo Session => Desk.Player.Progress.Session;

        /// <summary>The id of a role in the words, as the config writes it.</summary>
        public static string WordOf(Role role) => role == Role.SubAttacker ? "sub_attacker" : role.ToString().ToLowerInvariant();

        /// <summary>The view of the step. The one that is there stays as long as it still shows that something was done.</summary>
        private StepView View()
        {
            if (_view is { Holds: true }) return _view;
            var type = !Desk.Player.Loaded || IsOld ? typeof(WaitView) : Session.Step switch
            {
                SessionStep.OpeningFight => typeof(OpeningView),
                SessionStep.StoryScene => typeof(StoryView),
                SessionStep.Starter => typeof(StarterView),
                SessionStep.FreeSummon => typeof(FreeView),
                SessionStep.FirstStages => typeof(TeamView),
                SessionStep.LaterStages => typeof(TeamView),
                SessionStep.Grow => Session.LeveledUp ? typeof(WearView) : typeof(LevelView),
                SessionStep.Finished => Mine.KnowsAuto ? typeof(WaitView) : typeof(AutoView),
                _ => typeof(PassView), // also a step that this app does not know yet
            };
            if (_view?.GetType() == type) return _view;
            _view = (StepView)Activator.CreateInstance(type)!;
            _view.Page = this;
            _since = 0;
            return _view;
        }

        public override IEnumerable<Element> Parts()
        {
            yield return Make.Part("Place", "art", "fill", 0, 0, 1080, 2340, e => (e.Art, e.Form) = (View().Ground, "cover"));
            foreach (var e in View().Parts()) yield return e;
        }

        public override async Task LoadAsync()
        {
            var request = ++_requests;
            if (IsOld)
            {
                _asked = View(); // it waits for this one answer, and asks no second time
                // First how it stands by now: else the battle that was just won would be offered once more.
                // One question and not all of them: the desk asks for the rest itself when another scene was in between.
                if (Desk.Player.Loaded)
                {
                    var now = await Desk.Server.Service<IProgressService>().GetProgress();
                    if (request != _requests || !Stands) return; // from before by now, and it would undo what came after it
                    var here = Desk.Player.Progress;
                    (here.ServerTimeMs, here.Session, here.Stages, here.Daily, here.DailyEndsAtMs, here.Unlocks, here.Next) = (now.ServerTimeMs, now.Session, now.Stages, now.Daily, now.DailyEndsAtMs, now.Unlocks, now.Next);
                }
                _said = new Said();
                Show();
            }
            await (_asked = View()).LoadAsync();
        }

        public override void Covered() => _said = null;

        public override string? Target => View().Target;
        public override void Tapped(string id) => View().Tapped(id);
        public override void Swiped(string name, int way) => View().Swiped(way);

        /// <summary>Nothing leads back from here. The gesture of the phone does nothing, as on Home.</summary>
        public override bool GoesBack() => true;

        public override void Tick(float milliseconds)
        {
            _since += milliseconds;
            if (Desk.Player.Loaded && !IsOld && Session.Step == SessionStep.Finished && Mine.KnowsAuto && _view is not { Holds: true })
            {
                Mine.IsOver();
                // With each picture: it does nothing while this page is going already. Home lies behind it. Should it ever not, he goes there all the same.
                if (!Desk.Back() && Desk.Way.Depth < 2) Desk.Go(MenuFrame.Home);
                return;
            }
            var view = View();
            if (view != _asked) Next(); // it came with an answer, or with the time: now it asks for what it needs
            view.Tick(milliseconds);
            if (!Stands) return;
            foreach (var e in view.Moving(_since)) Change(e);
        }

        internal void Draw() => Show();
        internal void Alter(Element part) => Change(part);

        /// <summary>It happened: this view may be over now, and the next one asks for what it needs.</summary>
        internal void Next()
        {
            Show();
            Desk.Load(this);
        }

        /// <summary>
        /// One step to the server. No line: the desk asks to try again and sends the very same request. A refusal, as after a step on another phone: the
        /// desk says why, asks for the player anew, and this page shows the step where he is by now.
        /// </summary>
        internal void Send<TRequest>(TRequest request, Func<IProgressService, TRequest, UnaryResult<ProgressReply>> call, Action? done = null, Func<RpcException, bool>? refused = null)
            where TRequest : IChangeRequest => _ = Desk.ChangeAsync(request, (GameConnection server, TRequest r) => call(server.Service<IProgressService>(), r), reply =>
            {
                done?.Invoke(); // first: with the answer the step is another one, and a view that wants to show something says so before
                Take(reply);
                if (Stands) Next();
            }, refused);

        internal void Pass(SessionStep step, Func<RpcException, bool>? refused = null) =>
            Send(new PassStepRequest { RequestId = Guid.NewGuid(), Seen = Session.Seen, Step = step }, (s, r) => s.PassStep(r), null, refused);

        /// <summary>A step that gives nothing says nothing about crystals either. That does not mean that there are none.</summary>
        private void Take(ProgressReply reply)
        {
            if (reply.Received.Lines.Length == 0) reply.Received.Balances = new Balances { CrystalsPaid = Desk.Player.CrystalsPaid, CrystalsFree = Desk.Player.CrystalsFree };
            Desk.Player.Take(reply);
        }
    }

    /// <summary>What one step of the session shows and does. Its parts stand on the glass as those of every page do.</summary>
    internal abstract class StepView
    {
        internal SessionPage Page { get; set; } = null!;
        protected MenuDesk Desk => Page.D;
        protected FirstSessionInfo Session => Page.Session;

        public virtual string Ground => "place";

        /// <summary>It still shows what was just done. Until then the next step waits.</summary>
        public virtual bool Holds => false;

        public abstract IEnumerable<Element> Parts();

        /// <summary>What moves by itself, since the view came: the same parts as in Parts, in another place.</summary>
        public virtual IEnumerable<Element> Moving(float since) => HasGo ? new[] { Glow(since) } : Array.Empty<Element>();

        public virtual Task LoadAsync() => Task.CompletedTask;
        public virtual void Tapped(string id) { }
        public virtual void Swiped(int way) { }

        /// <summary>As MenuPage has it: "Battle" and "Keep them" stand at one place.</summary>
        public virtual string Target => GetType().Name;
        public virtual void Tick(float milliseconds) { }

        /// <summary>The one place to tap is there.</summary>
        protected virtual bool HasGo => false;

        protected string Text(string id, params (string Key, object? Value)[] values) => Desk.Words.Text(id, values);
        protected string Name(string unit) => Things.Name(Desk.Words, unit);

        /// <summary>What it is about, at the top, and one line below.</summary>
        protected static IEnumerable<Element> Head(string text, string? line)
        {
            yield return Make.Part("Head/Band", "panel", "top", 40, 152, 1000, line == null ? 130 : 188);
            yield return Make.Text("Head", "top", 70, 172, 940, 90, text, "title", "center");
            if (line != null) yield return Make.Text("Line", "top", 70, 258, 940, 60, line, "body", "center");
        }

        // The button at the foot, 640 x 156, and the light around it: glow.png has its edge 90 of 640 and of 300 inside.
        private const float X = 220, Y = 1886, Wide = 640, High = 156;

        /// <summary>The one place to tap, with its light.</summary>
        protected IEnumerable<Element> Go(string text, bool ready = true, bool waits = false)
        {
            yield return Glow(0);
            yield return Make.Part("Go", "main-button", "bottom", X, Y, Wide, High, e =>
            {
                (e.Text, e.Role) = (text, "title");
                if (!ready) e.Tint = "off";
                if (waits) e.State = State.Loading;
            });
        }

        protected static Element Glow(float since)
        {
            var more = SessionPage.IsStill ? 0 : 14 * (1 - (float)Math.Cos(since * Math.PI * 2 / SessionPage.Breath));
            float wide = Wide * 640 / 460 + more, high = High * 300 / 120 + more;
            return Make.Part("Glow", "art", "bottom", X + Wide / 2 - wide / 2, Y + High / 2 - high / 2, wide, high, e => (e.Art, e.Tint) = ("glow", "skill"));
        }

        private readonly Patience _patience = new Patience();

        /// <summary>There was no answer, and he closed the message that says so: now only he can go on.</summary>
        protected bool HasToAsk => _patience.IsOver;

        /// <summary>For a view that has nothing to show yet: the button when it has to be, its time, and its tap.</summary>
        protected IEnumerable<Element> AskAgain() => HasToAsk ? Go(Text(TextIds.GoOn)) : Array.Empty<Element>();

        protected void Waits(float milliseconds)
        {
            if (_patience.Tick(Desk, milliseconds)) Page.Draw();
        }

        protected void Asks(string id)
        {
            if (id != "Go" || !HasToAsk) return;
            _patience.Again();
            Page.Draw();
            Desk.Refresh();
        }

        /// <summary>A picture around its middle.</summary>
        protected static Element Picture(string id, string art, string at, float middleX, float middleY, float width, float height, string? tint = null, float turn = 0) =>
            Make.Part(id, "art", at, middleX - width / 2, middleY - height / 2, width, height, e => (e.Art, e.Tint, e.Turn) = (art, tint, turn));

        /// <summary>A hero on the lit stone. hop: how high he is just now.</summary>
        protected IEnumerable<Element> Hero(string unit, float middleX, float footY, float size, float hop = 0, string? swipe = null)
        {
            yield return Picture("Stone", "portal_floor", "field", middleX, footY + 8 * size, 860 * size, 296 * size);
            yield return Figure(unit, middleX, footY, size, hop, swipe);
        }

        /// <summary>The figures of the fights are 720 x 864 and stand at their lower edge.</summary>
        protected Element Figure(string unit, float middleX, float footY, float size, float hop, string? swipe = null)
        {
            var art = Things.Fighter(unit);
            var e = Picture("Figure", art, "field", middleX, footY - 432 * size - hop, 720 * size, 864 * size);
            if (swipe == null) return e;
            (e.Swipe, e.HitNumbers) = (swipe, new[] { middleX - 360 * size, footY - 864 * size, 720 * size, 864 * size });
            return e;
        }

        /// <summary>He jumps for joy, twice, and lands: how high he is so long after he began.</summary>
        protected static float Joy(float since) => SessionPage.IsStill || since < 0 || since > 840 ? 0 : 80 * (float)Math.Abs(Math.Sin(since / 420 * Math.PI));

        /// <summary>He breathes: a few units up and down, so that nobody is a still picture.</summary>
        protected static float Calm(float since) => SessionPage.IsStill ? 0 : 7 * (1 - (float)Math.Cos(since * Math.PI * 2 / 2600));
    }

    /// <summary>Nothing is known yet, or it is all over.</summary>
    internal sealed class WaitView : StepView
    {
        protected override bool HasGo => HasToAsk;
        public override IEnumerable<Element> Parts() => AskAgain();
        public override void Tapped(string id) => Asks(id);

        private bool _asked;

        /// <summary>
        /// Somebody else may have heard that there was no answer, as the result of a fight that lay in front, and nobody asks any more: then this one does, once. When that gets no answer either, the
        /// player reads it here, and has the button.
        /// </summary>
        public override void Tick(float milliseconds)
        {
            if (!_asked && !Desk.Player.Loaded && !Desk.Player.IsAsking && !Desk.Busy && Desk.PopUp == null)
            {
                _asked = true;
                Desk.Refresh();
            }
            Waits(milliseconds);
        }
    }

    /// <summary>
    /// A step that passes by itself: the age, which Boot has asked for, and the way to Home. It is sent once. When that did not go, the player decides:
    /// nothing is sent again and again behind his back.
    /// </summary>
    internal sealed class PassView : StepView
    {
        private string? _sent;
        private bool _asks;

        protected override bool HasGo => _asks;

        public override IEnumerable<Element> Parts()
        {
            if (!_asks) yield break;
            var age = Session.Step == SessionStep.AgeQuestion;
            if (age)
                foreach (var e in Head(Text(TextIds.AgeTitle), Text(TextIds.AgeLine))) yield return e;
            foreach (var e in Go(Text(age ? TextIds.AgeGo : TextIds.GoOn))) yield return e;
        }

        public override void Tick(float milliseconds)
        {
            if (Desk.Busy || Desk.PopUp != null) return;
            if (_sent == null) Send();
            else if (!_asks)
            {
                _asks = true;
                Page.Draw();
            }
        }

        public override void Tapped(string id)
        {
            if (id != "Go") return;
            if (Session.Step == SessionStep.AgeQuestion) Ask();
            else Send();
        }

        private void Send()
        {
            _sent = Session.Seen;
            Page.Pass(Session.Step, e =>
            {
                if (ServerFaults.CodeOf(e) != ProgressErrorCodes.AgeNotAnswered) return false;
                _asks = true; // the page itself says what is missing
                Page.Draw();
                return true;
            });
        }

        /// <summary>The question of the menus, for whom the server took no answer at the start.</summary>
        private void Ask() => Desk.Open(new MenuPages.AgePopUp(_ => Send()));
    }
}
