using System;

namespace Game.App
{
    /// <summary>
    /// Is the player signed in? Every feature asks here. Boot says it: after the login, and again when the app comes back to the
    /// front, because much can have changed meanwhile.
    /// </summary>
    public static class SignIn
    {
        private static Func<DateTimeOffset>? _now;

        /// <summary>After Enter and Leave. Whoever listens belongs to a scene and must let go of it when that ends.</summary>
        public static event Action? Changed;

        public static bool IsIn => _now != null;

        public static Guid Player { get; private set; }

        /// <summary>The time of the server. The clock of the phone is never asked for anything that the player can wait for.</summary>
        public static DateTimeOffset Now => _now != null ? _now() : throw new InvalidOperationException("nobody is signed in");

        public static void Enter(Guid player, Func<DateTimeOffset> now)
        {
            Player = player;
            _now = now;
            Changed?.Invoke();
        }

        public static void Leave()
        {
            if (_now == null) return;
            _now = null;
            Player = Guid.Empty;
            Changed?.Invoke();
        }
    }
}
