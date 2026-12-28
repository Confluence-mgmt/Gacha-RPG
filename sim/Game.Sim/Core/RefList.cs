using System;

namespace Game.Sim
{
    /// <summary>
    /// A list of structs that can be changed in place (<c>list[i].Ticks = 3</c>), keeps its order when something is
    /// removed, and stops allocating once it has grown.
    /// </summary>
    public sealed class RefList<T> where T : struct
    {
        private T[] _items;

        public RefList(int capacity = 4) { _items = new T[Math.Max(1, capacity)]; }

        public int Count { get; private set; }

        public ref T this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return ref _items[index];
            }
        }

        /// <summary>For a loop from 0 to <see cref="Count"/> that adds and removes nothing. What stands behind Count means nothing.</summary>
        internal T[] Items => _items;

        public void Add(in T item)
        {
            T copy = item;
            if (Count == _items.Length) Array.Resize(ref _items, Count * 2);
            _items[Count++] = copy;
        }

        public void RemoveAt(int index)
        {
            if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
            Count--;
            Array.Copy(_items, index + 1, _items, index, Count - index);
            _items[Count] = default;
        }

        public void Clear()
        {
            Array.Clear(_items, 0, Count);
            Count = 0;
        }
    }

    public static class RefListHash
    {
        public static void AddAll<T>(ref this StateHasher hash, RefList<T> list) where T : struct, IHashed
        {
            int count = list.Count;
            hash.Add(count);
            T[] items = list.Items;
            for (int i = 0; i < count; i++) items[i].AddTo(ref hash);
        }
    }
}
