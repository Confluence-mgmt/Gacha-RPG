using System;
using Game.BattleView;
using UnityEngine;

namespace Game.Impact
{
    /// <summary>
    /// The dark shape, the rim and the soft dark behind it of every enemy who is struck (<see cref="StruckLook"/>). It draws the picture that he shows anyway once more, in one
    /// color, so it fits whoever draws him: his body is the last sprite under his holder.
    /// </summary>
    internal sealed class StruckPainter : IDisposable
    {
        private const float PixelsPerUnit = 100;

        // Of sprites with one order the nearer one is drawn later. Two figures are .01 apart (MotionLooks).
        private const float DarkNear = -.002f, RimFar = .003f, HaloFar = .004f;

        private readonly BattleScreen _screen;
        private readonly Fight _fight;
        private readonly Material _shape;
        private readonly SpriteRenderer?[] _bodies;
        private readonly Set[] _sets;
        private readonly GameObject _holder;

        public StruckPainter(BattleScreen screen, ImpactPictures pictures)
        {
            (_screen, _fight) = (screen, screen.Fight!);
            _shape = new Material(Resources.Load<Shader>("Struck"));
            _holder = new GameObject("Struck");
            _holder.transform.SetParent(screen.Field!, false);
            _bodies = new SpriteRenderer?[_fight.Figures.Count];
            for (var i = 0; i < _bodies.Length; i++)
                if (_fight.Figures[i].IsEnemy && screen.HolderOf(i) is { } holder && holder.GetComponentsInChildren<SpriteRenderer>(true) is { Length: > 0 } all) _bodies[i] = all[all.Length - 1];
            var most = 1;
            foreach (var wave in _fight.Setup.Waves) most = Math.Max(most, wave.Enemies.Length);
            _sets = new Set[most];
            for (var i = 0; i < most; i++) _sets[i] = new Set(_holder.transform, _shape, pictures);
        }

        public void Paint(ImpactShow show, FieldLayout layout)
        {
            var used = 0;
            for (var i = 0; i < _bodies.Length && used < _sets.Length; i++)
            {
                var look = show.LookOf(i);
                var body = _bodies[i];
                if (look.IsNothing || body == null || !body.enabled || body.sprite == null || !body.gameObject.activeInHierarchy) continue;
                _sets[used++].Show(look, body, _fight.PlaceSeen(layout, _fight.Figures[i]), _screen.Field!, layout);
            }
            for (; used < _sets.Length; used++) _sets[used].Hide();
        }

        public void Dispose()
        {
            foreach (var set in _sets) set.Drop();
            if (_holder != null) UnityEngine.Object.Destroy(_holder);
            UnityEngine.Object.Destroy(_shape);
        }

        private static Color ColorOf(int shade, float alpha) => new Color(FilmColor.PartOf(shade, 0), FilmColor.PartOf(shade, 1), FilmColor.PartOf(shade, 2), alpha);

        private sealed class Set
        {
            private readonly SpriteRenderer _halo, _dark;
            private readonly SpriteRenderer[] _rim = new SpriteRenderer[StruckShow.RimCopies];
            private readonly GameObject _shapes;
            private readonly Transform _home;
            private SpriteRenderer? _of;

            public Set(Transform home, Material shape, ImpactPictures pictures)
            {
                _home = home;
                _halo = Put("Halo", home, pictures.Material);
                _halo.sprite = pictures.Of(ImpactPicture.Glow);
                _shapes = new GameObject("Shapes");
                _shapes.transform.SetParent(home, false);
                for (var i = 0; i < _rim.Length; i++) _rim[i] = Put("Rim " + i, _shapes.transform, shape);
                _dark = Put("Dark", _shapes.transform, shape);
                Hide();
            }

            public void Show(in StruckLook look, SpriteRenderer body, in FigurePlace place, Transform field, FieldLayout layout)
            {
                if (!ReferenceEquals(_of, body))
                {
                    // So it leans, turns and leaps with him.
                    _of = body;
                    _shapes.transform.SetParent(body.transform, false);
                }
                if (!_shapes.activeSelf) _shapes.SetActive(true);
                Lay(_dark, body, look.Dark, StruckShow.DarkShade, Vector3.zero, DarkNear);
                var one = StruckShow.RimOf(look.Rim);
                for (var i = 0; i < _rim.Length; i++)
                {
                    var (right, up) = StruckShow.RimAt(i);
                    Lay(_rim[i], body, one, StruckShow.RimShade, body.transform.InverseTransformVector(field.TransformVector(new Vector3(right, up, 0) / PixelsPerUnit)), RimFar);
                }
                _halo.enabled = look.Halo > 0;
                if (!_halo.enabled) return;
                var at = field.InverseTransformPoint(body.transform.position);
                _halo.transform.localPosition = new Vector3((place.X - (layout.Width / 2)) / PixelsPerUnit, ((layout.Height / 2) - place.FeetY + (place.Height / 2)) / PixelsPerUnit, at.z + HaloFar);
                var (width, height) = Painter.SizeOf(ImpactPicture.Glow);
                _halo.transform.localScale = new Vector3(place.Width * StruckShow.HaloLarge / PixelsPerUnit, place.Height * StruckShow.HaloLarge / PixelsPerUnit * width / height, 1);
                _halo.color = ColorOf(StruckShow.HaloShade, look.Halo);
                _halo.sortingOrder = body.sortingOrder;
            }

            public void Hide()
            {
                if (_halo != null) _halo.enabled = false;
                if (_shapes != null && _shapes.activeSelf) _shapes.SetActive(false);
            }

            /// <summary>It hangs on somebody else's body by now.</summary>
            public void Drop()
            {
                if (_shapes != null) UnityEngine.Object.Destroy(_shapes);
            }

            private static void Lay(SpriteRenderer drawn, SpriteRenderer body, float alpha, int shade, Vector3 aside, float depth)
            {
                drawn.enabled = alpha > 0;
                if (!drawn.enabled) return;
                if (!ReferenceEquals(drawn.sprite, body.sprite)) drawn.sprite = body.sprite;
                drawn.transform.localPosition = new Vector3(aside.x, aside.y, depth);
                drawn.color = ColorOf(shade, alpha);
                drawn.sortingOrder = body.sortingOrder;
            }

            private static SpriteRenderer Put(string name, Transform parent, Material material)
            {
                var made = new GameObject(name);
                made.transform.SetParent(parent, false);
                var drawn = made.AddComponent<SpriteRenderer>();
                drawn.sharedMaterial = material;
                drawn.enabled = false;
                return drawn;
            }
        }
    }
}
