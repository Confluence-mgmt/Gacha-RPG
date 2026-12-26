using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.FramePlayer
{
    /// <summary>
    /// A figure in the scene. Its transform stands on the ground between the feet, and one pixel of the art is a hundredth of a
    /// unit. It never moves by itself: call Advance once for each picture of the screen, with the time that is to go by.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FigureView : MonoBehaviour
    {
        private UnitPictures _pictures = null!;
        private SpriteRenderer[] _parts = null!;
        private Transform _body = null!;
        private SortingGroup _group = null!;
        private (FigureAction? Action, int Frame) _shown;

        public ActionPlayer Player { get; private set; } = null!;

        /// <summary>Which figure is in front of another. All its parts stay together.</summary>
        public int SortingOrder { get => _group.sortingOrder; set => _group.sortingOrder = value; }

        /// <summary>The files face left. True turns the figure to the right.</summary>
        public bool FacesRight
        {
            get => _body.localScale.x < 0;
            set => _body.localScale = new Vector3(value ? -1 : 1, 1, 1);
        }

        /// <summary>Lies over the picture: white leaves it as it is, and alpha makes it see-through.</summary>
        public Color Color
        {
            get => _parts[0].color;
            set { foreach (var part in _parts) part.color = value; }
        }

        /// <summary>Shows nothing until Player.Play and the next Advance or Draw.</summary>
        public static FigureView Create(UnitPictures pictures, Transform parent)
        {
            var root = new GameObject(pictures.Figure.Name);
            root.transform.SetParent(parent, false);
            var view = root.AddComponent<FigureView>();
            view._pictures = pictures;
            view.Player = new ActionPlayer(pictures.Figure);
            view._group = root.AddComponent<SortingGroup>();
            view._body = Child("Body", root.transform);
            view._parts = pictures.Figure.Parts.Select(part =>
            {
                var place = Child(part.Set.Name, view._body);
                place.localPosition = InScene(part.Place);
                var drawn = place.gameObject.AddComponent<SpriteRenderer>();
                drawn.sortingOrder = part.Depth;
                return drawn;
            }).ToArray();
            pictures.Add(view);
            return view;
        }

        /// <summary>Its pictures are about to go. It lives on and shows nothing.</summary>
        internal void Empty()
        {
            foreach (var part in _parts)
                if (part != null) part.sprite = null;
        }

        private void OnDestroy() => _pictures?.Remove(this);

        /// <summary>Lets time go by, in seconds, and draws what is there then.</summary>
        public void Advance(double seconds)
        {
            Player.Advance(seconds);
            Draw();
        }

        /// <summary>Draws the frame of the player, if it is another than before.</summary>
        public void Draw()
        {
            if (Player.Action == null || _shown == (Player.Action, Player.Frame)) return;
            _shown = (Player.Action, Player.Frame);
            Draw(Player.Action.Name, Player.Frame);
        }

        /// <summary>Draws one frame of any action, whatever the player does: for the onion skin.</summary>
        public void Draw(string action, int frame)
        {
            for (var i = 0; i < _parts.Length; i++) _parts[i].sprite = _pictures.SpriteOf(_pictures.Figure.Parts[i], action, frame);
        }

        /// <summary>Where a hit or an effect is in the scene now, on a turned or smaller figure too.</summary>
        public Vector3 PlaceOf(FrameEvent happened) => _body.TransformPoint(InScene(happened.Place));

        private static Vector3 InScene(ArtPoint place) => new Vector3((float)place.X, (float)place.Y, 0) / UnitPictures.PixelsPerUnit;

        private static Transform Child(string childName, Transform parent)
        {
            var child = new GameObject(childName).transform;
            child.SetParent(parent, false);
            return child;
        }
    }
}
