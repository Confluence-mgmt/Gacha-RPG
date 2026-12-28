using System;
using System.Linq;
using Game.App;
using Game.FramePlayer;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.SummonScreens
{
    /// <summary>
    /// A unit with its own pictures on a page of the menus. FigureView would lie behind the page, so ActionPlayer says which frame it is
    /// and this shows its sprites in the part it stands on (FramePlayer/README.md). One pixel of the art is one unit of the design.
    /// </summary>
    internal sealed class FigureOnStage : IStageFigure
    {
        private readonly UnitPictures _pictures;
        private readonly ActionPlayer _player;
        private readonly VisualElement[] _parts;
        private readonly VisualElement _all = new VisualElement { name = "Figure of the unit", pickingMode = PickingMode.Ignore };
        private (FigureAction? Action, int Frame) _shown;

        private FigureOnStage(UnitPictures pictures)
        {
            _pictures = pictures;
            _player = new ActionPlayer(pictures.Figure);
            _all.style.position = Position.Absolute;
            _parts = pictures.Figure.Parts.Select(_ => new VisualElement { pickingMode = PickingMode.Ignore }).ToArray();
            // The one with the lowest depth lies at the back.
            foreach (var i in Enumerable.Range(0, _parts.Length).OrderBy(i => pictures.Figure.Parts[i].Depth))
            {
                _parts[i].style.position = Position.Absolute;
                _all.Add(_parts[i]);
            }
        }

        /// <summary>Null while the unit has no art, or art that is broken: then the stage lends it a figure of the look.</summary>
        public static IStageFigure? Of(string unit)
        {
            try { return UnitLibrary.Load(unit) is { } pictures ? new FigureOnStage(pictures) : null; }
            catch (FormatException e)
            {
                Debug.LogException(e);
                return null;
            }
        }

        public bool Play(string action) => _player.Play(action);

        public bool Advance(double seconds)
        {
            _player.Advance(seconds);
            // One that goes round and round has no end: once is enough here.
            return _player.Ended || _player.Action!.Loop && _player.Frame == _player.Action.Frames;
        }

        public void Draw(string ground, float x, float up)
        {
            if (_all.panel == null || _all.parent?.name != ground)
            {
                // The page was built anew, or this is its first frame.
                var frame = UnityEngine.Object.FindFirstObjectByType<SceneFrame>();
                var on = frame == null ? null : frame.Menu.Q(ground);
                if (on == null) return;
                on.Add(_all);
            }
            _all.style.left = x;
            _all.style.bottom = up;
            if (_shown == (_player.Action, _player.Frame)) return;
            _shown = (_player.Action, _player.Frame);
            for (var i = 0; i < _parts.Length; i++)
            {
                var part = _pictures.Figure.Parts[i];
                var times = part.Set.IsPixels ? 2 : 1; // true pixels are as large as in a fight (R75)
                var sprite = _pictures.SpriteOf(part, _player.Action!.Name, _player.Frame);
                var s = _parts[i].style;
                if (sprite == null)
                {
                    s.backgroundImage = StyleKeyword.None;
                    continue;
                }
                s.backgroundImage = new StyleBackground(sprite);
                s.width = sprite.rect.width * times;
                s.height = sprite.rect.height * times;
                s.left = ((float)part.Place.X - sprite.pivot.x) * times;
                s.bottom = ((float)part.Place.Y - sprite.pivot.y) * times;
            }
        }

        public void Hide()
        {
            foreach (var part in _parts) part.style.backgroundImage = StyleKeyword.None; // nobody holds a sprite when it goes
            _shown = (null, 0);
            _all.RemoveFromHierarchy();
        }
    }
}
