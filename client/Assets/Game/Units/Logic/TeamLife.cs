using System;

namespace Game.Units
{
    /// <summary>
    /// The life of a strip with a team (T-245): each of the four breathes as in a fight, one after the other, and a soft light goes over the wall. A page has one for as long as it is there. Time and nothing
    /// else, so it costs nothing in the pictures between two steps.
    /// </summary>
    public sealed class TeamLife
    {
        /// <summary>One breath as in a fight: 48 pictures of 24 in a second. From the 14th he stands half breathed out, from the 18th to the 36th wholly, and to the 40th half again.</summary>
        public const float Breath = 2000;
        private const float Frame = 1000 / 24f;

        private static int At(float time) => time < 14 * Frame || time >= 40 * Frame ? 0 : time < 18 * Frame || time >= 36 * Frame ? 1 : 2;

        /// <summary>So much later does the next one breathe. Four who breathe as one are a machine.</summary>
        public const float Later = 300;

        /// <summary>The light goes to the other side and comes back. It only moves and never grows brighter, so nothing here can be one of the flashes that R85 counts.</summary>
        public const float Light = 4800;

        /// <summary>The page goes one step in every third picture. One sees no difference, and two of three pictures make nothing.</summary>
        private const int Every = 3;

        /// <summary>He wants less movement: nobody breathes and the light stands. UnitsFeature asks the settings.</summary>
        public static Func<bool>? Still { get; set; }

        private float _time;
        private int _pictures, _out, _turned;
        private bool _calm;

        /// <summary>Where the light is, from -1 at the left to 1 at the right.</summary>
        public float Side { get; private set; }

        /// <summary>Which of his drawings this one shows: 0 breathed in, 1 half, 2 wholly out.</summary>
        public int Drawing(int place) => _out >> 2 * place & 3;

        /// <summary>Is that new since the step before?</summary>
        public bool Turned(int place) => (_turned >> 2 * place & 3) != 0;

        /// <summary>True: a step is done, and the page shows TeamStrip.Living. Between two steps nothing here changes, so a page that is built anew shows the same.</summary>
        public bool Tick(float milliseconds)
        {
            _time += milliseconds;
            if (++_pictures % Every != 0) return false;
            var (calm, before) = (Still?.Invoke() == true, _out);
            if (calm && _calm) return false; // once when it has just been switched, and then no more
            (_calm, _out) = (calm, 0);
            for (var place = 0; place < UnitsPage.SizeOfTeam && !calm; place++) _out |= At(Math.Max(0, _time - place * Later) % Breath) << 2 * place;
            (_turned, Side) = (_out ^ before, calm ? 0 : (float)Math.Sin(_time * Math.PI * 2 / Light));
            return true;
        }
    }
}
