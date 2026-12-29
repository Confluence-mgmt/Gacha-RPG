using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TextCore.LowLevel;
using MenuFont = UnityEngine.TextCore.Text.FontAsset;

namespace Game.UiKit
{
    /// <summary>
    /// A look with its pictures and letters, for both UI systems. It lies in a folder Looks/[name] of any Resources folder: look.json,
    /// Pictures, fonts. What a look leaves out comes from the plain one, so another look needs no change to any screen.
    /// </summary>
    public sealed class KitArt : IDisposable
    {
        private readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();
        private readonly List<Texture2D> _sheets = new List<Texture2D>();
        private readonly Dictionary<string, TMP_FontAsset> _fonts = new Dictionary<string, TMP_FontAsset>();
        private readonly Dictionary<string, MenuFont> _menuFonts = new Dictionary<string, MenuFont>();
        private readonly Dictionary<string, Material> _materials = new Dictionary<string, Material>();

        /// <summary>One for each look that some screen wears: pictures, letters and their atlases are made once. See Shared.</summary>
        internal static Shared<KitArt> All { get; private set; } = new Shared<KitArt>(name => new KitArt(name));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget() => All = new Shared<KitArt>(name => new KitArt(name)); // the editor can start again without a new domain

        public KitArt(string look = UiKit.Look.Plain)
        {
            var plain = UiKit.Look.Parse(UiKit.Look.Plain, Tokens(UiKit.Look.Plain));
            Look = look == UiKit.Look.Plain ? plain : UiKit.Look.Parse(look, Tokens(look), plain);
        }

        public Look Look { get; }

        /// <summary>
        /// A color that belongs to a painted move and not to a look: the dark, the flood and the rim that a score sheet and its film say (Impact). Never for a part of a screen, those have names.
        /// </summary>
        /// <param name="rgb">0xRRGGBB, as written in a picture. What stands above it does not count.</param>
        public static Color OfASheet(int rgb, float alpha) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, alpha);

        public Color Color(string token)
        {
            if (token == "") return UnityEngine.Color.white;
            var c = Look.Color(token);
            return new Color(c.R, c.G, c.B, c.A);
        }

        public Sprite Picture(string name)
        {
            if (_sprites.TryGetValue(name, out var sprite)) return sprite;
            var picture = Load<Texture2D>("Pictures/" + name);
            float side = Look.Slice(name), end = Look.SliceDown(name);
            // 100 pixels for a unit of the world, as every canvas counts: one pixel of a picture is one unit of the design.
            sprite = Sprite.Create(picture, new Rect(0, 0, picture.width, picture.height), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(side, end, side, end));
            sprite.name = name;
            return _sprites[name] = sprite;
        }

        /// <summary>
        /// These small pictures lie in one sheet from now on, made on the graphics card: what moves on a canvas and has one picture between them is drawn in one go. Each stays a file of its own, so that
        /// somebody can replace it. Where the card cannot copy, or a file has another format, each is drawn by itself, and nobody sees a difference.
        /// </summary>
        public void Together(IReadOnlyList<string> names)
        {
            if (names.All(_sprites.ContainsKey) || (SystemInfo.copyTextureSupport & CopyTextureSupport.Basic) == 0) return;
            var pictures = names.Select(n => Load<Texture2D>("Pictures/" + n)).ToArray();
            if (pictures.Any(p => p.format != TextureFormat.RGBA32)) return;
            var (places, width, height) = Shelves.Lay(pictures.Select(p => (p.width, p.height)).ToArray());
            var sheet = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "Together", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _sheets.Add(sheet);
            for (var i = 0; i < names.Count; i++)
            {
                var (picture, (x, y)) = (pictures[i], places[i]);
                Graphics.CopyTexture(picture, 0, 0, 0, 0, picture.width, picture.height, sheet, 0, 0, x, y);
                // One pixel less at each side: what lies between the pictures never shines in.
                var sprite = Sprite.Create(sheet, new Rect(x + 1, y + 1, picture.width - 2, picture.height - 2), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
                sprite.name = names[i];
                _sprites[names[i]] = sprite;
#if !UNITY_EDITOR
                Resources.UnloadAsset(picture); // its copy is what is shown. In the editor an asset stays: the import tests go on with it
#endif
            }
        }

        /// <summary>For uGUI, and for the measures of every letter in both systems.</summary>
        public TMP_FontAsset Letters(Role role)
        {
            if (_fonts.TryGetValue(role.FontFile, out var font)) return font;
            font = TMP_FontAsset.CreateFontAsset(Load<Font>(role.FontFile), Lettering.Sampled, Lettering.Padding, GlyphRenderMode.SDFAA, 1024, 1024);
            return _fonts[role.FontFile] = font;
        }

        /// <summary>For UI Toolkit, which has its own kind of font. Wide enough for all letters of the kit in one texture, with the space that MenuLettering needs.</summary>
        public MenuFont MenuLetters(Role role)
        {
            if (_menuFonts.TryGetValue(role.FontFile, out var font)) return font;
            font = MenuFont.CreateFontAsset(Load<Font>(role.FontFile), Lettering.Sampled, MenuLettering.Padding, GlyphRenderMode.SDFAA, 2048, 1024);
            return _menuFonts[role.FontFile] = font;
        }

        public Material LettersMaterial(string roleName)
        {
            if (_materials.TryGetValue(roleName, out var material)) return material;
            var role = Look.Role(roleName);
            material = new Material(Letters(role).material) { name = roleName };
            if (role.Outline != "")
            {
                var look = Lettering.For(role);
                material.EnableKeyword("OUTLINE_ON");
                material.SetFloat(ShaderUtilities.ID_OutlineWidth, look.OutlineWidth);
                material.SetFloat(ShaderUtilities.ID_FaceDilate, look.OutlineWidth);
                material.SetColor(ShaderUtilities.ID_OutlineColor, Color(role.Outline));
                material.EnableKeyword("UNDERLAY_ON");
                material.SetColor(ShaderUtilities.ID_UnderlayColor, Color(role.Outline));
                material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, look.ShadowDown);
                material.SetFloat(ShaderUtilities.ID_UnderlayDilate, look.OutlineWidth);
            }
            return _materials[roleName] = material;
        }

        /// <summary>
        /// Everything about a word in uGUI but its place and its letters. Its object has to be off meanwhile: a TextMeshPro that wakes up
        /// without a font looks for a default one, and there is none.
        /// </summary>
        public void Dress(TextMeshProUGUI text, string roleName, string wordColor = "")
        {
            var role = Look.Role(roleName);
            text.font = Letters(role);
            text.fontSharedMaterial = LettersMaterial(roleName);
            text.fontSize = role.Size;
            if (role.Slant) text.fontStyle = FontStyles.Italic;
            text.color = Color(wordColor == "" ? role.Color : wordColor);
            text.richText = false;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
        }

        /// <summary>
        /// The font has these letters from now on. Not for a line without any: the empty one between two paragraphs, or a number that is not there now. TextMeshPro writes a warning for it, with
        /// the name of the font in brackets, and ours are made while the game runs and have none.
        /// </summary>
        public static void Learn(TMP_FontAsset font, string text)
        {
            if (text != "") font.TryAddCharacters(text);
        }

        /// <summary>How far the pen goes for these words, in units of the design.</summary>
        public float Width(string text, Role role)
        {
            if (text == "") return 0;
            var font = Letters(role);
            Learn(font, text);
            var scale = role.Size / font.faceInfo.pointSize * font.faceInfo.scale;
            return text.Sum(c => font.characterLookupTable.TryGetValue(c, out var letter) ? letter.glyph.metrics.horizontalAdvance : 0) * scale;
        }

        /// <summary>The lines of a piece with words and the place of each.</summary>
        public IReadOnlyList<(string Text, Box Box)> Lines(Piece piece)
        {
            var role = Look.Role(piece);
            if (!piece.Lines) return new[] { (piece.Text, piece.Box) };
            return Wrap.Lines(piece.Text, piece.Box.Width, s => Width(s, role)).Select((line, i) => (line, Wrap.Row(piece.Box, role.Size, i))).ToArray();
        }

        public void Dispose()
        {
            foreach (var s in _sprites.Values) UnityEngine.Object.Destroy(s);
            foreach (var s in _sheets) UnityEngine.Object.Destroy(s);
            foreach (var m in _materials.Values) UnityEngine.Object.Destroy(m);
            foreach (var f in _fonts.Values) Destroy(f, f.material, f.atlasTextures);
            foreach (var f in _menuFonts.Values) Destroy(f, f.material, f.atlasTextures);
        }

        private static void Destroy(UnityEngine.Object font, UnityEngine.Object material, Texture2D[] pictures)
        {
            foreach (var p in pictures) UnityEngine.Object.Destroy(p);
            UnityEngine.Object.Destroy(material);
            UnityEngine.Object.Destroy(font);
        }

        private static string Tokens(string look) =>
            (Resources.Load<TextAsset>("Looks/" + look + "/look") ?? throw new InvalidOperationException("there is no look " + look)).text;

        private T Load<T>(string name) where T : UnityEngine.Object
        {
            var own = Resources.Load<T>("Looks/" + Look.Name + "/" + name);
            if (own != null) return own;
            var plain = Resources.Load<T>("Looks/" + UiKit.Look.Plain + "/" + name);
            if (plain != null) return plain;
            var other = Resources.Load("Looks/" + UiKit.Look.Plain + "/" + name);
            throw new InvalidOperationException("no look has " + name + (other == null ? "" : $" as a {typeof(T).Name}, it is a {other.GetType().Name}"));
        }
    }
}
