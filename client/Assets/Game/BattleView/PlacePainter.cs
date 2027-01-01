using Game.UiKit;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.BattleView
{
    /// <summary>Lays the pictures of a place behind the fight, and moves them a little against each other with the camera. Where and how far: Logic/Places/PlaceView.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(1_000)] // after everybody who moves the field (Impact), so it fits the same picture
    internal sealed class PlacePainter : MonoBehaviour
    {
        // Over the plain far side and ground of BattleStage (-10, -9), under the dark behind the figures of Impact (-5).
        private const int Farthest = -8, Black = 26_000;
        private const float Wide = 6_000;
        private static readonly int[] Corners = { 0, 1, 2, 0, 2, 3 };

        private readonly Layer?[] _layers = new Layer?[3];
        private readonly StageBlack _goes = new StageBlack(true); // BattleScreen has its card before it
        private Transform _field = null!;
        private SpriteRenderer _black = null!;
        private Fight _fight = null!;
        private FieldLayout? _layout;

        /// <param name="field">What the camera moves.</param>
        public static PlacePainter Make(Place place, Fight fight, PlainPictures pictures, Transform frame, Transform field)
        {
            var holder = new GameObject("Place");
            holder.transform.SetParent(field, false);
            var made = holder.AddComponent<PlacePainter>();
            (made._field, made._fight) = (field, fight);
            for (var i = 0; i < made._layers.Length; i++)
            {
                var texture = Resources.Load<Texture2D>(place.PictureOf((PlaceLayer)i));
                if (texture == null) Debug.LogWarning($"{place.PictureOf((PlaceLayer)i)} is missing: the plain ground stays"); // a fight without its picture is still a fight
                else made._layers[i] = new Layer(texture, holder.transform, Farthest + i);
            }
            made._black = pictures.Put("Black", frame, pictures.Bar, Black);
            made._black.transform.localPosition = new Vector3(-Wide / 2, 0, 0) / PlainPictures.PixelsPerUnit;
            made._black.transform.localScale = new Vector3(Wide, Wide, 1) / PlainPictures.PixelsPerUnit;
            made.Darken();
            return made;
        }

        /// <summary>For a new size of the screen.</summary>
        public void Fit(FieldLayout layout)
        {
            _layout = layout;
            for (var i = 0; i < _layers.Length; i++) _layers[i]?.Fit((PlaceLayer)i, layout);
            LateUpdate();
        }

        private void LateUpdate()
        {
            Darken();
            if (_layout == null) return;
            // Where the camera has the middle of the horizon now, and where it lies at rest.
            var rest = new Vector3(0, (_layout.Height / 2) - PlaceView.HorizonOf(_layout), 0) / PlainPictures.PixelsPerUnit;
            var zoom = _field.localScale.x;
            var way = (_field.localPosition + (rest * zoom) - rest) * PlainPictures.PixelsPerUnit;
            for (var i = 0; i < _layers.Length; i++)
            {
                if (_layers[i] is not { } layer) continue;
                var (x, y) = PlaceView.StaysBack((PlaceLayer)i, way.x, way.y);
                layer.Holder.localPosition = new Vector3(x, y, 0) / (PlainPictures.PixelsPerUnit * zoom);
            }
        }

        private void Darken()
        {
            var black = _goes.At(_fight.Clock.Time, _fight.Clock.IsHeld);
            _black.enabled = black > 0;
            _black.color = KitArt.OfASheet(0, black);
        }

        private void OnDestroy()
        {
            foreach (var layer in _layers) layer?.Free();
        }

        /// <summary>One flat piece. A sprite cannot show a picture and its mirror images beside it, a mesh can: the texture repeats itself mirrored.</summary>
        private sealed class Layer
        {
            private readonly Mesh _mesh;
            private readonly Material _material;
            private readonly Texture2D _texture;

            public Layer(Texture2D texture, Transform parent, int order)
            {
                _texture = texture;
                var holder = new GameObject(texture.name);
                Holder = holder.transform;
                Holder.SetParent(parent, false);
                holder.AddComponent<MeshFilter>().sharedMesh = _mesh = new Mesh();
                var drawn = holder.AddComponent<MeshRenderer>();
                drawn.sharedMaterial = _material = new Material(Shader.Find("Sprites/Default")) { mainTexture = texture };
                drawn.shadowCastingMode = ShadowCastingMode.Off;
                drawn.receiveShadows = false;
                drawn.sortingOrder = order;
            }

            public Transform Holder { get; }

            public void Fit(PlaceLayer layer, FieldLayout layout)
            {
                var (all, one) = (PlaceView.CoverOf(layer, layout), PlaceView.PictureOf(layer, layout));
                Vector3 At(float x, float y) => new Vector3(x - (layout.Width / 2), (layout.Height / 2) - y, 0) / PlainPictures.PixelsPerUnit;
                Vector2 Of(float x, float y) => new Vector2((x - one.X) / one.Width, 1 - ((y - one.Y) / one.Height));
                _mesh.Clear();
                _mesh.vertices = new[] { At(all.X, all.Bottom), At(all.X, all.Y), At(all.Right, all.Y), At(all.Right, all.Bottom) };
                _mesh.uv = new[] { Of(all.X, all.Bottom), Of(all.X, all.Y), Of(all.Right, all.Y), Of(all.Right, all.Bottom) };
                var plain = KitArt.OfASheet(0xFFFFFF, 1); // as it is painted
                _mesh.colors = new[] { plain, plain, plain, plain };
                _mesh.triangles = Corners;
                _mesh.RecalculateBounds();
            }

            public void Free()
            {
                Destroy(_mesh);
                Destroy(_material);
#if !UNITY_EDITOR
                // In the editor it is an asset of the project: Game/FramePlayer/README.md.
                Resources.UnloadAsset(_texture);
#endif
            }
        }
    }
}
