using System;
using Game.BattleView;
using UnityEngine;

namespace Game.Motion
{
    /// <summary>The seven drawings of one enemy as sprites, out of Resources/Motion/{enemy}.</summary>
    internal sealed class EnemyPictures
    {
        private readonly Sprite[] _sprites;
        private readonly Texture2D[] _atlases;

        private EnemyPictures(EnemyParts parts, Texture2D[] atlases)
        {
            Parts = parts;
            _atlases = atlases;
            _sprites = new Sprite[EnemyParts.Count];
            for (var i = 0; i < _sprites.Length; i++)
            {
                var part = parts.Of((EnemyDrawing)i);
                var atlas = atlases[part.Atlas];
                var (x, y) = part.Pivot(parts.Soles);
                // Textures begin at the bottom.
                _sprites[i] = Sprite.Create(atlas, new Rect(part.X, atlas.height - part.Y - part.Height, part.Width, part.Height), new Vector2(x, y), 100, 0, SpriteMeshType.FullRect);
            }
        }

        public EnemyParts Parts { get; }

        public Sprite Of(EnemyDrawing drawing) => _sprites[(int)drawing];

        /// <summary>Null: this enemy has none.</summary>
        public static EnemyPictures? Load(string enemy)
        {
            foreach (var place in EnemyParts.FoldersOf(enemy))
            {
                var list = Resources.Load<TextAsset>(place + "enemy_parts");
                if (list == null) continue;
                var parts = EnemyParts.Read(list.text, place);
                var atlases = new Texture2D[parts.Atlases.Count];
                for (var i = 0; i < atlases.Length; i++)
                {
                    var (name, width, height) = parts.Atlases[i];
                    var atlas = Resources.Load<Texture2D>(place + name);
                    if (atlas == null) throw new FormatException($"{place}{name}.png is missing");
                    if ((atlas.width, atlas.height) != (width, height)) throw new FormatException($"{place}{name}.png is {atlas.width} x {atlas.height}, {EnemyParts.FileName} says {width} x {height}");
                    atlases[i] = atlas;
                }
                return new EnemyPictures(parts, atlases);
            }
            return null;
        }

        public void Free()
        {
            foreach (var one in _sprites) UnityEngine.Object.Destroy(one);
#if !UNITY_EDITOR
            // In the editor it is an asset of the project: Game/FramePlayer/README.md.
            foreach (var atlas in _atlases) Resources.UnloadAsset(atlas);
#endif
        }
    }
}
