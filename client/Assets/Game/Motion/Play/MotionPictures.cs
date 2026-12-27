using System;
using System.Collections.Generic;
using Game.BattleView;
using UnityEngine;

namespace Game.Motion
{
    /// <summary>The drawings of one hero as sprites, and his sheets, out of Resources/Motion/{unit}.</summary>
    internal sealed class MotionPictures
    {
        private readonly Dictionary<string, (Sprite Sprite, Vector2 Feet)> _sprites = new Dictionary<string, (Sprite, Vector2)>(StringComparer.Ordinal);
        private readonly Texture2D[] _atlases;

        private MotionPictures(MotionSheets sheets, MotionParts parts, Texture2D[] atlases, Body body)
        {
            Sheets = sheets;
            _atlases = atlases;
            foreach (var one in parts.Drawings)
            {
                var part = one.Value;
                var atlas = atlases[part.Atlas];
                // The clear border comes along: hair that hangs behind goes a little beyond its drawing. Textures begin at the bottom.
                const int border = MotionParts.Border;
                var rect = new Rect(part.X - border, atlas.height - part.Y - part.Height - border, part.Width + (2 * border), part.Height + (2 * border));
                var feet = new Vector2(part.X + body.FeetX - part.OffsetX, atlas.height - (part.Y + body.FeetY - part.OffsetY));
                var pivot = new Vector2((feet.x - rect.x) / rect.width, (feet.y - rect.y) / rect.height);
                _sprites.Add(one.Key, (Sprite.Create(atlas, rect, pivot, 100, 0, SpriteMeshType.FullRect), feet));
            }
        }

        public MotionSheets Sheets { get; }

        /// <summary>Null: this unit has none.</summary>
        public static MotionPictures? Load(string unit, in Body body)
        {
            var place = "Motion/" + unit + "/";
            var sheet = Resources.Load<TextAsset>(place + "motion");
            if (sheet == null) return null;
            var sheets = MotionSheets.Read(sheet.text, unit);
            var list = Resources.Load<TextAsset>(place + "motion_parts");
            if (list == null) throw new FormatException($"{unit}: {MotionParts.FileName} is missing");
            var parts = MotionParts.Read(list.text, sheets, unit);
            var atlases = new Texture2D[parts.Atlases.Count];
            for (var i = 0; i < atlases.Length; i++)
            {
                var (name, width, height) = parts.Atlases[i];
                var atlas = Resources.Load<Texture2D>(place + name);
                if (atlas == null) throw new FormatException($"{unit}: {name}.png is missing");
                if ((atlas.width, atlas.height) != (width, height)) throw new FormatException($"{unit}: {name}.png is {atlas.width} x {atlas.height}, {MotionParts.FileName} says {width} x {height}");
                atlases[i] = atlas;
            }
            return new MotionPictures(sheets, parts, atlases, body);
        }

        /// <summary>The sprite, and where its soles are in the atlas.</summary>
        public (Sprite Sprite, Vector2 Feet) Of(string picture) => _sprites[picture];

        public void Free()
        {
            foreach (var one in _sprites.Values) UnityEngine.Object.Destroy(one.Sprite);
            _sprites.Clear();
#if !UNITY_EDITOR
            // In the editor it is an asset of the project: Game/FramePlayer/README.md.
            foreach (var atlas in _atlases) Resources.UnloadAsset(atlas);
#endif
        }
    }
}
