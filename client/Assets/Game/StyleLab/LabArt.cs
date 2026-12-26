using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Game.StyleLab
{
    /// <summary>Everything that one direction needs from the disk: pictures, tokens and letters. Made once, given back at the end.</summary>
    internal sealed class LabArt : IDisposable
    {
        private const string Pictures = "StyleLabArt/", Data = "StyleLab/";
        private readonly Dictionary<string, TMP_FontAsset> _fonts = new Dictionary<string, TMP_FontAsset>();
        private readonly Dictionary<string, UnityEngine.TextCore.Text.FontAsset> _menuFonts = new Dictionary<string, UnityEngine.TextCore.Text.FontAsset>();
        private readonly Dictionary<string, Material> _materials = new Dictionary<string, Material>();

        public LabArt(string direction)
        {
            Direction = direction;
            Tokens = StyleTokens.Parse(Text(direction + ".tokens"));
            Roles = ScreenLayout.ParseRoles(Text("roles"));
        }

        public string Direction { get; }
        public StyleTokens Tokens { get; }
        public Dictionary<string, Role> Roles { get; }

        public static ScreenLayout Layout(string screen) => ScreenLayout.Parse(Text(screen + ".layout"), ScreenLayout.ParseNames(NamesText()));

#if UNITY_EDITOR
        /// <summary>The one home of display words (law 7). A build gets a copy from Editor/StyleLabNames.cs.</summary>
        internal static string NamesFile => System.IO.Path.Combine(Application.dataPath, "../../strings/names.en.json");

        private static string NamesText() => System.IO.File.ReadAllText(NamesFile);
#else
        private static string NamesText() => Text("names");
#endif

        public Color Color(string token)
        {
            var c = Tokens.Color(token);
            return new Color(c.R, c.G, c.B, c.A);
        }

        public Texture2D Picture(string name)
        {
            var shared = name == "figure" || name == "ring_of_tap" || name == "shade" || name.StartsWith("fighter", StringComparison.Ordinal);
            var path = Pictures + (shared ? "Shared/" : Direction.ToUpperInvariant() + "/") + (name == "ring_of_tap" ? "ring" : name);
            return Resources.Load<Texture2D>(path) ?? throw new InvalidOperationException("no picture " + path);
        }

        /// <summary>For uGUI, and for the measures of every letter in both systems.</summary>
        public TMP_FontAsset Letters(Role role)
        {
            var file = FontFile(role);
            if (_fonts.TryGetValue(file, out var font)) return font;
            font = TMP_FontAsset.CreateFontAsset(Source(file), Lettering.Sampled, Lettering.Padding, GlyphRenderMode.SDFAA, 1024, 1024);
            return _fonts[file] = font;
        }

        /// <summary>For UI Toolkit, which has its own kind of font.</summary>
        public UnityEngine.TextCore.Text.FontAsset MenuLetters(Role role)
        {
            var file = FontFile(role);
            if (_menuFonts.TryGetValue(file, out var font)) return font;
            font = UnityEngine.TextCore.Text.FontAsset.CreateFontAsset(Source(file), Lettering.Sampled, Lettering.Padding, GlyphRenderMode.SDFAA, 1024, 1024);
            return _menuFonts[file] = font;
        }

        public Material LettersMaterial(Role role)
        {
            var font = Letters(role);
            var key = FontFile(role) + "/" + role.Size + "/" + role.Outline;
            if (_materials.TryGetValue(key, out var material)) return material;
            material = new Material(font.material) { name = key };
            var outline = OutlineLook.Width(role.Outline, Direction);
            var look = Lettering.For(outline, OutlineLook.Shadow(role.Outline, Direction), Tokens.Size(role.Size));
            if (outline > 0)
            {
                material.EnableKeyword("OUTLINE_ON");
                material.SetFloat(ShaderUtilities.ID_OutlineWidth, look.OutlineWidth);
                material.SetFloat(ShaderUtilities.ID_FaceDilate, look.FaceDilate);
                material.SetColor(ShaderUtilities.ID_OutlineColor, Color(OutlineLook.Color(role.Outline)));
            }
            if (look.ShadowDown < 0)
            {
                var hard = Direction == "c";
                material.EnableKeyword("UNDERLAY_ON");
                material.SetColor(ShaderUtilities.ID_UnderlayColor, hard ? Color(OutlineLook.Color(role.Outline)) : new Color(0, 0, 0, .65f));
                material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, look.ShadowDown);
                material.SetFloat(ShaderUtilities.ID_UnderlayDilate, look.FaceDilate);
                material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, hard ? 0 : .3f);
            }
            return _materials[key] = material;
        }

        public void Dispose()
        {
            foreach (var m in _materials.Values) UnityEngine.Object.Destroy(m);
            foreach (var f in _fonts.Values)
            {
                foreach (var t in f.atlasTextures) UnityEngine.Object.Destroy(t);
                UnityEngine.Object.Destroy(f.material);
                UnityEngine.Object.Destroy(f);
            }
            foreach (var f in _menuFonts.Values)
            {
                foreach (var t in f.atlasTextures) UnityEngine.Object.Destroy(t);
                UnityEngine.Object.Destroy(f.material);
                UnityEngine.Object.Destroy(f);
            }
        }

        private static string Text(string name) =>
            (Resources.Load<TextAsset>(Data + name) ?? throw new InvalidOperationException("no file " + Data + name)).text;

        private string FontFile(Role role) => FontFiles.Of(Tokens.Font(role.Font), role.Weight);

        private static Font Source(string file) =>
            Resources.Load<Font>(Pictures + "Fonts/" + file) ?? throw new InvalidOperationException("no font " + file);
    }
}
