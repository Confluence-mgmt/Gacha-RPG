using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game.App;
using Game.UiKit;

namespace Game.Menu
{
    public enum MenuFoot
    {
        /// <summary>The six tabs.</summary>
        Tabs,

        /// <summary>The five round buttons of the quest places.</summary>
        Quests,

        /// <summary>Nothing, as while a team is changed.</summary>
        Nothing,

        /// <summary>The six tabs, dull and without an answer: the page has its own way out.</summary>
        Dark,
    }

    /// <summary>
    /// One page between the top bar and the tabs. It says what is on it, in Parts, and calls Show when that is something else now.
    /// The rest is done here: what is new comes in as a list does, what was there before stands still and only changes, and a list
    /// stays where the finger left it. Plain C#: the same page runs in a test without Unity.
    /// </summary>
    public abstract class MenuPage
    {
        internal MenuDesk? On { get; set; }
        internal float ListAt { get; set; }

        /// <summary>
        /// Its last question got no answer, and nobody asks again: the player closed the message without Retry. A main button that would only wait says Retry then (MenuFrame), so no page is left with
        /// one that never wakes up.
        /// </summary>
        internal bool Unanswered { get; set; }

        /// <summary>How often it has asked: only the last question counts.</summary>
        internal int TimesAsked { get; set; }

        /// <summary>The main button asks again, instead of what the page would do with it.</summary>
        internal bool AsksAgain => Unanswered && !MainReady && MainWaits;

        /// <summary>Everything a page may ask for: the player, the server, the words, the way to other pages.</summary>
        protected MenuDesk Desk => On ?? throw new InvalidOperationException(GetType().Name + " is not open yet");

        /// <summary>What the one who led here gave along: MenuDesk.Go(place, with). Null: nothing.</summary>
        public object? With { get; internal set; }

        /// <summary>The dark at the upper end of its list, which is there only while rows have gone out under it. See MenuFrame.</summary>
        internal Element? Lid { get; set; }
        internal Element? Sill { get; set; }
        internal bool LidShown { get; set; }

        /// <summary>A list that goes on grows dark at that end instead of being cut. This is the color of the dark: that of the ground.</summary>
        public virtual string SoftTint => "shade";

        /// <summary>So much of the lower end is under the dark at rest. Less where the list ends with a whole row then: that one is to be read.</summary>
        public virtual float SoftAtRest => MenuFrame.SoftHigh;

        /// <summary>The words on the title plate, ready to show. Null: no plate.</summary>
        public virtual string? Title => null;

        /// <summary>At the right end of the plate, such as "12/50".</summary>
        public virtual string? TitleCount => null;

        /// <summary>The one orange button at the foot, called "Main". Null: none.</summary>
        public virtual string? Main => null;

        /// <summary>
        /// What all of its buttons are about now, when that can become something else while the page stands there: the hero who is shown, the team, how many of it. A finger that is down when this changes
        /// has pressed nothing (Element.SaysTheSame). Null: always the same.
        /// </summary>
        public virtual string? Target => null;

        /// <summary>What the main button takes or costs, where its word does not say it: "Sell" sells what is chosen now. Null: its word says all.</summary>
        public virtual string? MainMeans => null;

        /// <summary>False: the main button is dull. It still takes a tap, so that the page can say what is missing.</summary>
        public virtual bool MainReady => true;

        /// <summary>It is dull only because an answer of the server is missing. When none comes, it says Retry and asks again; the page has nothing to do for that. False: what is missing is up to the player, or the page asks again itself.</summary>
        public virtual bool MainWaits => false;

        public virtual bool HasBack => true;

        /// <summary>What it has at the foot. A place of the quests has their own bar, and its title stands in the middle at the top.</summary>
        public virtual MenuFoot Foot => MenuFoot.Tabs;

        /// <summary>False: a place without the top bar, as a town.</summary>
        public virtual bool HasTopBar => Foot != MenuFoot.Quests;

        /// <summary>The bright place: only for Home, the portal and rooms. Behind anything to read lies the painted ground of its part of the app, soft and in its color (T-273): who asks for QuietGround gets that one from the frame (BannerArt.GroundOf).</summary>
        public const string BrightGround = "place", QuietGround = "place_calm";

        /// <summary>The picture behind it. Null: the page brings one itself, as its first part.</summary>
        public virtual string? Ground => QuietGround;

        /// <summary>So many times as high as drawn its rows may get while they are few. Rows with words on them look torn beyond a third; banners are pictures and take more.</summary>
        public virtual float MostStretch => 1.35f;

        /// <summary>Where the rows begin that count as a short or a long list, as drawn. Null: with the first thing in the list. For a page that puts a picture above a few rows and makes it larger the fewer they are: that picture does not make them many.</summary>
        public virtual float? RowsFrom => null;

        /// <summary>A scene of its own fills most of it, such as the stage of a hero. What one sees around that stays dark: of another place only strips would show, and two blind judges took them for a mistake (T-273).</summary>
        public virtual bool HasScene => false;

        /// <summary>
        /// The place that a banner under a short list leads to, so that no page ends in a dark half: one of MenuFrame.Leads. It comes only while the rows fill less than half of their room,
        /// and only to a place that is open. Null: none.
        /// </summary>
        public virtual string? LeadsTo => null;

        /// <summary>Way.Fade between the menus and the quest places.</summary>
        public virtual Way Way => Way.Page;

        /// <summary>What plays while it is in front. Null: what plays under it goes on, and under a page that is the music of Home.</summary>
        public virtual Track? Music => null;

        /// <summary>
        /// Everything on it that is not the frame. Rects as docs/REFERENCE_TOUR.md has them, 140 more at the top, 369 more at the
        /// bottom (UiKit/README.md). Rows are at "list". Called again with every Show, so it only looks and changes nothing.
        /// </summary>
        public abstract IEnumerable<Element> Parts();

        /// <summary>Each time the page comes up, also on the way back to it. What fails in here is told to the player.</summary>
        public virtual Task LoadAsync() => Task.CompletedTask;

        public virtual void Tapped(string id) { }
        public virtual void Slid(string id, float value) { }

        /// <summary>The back gesture of the phone. True: the page has done something of its own, as one that nothing leads back to.</summary>
        public virtual bool GoesBack() => false;

        /// <summary>way: 1 is the next one, -1 the one before.</summary>
        public virtual void Swiped(string name, int way) { }

        /// <summary>With every picture, while it is in front or lies under a pop-up. For what changes by itself.</summary>
        public virtual void Tick(float milliseconds) { }

        /// <summary>
        /// Somebody wants to go from here, by whatever way. False: not yet, because something runs that must not end half done. Then the page calls Desk.GoOn
        /// itself as soon as it is through: he comes to where he wanted to go. Another scene does not ask.
        /// </summary>
        public virtual bool MayLeave() => true;

        /// <summary>
        /// It is gone for good, or another scene comes. Not when another page only lies in front of it: that is Covered. Whether it is shown is
        /// no matter for a flag of its own, ask Stands.
        /// </summary>
        public virtual void Left() { }

        /// <summary>The player goes from here, forward, back or to another scene. For what must not stay over the next page, such as the keyboard. A pop-up has only Left.</summary>
        public virtual void Covered() { }

        /// <summary>
        /// This page is the one shown, or this pop-up is open. Ask it after every answer, before a window opens, a way is gone or the next step is
        /// sent: the player may have gone on meanwhile. Show and Desk.Load ask it by themselves.
        /// </summary>
        protected bool Stands => On?.Stands(this) == true;

        /// <summary>How far a finger has pushed the list up now.</summary>
        protected float Pushed => On?.Pushed(this) ?? 0;

        /// <summary>
        /// The part of this id is like this now, and nothing else is new: for a row that walks (LongList), and for what changes with every
        /// picture. Parts must say the same from now on.
        /// </summary>
        protected void Change(Element part) => On?.Change(this, part);

        /// <summary>Something on it is new. Does nothing while the page does not stand there.</summary>
        protected void Show() => On?.ShowAgain(this);
    }

    /// <summary>
    /// A box over everything, which darkens. It has no title plate and no Back. It brings its buttons itself, the one that closes it
    /// is called "Close" and calls Desk.Close. As long as Parts has none, while it loads or for good, the frame puts one there.
    /// </summary>
    public abstract class MenuPopUp : MenuPage
    {
        public sealed override Way Way => Way.PopUp;
        public sealed override bool HasBack => false;

        /// <summary>False: there is no way out but through its other buttons. Almost never right.</summary>
        public virtual bool HasClose => true;

        /// <summary>The Close that stands there now came from the frame, so the frame closes.</summary>
        internal bool FrameCloses { get; set; }
    }
}
