using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.FramePlayer
{
    /// <summary>
    /// A hero in true pixels on a page of the menus, such as a team on its platforms. All ten have one, each his own.
    /// <code>
    /// var hero = PageFigure.Of("u04");           // null: he has no figure. Never that of somebody else
    /// ground.Add(hero); hero.Stand(540, 107);    // his soles, from the left and from the bottom of what he stands on
    /// hero.Advance(Time.deltaTime);              // once for each picture of the screen: he breathes. hero.Play("victory"): false when he cannot
    /// PageFigure.Free();                         // when the page goes: every figure is empty then, and their atlases are gone
    /// </code>
    /// </summary>
    public sealed class PageFigure : VisualElement
    {
        private static readonly Dictionary<string, (UnitPictures Pictures, UnitArt Art)> Drawn = new Dictionary<string, (UnitPictures, UnitArt)>();
        private static readonly List<PageFigure> Shown = new List<PageFigure>();

        private readonly UnitPictures _pictures;
        private readonly ActionPlayer _player;
        private readonly float _times;
        private (string Action, int Frame) _now;

        private PageFigure(UnitPictures pictures, float times)
        {
            (_pictures, _times) = (pictures, times);
            name = "Figure of " + pictures.Figure.Name;
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            _player = new ActionPlayer(pictures.Figure);
            _player.Play("idle");
            Shown.Add(this);
        }

        /// <param name="times">Units of the design for one pixel of the art. 2: as large as in a fight (R75). Whole numbers stay sharp.</param>
        public static PageFigure? Of(string unit, float times = 2) => (UnitLibrary.Load(unit) ?? DrawingsOf(unit)) is { } pictures && pictures.Figure.Name == unit ? new PageFigure(pictures, times) : null;

        /// <summary>His soles, in units of the design from the left and the bottom of his parent.</summary>
        public void Stand(float x, float up) => (style.left, style.bottom, style.width, style.height) = (x, up, 0, 0);

        public bool Play(string action) => _player.Play(action);

        public void Advance(double seconds)
        {
            _player.Advance(seconds);
            if (_now == (_player.Action!.Name, _player.Frame)) return;
            _now = (_player.Action.Name, _player.Frame);
            if (childCount == 0) Add(new VisualElement { pickingMode = PickingMode.Ignore });
            var sprite = _pictures.SpriteOf(_pictures.Figure.Parts[0], _now.Action, _now.Frame);
            var s = this[0].style;
            s.position = Position.Absolute;
            s.backgroundImage = sprite == null ? new StyleBackground(StyleKeyword.None) : new StyleBackground(sprite);
            if (sprite == null) return;
            (s.width, s.height, s.left, s.bottom) = (sprite.rect.width * _times, sprite.rect.height * _times, -sprite.pivot.x * _times, -sprite.pivot.y * _times);
        }

        public static void Free()
        {
            foreach (var one in Shown) one.Clear(); // nobody holds a sprite when it goes
            Shown.Clear();
            UnitLibrary.Clear();
            foreach (var (pictures, art) in Drawn.Values)
            {
                pictures.Dispose();
#if !UNITY_EDITOR
                foreach (var atlas in art.Parts[0].Atlases) Resources.UnloadAsset(atlas);
#endif
                UnityEngine.Object.Destroy(art);
            }
            Drawn.Clear();
        }

        /// <summary>Kaeda has her own drawings, and no animation.json: that is for whoever moves by it in a fight.</summary>
        private static UnitPictures? DrawingsOf(string unit)
        {
            if (Drawn.TryGetValue(unit, out var known)) return known.Pictures;
            TextAsset motion = Resources.Load<TextAsset>("Motion/" + unit + "/motion"), parts = Resources.Load<TextAsset>("Motion/" + unit + "/motion_parts");
            if (motion == null || parts == null) return null;
            var body = Body.Of(unit, false);
            var art = ScriptableObject.CreateInstance<UnitArt>();
            var json = StandingDrawings.Animation(unit, motion.text, parts.text, body.FeetX, body.FeetY);
            art.Parts = new[] { new UnitArt.PartArt { Set = unit, Json = json, Atlases = FrameSet.Read(json, unit).Atlases.Select(a => Resources.Load<Texture2D>("Motion/" + unit + "/" + a.File.Replace(".png", ""))).ToArray() } };
            var pictures = new UnitPictures(unit, art);
            Drawn.Add(unit, (pictures, art));
            return pictures;
        }
    }
}
