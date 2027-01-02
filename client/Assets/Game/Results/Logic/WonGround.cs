using System;
using System.Collections.Generic;
using Game.BattleView;
using Game.Menu;
using Game.UiKit;
using GameConfig = Game.Config.GameConfig;

namespace Game.Results
{
    /// <summary>
    /// What lies behind the pages after a won fight (T-274): the place where it was fought, dimmed, and sparks that rise before it. So a page is never a black one with a few words on it, and something
    /// lives on it when everything has come to rest. Places only move, nothing grows brighter or darker, so nothing here can flash (R85).
    /// </summary>
    internal sealed class WonGround
    {
        /// <summary>It takes a step so often, as Home does: less than a point of the glass each time, and nothing is made in between.</summary>
        public const float Beat = 50;

        /// <summary>Where each spark rises, how large it is, for how long, and how far it is along when the page comes.</summary>
        private static readonly (float X, float Size, float Lasts, float Ahead)[] Sparks =
        {
            (90, 26, 9100, .1f), (250, 16, 7300, .55f), (410, 20, 11_900, .8f), (640, 14, 8300, .3f), (790, 24, 10_300, .65f), (930, 18, 7900, .05f), (1010, 28, 12_700, .45f),
        };

        private const float From = 1990, Way = 1500;

        private readonly string _picture;
        private float _here, _beat;

        public WonGround(GameConfig config, string stage) => _picture = "ground_" + BattleView.Place.Of(config, stage).Id;

        /// <summary>How long the page stands, for whoever breathes on it.</summary>
        public float Here => _here;

        /// <summary>The whole glass, in the place of the quiet one.</summary>
        public void Lay(Element place) => place.Art = _picture;

        public IEnumerable<Element> Air()
        {
            for (var i = 0; i < Sparks.Length; i++) yield return Spark(i);
        }

        public Element Spark(int i)
        {
            var (x, size, lasts, ahead) = Sparks[i];
            var way = (_here / lasts + ahead) % 1;
            // It comes out of nothing and goes into nothing: as a point, and not by light.
            var now = Math.Max(1, size * 2 * Math.Min(1, 5 * Math.Min(way, 1 - way)));
            return Make.Part("Air/" + i, "art", "top", Math.Min(1080 - now, x + 26 * (float)Math.Sin(way * 9 + i) - now / 2), From - Way * way - now / 2, now, now, e => (e.Art, e.Tint, e.Still) = ("chest_glow", "skill", true));
        }

        public static int Count => Sparks.Length;

        /// <summary>True when what lives takes a step now.</summary>
        public bool Passes(float milliseconds)
        {
            if (DropsPage.Still?.Invoke() == true) return false;
            _here += milliseconds;
            _beat += milliseconds;
            if (_beat < Beat) return false;
            _beat %= Beat;
            return true;
        }
    }
}
