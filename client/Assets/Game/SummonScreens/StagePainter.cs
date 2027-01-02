using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Effects;
using Game.Impact;
using Game.Motion;
using Game.UiKit;
using UnityEngine;
using UnityEngine.Rendering;
using Element = Game.Sim.Element;
using Piece = Game.Impact.Piece;

namespace Game.SummonScreens
{
    /// <summary>
    /// Puts a <see cref="StageFight"/> before a camera: the place, the giant, the hero of the score sheets, his effects, and the dark and the sparks of Impact. The same parts, orders and numbers as in the
    /// Battle scene (BattleStage, PlacePainter, GiantLook, MotionLook, EffectPainter, FieldPainter, StruckPainter), whose painters need that scene.
    /// </summary>
    internal sealed class StagePainter : IDisposable
    {
        public const float PixelsPerUnit = 100;

        // As in the Battle scene: BattleStage, PlacePainter, FieldPainter and EffectPainter.
        private const int Farthest = -8, Behind = -5, Shadows = 0, Floor = 2, EffectFloor = 3, EffectAir = 14_900, Hits = 15_000, Light = 19_000, Lights = 2, MostGhosts = 4;

        // Of sprites with one order the nearer one is drawn later.
        private const float DarkNear = -.002f, RimFar = .003f, HaloFar = .004f;

        private static readonly int Shape = Shader.PropertyToID("_Shape"), Sway = Shader.PropertyToID("_Sway"), Glow = Shader.PropertyToID("_Glow"), Adds = Shader.PropertyToID("_Adds");
        private static readonly Vector4 GhostGlow = new Vector4(BodyShot.GhostRed, BodyShot.GhostGreen, BodyShot.GhostBlue, BodyShot.GhostMix);
        private static readonly Vector4 FireGlow = new Vector4(BodyShot.FireRed, BodyShot.FireGreen, BodyShot.FireBlue, BodyShot.FireMix);

        private readonly StageFight _fight;
        private readonly List<(PlaceLayer Layer, Mesh Mesh)> _grounds = new List<(PlaceLayer, Mesh)>();
        private readonly Transform _field;
        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();
        private readonly List<Texture2D> _lent = new List<Texture2D>();
        private readonly Dictionary<string, (Sprite Sprite, Vector2 Feet)> _drawings = new Dictionary<string, (Sprite, Vector2)>(StringComparer.Ordinal);
        private readonly Dictionary<string, Color> _tints;
        private readonly Sprite[] _shapes;
        private readonly SpriteRenderer[] _pieces, _ghosts = new SpriteRenderer[MostGhosts], _feet = new SpriteRenderer[PaintedGiant.Feet.Length];
        private readonly SpriteRenderer _giant, _body, _shadow, _halo, _dark;
        private readonly SpriteRenderer[] _rim = new SpriteRenderer[StruckShow.RimCopies];
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly Sheet _under, _between, _over;
        private readonly float[] _colors;

        public StagePainter(Transform root, StageFight fight, MotionParts parts, string place, PaintedBook book, byte[] atlas, byte[][] shapes)
        {
            _fight = fight;
            _field = new GameObject("Field").transform;
            _field.SetParent(root, false);
            using var art = new KitArt(); // only for its colors
            var plain = Keep(new Material(Shader.Find("Sprites/Default")));
            foreach (PlaceLayer layer in Enum.GetValues(typeof(PlaceLayer))) Ground(layer);

            _shapes = shapes.Select((bytes, i) =>
            {
                var (width, height) = Painter.SizeOf((ImpactPicture)i);
                return Flat(bytes, width, height, new Vector2(.5f, .5f), width);
            }).ToArray();
            var dot = new byte[64 * 64 * 4];
            for (var i = 0; i < 64 * 64; i++) dot[(i * 4) + 3] = (byte)Mathf.RoundToInt(255 * BodyLight.ShadowAt(new Vector2((((i % 64) + .5f) / 32) - 1, (((i / 64) + .5f) / 32) - 1).magnitude));
            var dark = Flat(dot, 64, 64, new Vector2(.5f, .5f), 64);
            for (var i = 0; i < _feet.Length; i++) _feet[i] = Put("Foot", plain, dark, Shadows);
            _shadow = Put("Shadow", plain, dark, Shadows);

            var giant = Lent(PaintedGiant.Picture);
            _giant = Put("Giant", plain, Keep(Sprite.Create(giant, new Rect(0, 0, giant.width, giant.height), new Vector2(PaintedGiant.SoleX, PaintedGiant.SoleY), PixelsPerUnit * giant.width / PaintedGiant.PictureWide, 0, SpriteMeshType.FullRect)), 0);
            // What lies over and round him while he is struck. It hangs on him, so it leans as he does.
            var struck = Keep(new Material(Resources.Load<Shader>("Struck")));
            for (var i = 0; i < _rim.Length; i++) _rim[i] = Put("Rim " + i, struck, _giant.sprite, 0);
            _dark = Put("Dark", struck, _giant.sprite, 0);
            foreach (var one in _rim.Append(_dark)) one.transform.SetParent(_giant.transform, false);
            _halo = Put("Halo", plain, _shapes[(int)ImpactPicture.Glow], 0);
            Drawings(parts, place);
            var figures = Keep(new Material(Resources.Load<Shader>("MotionBody")));
            for (var i = 0; i < MostGhosts; i++) _ghosts[i] = Put("After-image " + (i + 1), figures, null, 0);
            _body = Put("Body", figures, null, 0);

            var pieces = fight.Show.Field;
            _tints = ImpactRows.Tints.ToDictionary(tint => tint, art.Color);
            _pieces = new SpriteRenderer[pieces.Length];
            for (var i = 0; i < pieces.Length; i++)
                _pieces[i] = Put("Impact " + i, plain, null, i < ImpactShow.BehindTheFigures ? Behind : i < ImpactShow.UnderTheFigures ? Floor : i < pieces.Length - Lights ? Hits : Light);

            var elements = (Element[])Enum.GetValues(typeof(Element));
            _colors = new float[elements.Length * 3];
            foreach (var element in elements)
            {
                var color = art.Color(ImpactRows.TintOf(element)).linear;
                (_colors[(int)element * 3], _colors[((int)element * 3) + 1], _colors[((int)element * 3) + 2]) = (color.r, color.g, color.b);
            }
            var burns = Burning(book, atlas);
            _under = new Sheet("Effects under", _field, burns, () => fight.Effects.Under, null, EffectFloor);
            _between = new Sheet("Effects between", _field, burns, () => fight.Effects.Over, true, EffectFloor);
            _over = new Sheet("Effects over", _field, burns, () => fight.Effects.Over, false, EffectAir);
        }

        private FieldLayout _layout => _fight.Layout;

        /// <summary>The fight has a field of another size: the place goes with it. Everything else is put down anew with each picture.</summary>
        public void Fit()
        {
            foreach (var (layer, mesh) in _grounds) Lay(layer, mesh);
        }

        public void Paint()
        {
            var show = _fight.Show;
            var (left, top) = show.Corner;
            _field.localScale = new Vector3(show.Zoom, show.Zoom, 1);
            _field.localPosition = (new Vector3(show.ShakeX, -show.ShakeY, 0) / PixelsPerUnit) + At(left, top) - (At(0, 0) * show.Zoom);
            PaintGiant();
            PaintHero();
            PaintPieces(show.Field);
            _under.Paint(_colors, _layout);
            if (_fight.Effects.Painted is { } painted) _between.Order = Mathf.Clamp(painted.Between, EffectFloor, EffectAir);
            _between.Paint(_colors, _layout);
            _over.Paint(_colors, _layout);
        }

        public void Dispose()
        {
            _under.Dispose();
            _between.Dispose();
            _over.Dispose();
            if (_field != null) UnityEngine.Object.Destroy(_field.gameObject);
            foreach (var one in _made) UnityEngine.Object.Destroy(one);
            _made.Clear();
#if !UNITY_EDITOR
            // In the editor they are assets of the project: Game/FramePlayer/README.md.
            foreach (var one in _lent) Resources.UnloadAsset(one);
#endif
            _lent.Clear();
        }

        private void PaintGiant()
        {
            var figure = _fight.Giant;
            var late = _fight.Fight.Clock.Time - figure.Late;
            var place = _fight.Fight.Place(_layout, figure);
            var move = PaintedGiant.MoveOf(figure.Pose, (float)Math.Max(0, late - figure.PoseSince), figure.IsHelpless);
            // He stands at the left and looks to the right, as he is painted.
            float x = place.X + figure.AsideX + move.Forward, y = place.FeetY + figure.AsideY;
            var size = PaintedGiant.Wide / PaintedGiant.PictureWide;
            _giant.transform.localPosition = At(x, y - move.Up);
            _giant.transform.localEulerAngles = new Vector3(0, 0, -move.Lean);
            _giant.transform.localScale = new Vector3(size * move.Wide, size * move.High, 1);
            _giant.color = KitArt.OfASheet((int)(Math.Min(1, move.Light) * 255) * 0x010101, 1);
            _giant.sortingOrder = place.Sorting;
            PaintStruck(_fight.Show.LookOf(1), _fight.Fight.PlaceSeen(_layout, figure));
            for (var i = 0; i < _feet.Length; i++)
            {
                var (right, up, wide) = PaintedGiant.Feet[i];
                _feet[i].transform.localPosition = At(x + (right * PaintedGiant.Wide), y - (up * PaintedGiant.Wide));
                _feet[i].transform.localScale = new Vector3(wide, wide * PaintedGiant.FootFlat, 1) * (PaintedGiant.Wide / PixelsPerUnit);
                _feet[i].color = KitArt.OfASheet(0, PaintedGiant.FootShadow);
            }
        }

        /// <summary>The dark over him, his shape in the color of the rim a few times beside him, and the glow behind: StruckPainter.</summary>
        private void PaintStruck(StruckLook look, FigurePlace place)
        {
            Lay(_dark, look.Dark, StruckShow.DarkShade, Vector3.zero, DarkNear);
            for (var i = 0; i < _rim.Length; i++)
            {
                var (right, up) = StruckShow.RimAt(i);
                Lay(_rim[i], StruckShow.RimOf(look.Rim), look.RimShade, _giant.transform.InverseTransformVector(_field.TransformVector(new Vector3(right, up, 0) / PixelsPerUnit)), RimFar);
            }
            _halo.enabled = look.Halo > 0;
            if (!_halo.enabled) return;
            _halo.transform.localPosition = At(place.X, place.FeetY - (place.Height / 2)) + new Vector3(0, 0, HaloFar);
            var (width, height) = Painter.SizeOf(ImpactPicture.Glow);
            _halo.transform.localScale = new Vector3(place.Width * StruckShow.HaloLarge / PixelsPerUnit, place.Height * StruckShow.HaloLarge / PixelsPerUnit * width / height, 1);
            _halo.color = KitArt.OfASheet(StruckShow.HaloShade, look.Halo);
            _halo.sortingOrder = _giant.sortingOrder;

            void Lay(SpriteRenderer drawn, float alpha, int shade, Vector3 aside, float depth)
            {
                drawn.enabled = alpha > 0;
                if (!drawn.enabled) return;
                drawn.transform.localPosition = new Vector3(aside.x, aside.y, depth);
                drawn.color = KitArt.OfASheet(shade, alpha);
                drawn.sortingOrder = _giant.sortingOrder;
            }
        }

        private void PaintHero()
        {
            var shot = _fight.Bodies.Of(0);
            var picture = shot?.Picture;
            _body.enabled = _shadow.enabled = picture != null;
            for (var i = 0; i < MostGhosts; i++) _ghosts[i].enabled = picture != null && i < shot!.Value.Ghosts;
            if (shot is not { } body || picture == null) return;
            var (sprite, feet) = _drawings[picture];
            var (wide, high, turn) = body.Under(false, _fight.Hero.Body.Frame);
            var order = _fight.Fight.Place(_layout, _fight.Hero).Sorting + body.Order;
            Lay(_body, body.X, body.Y, 0, body.IsFire ? FireGlow : Vector4.zero, 0, 1);
            for (var i = 0; i < MostGhosts; i++)
            {
                if (!_ghosts[i].enabled) continue;
                var (x, y, alpha) = body.Ghost(i + 1, 1);
                Lay(_ghosts[i], x, y, i + 1, GhostGlow, 1, alpha);
            }
            _shadow.transform.localPosition = At(body.X, body.Ground);
            _shadow.transform.localScale = new Vector3(body.ShadowWidth, BodyShot.ShadowHigh, 1) / PixelsPerUnit;
            _shadow.color = KitArt.OfASheet(0xFFFFFF, BodyLight.Shadow(body.ShadowAlpha)); // its picture is black

            void Lay(SpriteRenderer drawn, float x, float y, int behind, Vector4 glow, float adds, float alpha)
            {
                drawn.sprite = sprite;
                drawn.transform.localPosition = At(x, y) + new Vector3(0, 0, behind * .001f);
                drawn.transform.localScale = new Vector3(wide * FieldLayout.ArtPixel, high * FieldLayout.ArtPixel, 1);
                drawn.transform.localEulerAngles = new Vector3(0, 0, turn);
                drawn.color = KitArt.OfASheet(0xFFFFFF, alpha);
                drawn.sortingOrder = order;
                drawn.GetPropertyBlock(_block);
                _block.SetVector(Shape, new Vector4(Mathf.Abs(wide), high, feet.x, feet.y));
                _block.SetFloat(Sway, body.Sway);
                _block.SetVector(Glow, glow);
                _block.SetFloat(Adds, adds);
                drawn.SetPropertyBlock(_block);
            }
        }

        private void PaintPieces(Piece[] pieces)
        {
            for (var i = 0; i < pieces.Length; i++)
            {
                ref var piece = ref pieces[i];
                var drawn = _pieces[i];
                drawn.enabled = piece.Alpha > 0;
                if (!drawn.enabled) continue;
                drawn.sprite = _shapes[(int)piece.Picture];
                drawn.transform.localPosition = At(piece.X, piece.Y);
                drawn.transform.localEulerAngles = new Vector3(0, 0, piece.Turn);
                var (width, height) = Painter.SizeOf(piece.Picture);
                drawn.transform.localScale = new Vector3(piece.Width / PixelsPerUnit, piece.Height / PixelsPerUnit * width / height, 1);
                var color = piece.Shade != 0 ? KitArt.OfASheet(piece.Shade, 1) : _tints[piece.Tint];
                color.a = piece.Alpha;
                drawn.color = color;
            }
        }

        private Vector3 At(float x, float y) => new Vector3(x - (_layout.Width / 2), (_layout.Height / 2) - y, 0) / PixelsPerUnit;

        /// <summary>One flat piece of the place, which goes on as its own mirror image: PlacePainter.</summary>
        private void Ground(PlaceLayer layer)
        {
            var texture = Lent(Place.Dusk.PictureOf(layer));
            var white = KitArt.OfASheet(0xFFFFFF, 1);
            var mesh = Keep(new Mesh());
            Lay(layer, mesh);
            (mesh.colors, mesh.triangles) = (new[] { white, white, white, white }, new[] { 0, 1, 2, 0, 2, 3 });
            _grounds.Add((layer, mesh));
            var holder = new GameObject(texture.name);
            holder.transform.SetParent(_field, false);
            holder.AddComponent<MeshFilter>().sharedMesh = mesh;
            var drawn = holder.AddComponent<MeshRenderer>();
            drawn.sharedMaterial = Keep(new Material(Shader.Find("Sprites/Default")) { mainTexture = texture });
            drawn.shadowCastingMode = ShadowCastingMode.Off;
            drawn.receiveShadows = false;
            drawn.sortingOrder = Farthest + (int)layer;
        }

        private void Lay(PlaceLayer layer, Mesh mesh)
        {
            var (all, one) = (PlaceView.CoverOf(layer, _layout), PlaceView.PictureOf(layer, _layout));
            Vector2 Of(float x, float y) => new Vector2((x - one.X) / one.Width, 1 - ((y - one.Y) / one.Height));
            mesh.vertices = new[] { At(all.X, all.Bottom), At(all.X, all.Y), At(all.Right, all.Y), At(all.Right, all.Bottom) };
            mesh.uv = new[] { Of(all.X, all.Bottom), Of(all.X, all.Y), Of(all.Right, all.Y), Of(all.Right, all.Bottom) };
            mesh.RecalculateBounds();
        }

        /// <summary>The sprites of the sheets and where the soles are in the atlas: MotionPictures.</summary>
        private void Drawings(MotionParts parts, string place)
        {
            var atlases = parts.Atlases.Select(a => Lent(place + a.Name)).ToArray();
            foreach (var one in parts.Drawings)
            {
                var part = one.Value;
                var atlas = atlases[part.Atlas];
                const int border = MotionParts.Border;
                var rect = new Rect(part.X - border, atlas.height - part.Y - part.Height - border, part.Width + (2 * border), part.Height + (2 * border));
                var (feetX, feetY) = part.FeetOf(_fight.Hero.Body);
                var feet = new Vector2(feetX, atlas.height - feetY);
                _drawings.Add(one.Key, (Keep(Sprite.Create(atlas, rect, new Vector2((feet.x - rect.x) / rect.width, (feet.y - rect.y) / rect.height), PixelsPerUnit, 0, SpriteMeshType.FullRect)), feet));
            }
        }

        /// <summary>The one material of all effects, with the painted ones: EffectPainter.</summary>
        private Material Burning(PaintedBook book, byte[] atlas)
        {
            var shapes = Keep(new Texture2D(EffectAtlas.Width, EffectAtlas.Height, TextureFormat.RG16, true, true) { name = "Effects", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear });
            shapes.SetPixelData(atlas, 0);
            shapes.Apply(true, true);
            var lights = Keep(new Texture2D(PaintedBook.LightSteps, PaintedBook.Lights, TextureFormat.RGBA32, false, false) { name = "Effect lights", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear });
            lights.SetPixelData(book.PaintLights(), 0);
            lights.Apply(false, true);
            var material = Keep(new Material(Resources.Load<Shader>("Effects")) { mainTexture = shapes });
            for (var i = 0; i < book.PageSizes.Count; i++) material.SetTexture("_Page" + (i + 1), Lent($"{PaintedBook.Folder}{PaintedBook.FileName}_{i}"));
            material.SetTexture("_Lights", lights);
            return material;
        }

        private Sprite Flat(byte[] bytes, int width, int height, Vector2 pivot, float pixelsPerUnit)
        {
            var texture = Keep(new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear });
            texture.SetPixelData(bytes, 0);
            texture.Apply(false, true);
            return Keep(Sprite.Create(texture, new Rect(0, 0, width, height), pivot, pixelsPerUnit, 0, SpriteMeshType.FullRect));
        }

        private SpriteRenderer Put(string name, Material material, Sprite? sprite, int order)
        {
            var made = new GameObject(name);
            made.transform.SetParent(_field, false);
            var drawn = made.AddComponent<SpriteRenderer>();
            (drawn.sharedMaterial, drawn.sprite, drawn.sortingOrder) = (material, sprite, order);
            return drawn;
        }

        private T Keep<T>(T made) where T : UnityEngine.Object
        {
            _made.Add(made);
            return made;
        }

        private Texture2D Lent(string name)
        {
            var texture = Resources.Load<Texture2D>(name);
            if (texture == null) throw new InvalidOperationException(name + " is not in this build");
            _lent.Add(texture);
            return texture;
        }

        /// <summary>One sheet of effects as one mesh.</summary>
        private sealed class Sheet : IDisposable
        {
            private const MeshUpdateFlags Quick = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontResetBoneBounds | MeshUpdateFlags.DontNotifyMeshUsers;

            private readonly Func<EffectSheet> _sheet; // another one on each new stage
            private readonly bool? _isBetween;
            private readonly EffectCorner[] _corners;
            private readonly Mesh _mesh;
            private readonly MeshRenderer _drawn;

            public Sheet(string name, Transform field, Material material, Func<EffectSheet> sheet, bool? isBetween, int order)
            {
                (_sheet, _isBetween) = (sheet, isBetween);
                _corners = new EffectCorner[sheet().Most * 4];
                _mesh = new Mesh { name = name };
                _mesh.MarkDynamic();
                _mesh.SetVertexBufferParams(_corners.Length,
                    new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4),
                    new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 2));
                var indices = Enumerable.Range(0, sheet().Most).SelectMany(i => new[] { 0, 1, 2, 0, 2, 3 }.Select(c => (ushort)((i * 4) + c))).ToArray();
                _mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt16);
                _mesh.SetIndexBufferData(indices, 0, 0, indices.Length);
                _mesh.subMeshCount = 1;
                _mesh.SetSubMesh(0, new SubMeshDescriptor(0, 0), Quick);
                _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100);
                var made = new GameObject(name);
                made.transform.SetParent(field, false);
                made.AddComponent<MeshFilter>().sharedMesh = _mesh;
                _drawn = made.AddComponent<MeshRenderer>();
                (_drawn.sharedMaterial, _drawn.sortingOrder, _drawn.shadowCastingMode, _drawn.receiveShadows, _drawn.enabled) = (material, order, ShadowCastingMode.Off, false, false);
            }

            public int Order { set => _drawn.sortingOrder = value; }

            public void Paint(float[] colors, FieldLayout layout)
            {
                var sheet = _sheet();
                var count = sheet.Count == 0 ? 0 : sheet.Write(_corners, colors, layout, _isBetween);
                _drawn.enabled = count > 0;
                if (count == 0) return;
                _mesh.SetVertexBufferData(_corners, 0, 0, count * 4, 0, Quick);
                _mesh.SetSubMesh(0, new SubMeshDescriptor(0, count * 6), Quick);
            }

            public void Dispose() => UnityEngine.Object.Destroy(_mesh);
        }
    }
}
