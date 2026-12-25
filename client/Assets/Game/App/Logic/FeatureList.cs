using System;
using System.Collections.Generic;

namespace Game.App
{
    /// <summary>What every feature says about itself.</summary>
    public interface IFeatureInfo
    {
        /// <summary>The name of its folder, such as "Comfort".</summary>
        string Id { get; }

        /// <summary>Who is built first. Lower goes first, the same number goes by Id. Start with 0.</summary>
        int Order { get; }
    }

    /// <summary>
    /// The features that made themselves known. In what sequence they did so never matters: Unity does not promise one.
    /// </summary>
    public sealed class FeatureList<T> where T : class, IFeatureInfo
    {
        private readonly List<T> _items = new List<T>();

        public IReadOnlyList<T> All => _items;

        /// <summary>The same feature a second time takes the place of the first: the editor can start the game twice.</summary>
        public void Add(T feature)
        {
            if (feature == null) throw new ArgumentNullException(nameof(feature));
            if (string.IsNullOrWhiteSpace(feature.Id)) throw new ArgumentException($"{feature.GetType()} has no Id");
            var known = _items.FindIndex(f => f.Id == feature.Id);
            if (known >= 0)
            {
                if (_items[known].GetType() != feature.GetType())
                    throw new ArgumentException($"Two features are called '{feature.Id}': {_items[known].GetType()} and {feature.GetType()}");
                _items.RemoveAt(known);
            }
            _items.Add(feature);
            _items.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.CompareOrdinal(a.Id, b.Id));
        }
    }
}
