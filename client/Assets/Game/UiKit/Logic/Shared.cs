using System;
using System.Collections.Generic;

namespace Game.UiKit
{
    /// <summary>One thing for each name, as long as somebody uses it. The last one who gives it back ends it.</summary>
    public sealed class Shared<T> where T : class, IDisposable
    {
        private readonly Func<string, T> _make;
        private readonly Dictionary<string, (T Thing, int Users)> _all = new Dictionary<string, (T, int)>(StringComparer.Ordinal);

        public Shared(Func<string, T> make) => _make = make;

        public T Rent(string name)
        {
            var (thing, users) = _all.TryGetValue(name, out var there) ? there : (_make(name), 0);
            _all[name] = (thing, users + 1);
            return thing;
        }

        public void Return(string name)
        {
            var (thing, users) = _all[name];
            if (users > 1)
            {
                _all[name] = (thing, users - 1);
                return;
            }
            _all.Remove(name);
            thing.Dispose();
        }
    }
}
