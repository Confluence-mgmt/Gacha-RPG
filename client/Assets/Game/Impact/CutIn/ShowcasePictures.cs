using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using UnityEngine;

namespace Game.Impact
{
    /// <summary>The paintings of the player's own heroes, out of Resources/Showcase/{unit}. Whoever has none, and every step without one, keeps the cut-in that everybody has.</summary>
    internal sealed class ShowcasePictures : IDisposable
    {
        private readonly Dictionary<ShowcaseLayer, Texture2D> _textures = new Dictionary<ShowcaseLayer, Texture2D>();

        /// <param name="say">What is wrong with a file, in words. The fight goes on without that painting.</param>
        public ShowcasePictures(Fight fight, int player, ImpactShow show, Action<string> say)
        {
            foreach (var unit in fight.Figures.Where(f => !f.IsEnemy && f.Unit.Setup.PlayerSlot == player).Select(f => f.Id).Distinct())
                if (Load(unit, say) is { } book) show.Hang(unit, book);
        }

        /// <summary>For a page that shows one hero.</summary>
        public ShowcasePictures() { }

        /// <summary>The paintings of this hero, with their pictures. Null: there are none, or the file is wrong.</summary>
        public ShowcaseBook? Load(string unit, Action<string> say)
        {
            var place = "Showcase/" + unit + "/";
            var text = Resources.Load<TextAsset>(place + "showcase");
            if (text == null) return null;
            try
            {
                var book = ShowcaseBook.Read(text.text, unit);
                foreach (var file in book.Files.ToArray())
                {
                    var texture = Resources.Load<Texture2D>(place + file);
                    if (texture != null) book.Hold(file, layer => _textures[layer] = texture);
                    else
                    {
                        say($"{unit}: {file}.png is missing");
                        book.Without(file);
                    }
                }
                return book;
            }
            catch (FormatException e)
            {
                say(e.Message);
                return null;
            }
        }

        public Texture2D? Of(ShowcaseLayer layer) => _textures.TryGetValue(layer, out var texture) ? texture : null;

        public void Dispose()
        {
#if !UNITY_EDITOR
            // In the editor it is an asset of the project: Game/FramePlayer/README.md.
            foreach (var texture in _textures.Values.Distinct()) Resources.UnloadAsset(texture);
#endif
            _textures.Clear();
        }
    }
}
