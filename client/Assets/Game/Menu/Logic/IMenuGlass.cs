using System;
using Game.UiKit;

namespace Game.Menu
{
    /// <summary>One KitScreen, or in tests one on paper.</summary>
    public interface IMenuScreen
    {
        event Action<string>? Tapped;
        event Action<string, float>? Slid;
        event Action<string, int>? Swiped;
        event Action? Closed;

        /// <summary>Asked with each finger that comes down on a button: false, and it has pressed nothing (Haste). The second word is false when a test only asks.</summary>
        Func<string, bool, bool>? MayPress { set; }

        /// <summary>It is drawn: what it takes the place of can go.</summary>
        bool Ready { get; }
        float ListAt { get; set; }
        void Change(string id, Action<Element> change);
        void Roll(string id, long from, long to);

        /// <summary>The next one takes its place. A finger that is down here is down there from now on, on the same part, or has pressed nothing when that is not there.</summary>
        void HandTo(IMenuScreen next);

        /// <summary>It leaves in its own way and says Closed.</summary>
        void Close();

        /// <summary>Gone at once, without a word.</summary>
        void Drop();
    }

    /// <summary>Where the menus are drawn: in Unity, or in tests on paper. All of Menu/Logic runs with either.</summary>
    public interface IMenuGlass
    {
        Look Look { get; }

        /// <summary>In the measures of the parts: 1080 on a phone, more on a tablet.</summary>
        float Width { get; }

        /// <summary>How high the part of the glass is that is ours, in units of the canvas. 0: not known before the first picture.</summary>
        float High { get; }

        /// <summary>A higher layer lies over a lower one.</summary>
        IMenuScreen Open(ScreenLayout layout, Way way, int layer);
    }
}
