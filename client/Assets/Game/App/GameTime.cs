using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Game.App
{
    /// <summary>
    /// The one clock of everything that moves. On a phone it is Unity's, as it always was. The robot that films the real app (tools/robot) draws with the processor, so its pictures
    /// come slowly: there each picture is the same step of time, or the film would depend on the machine. Unity's own captureDeltaTime does not do that for us:
    /// "captureDeltaTime does not have any affect on Time.unscaledTime" (Scripting API of 6000.3), and that is the time the whole game lives by.
    /// ClockTests: nobody else asks Unity for it.
    /// </summary>
    public static class GameTime
    {
#if GAME_ROBOT
        private static double _passed;

        /// <summary>Seconds for each picture. Null: as on a phone.</summary>
        public static float? Step { get; set; }

        public static float Delta => Step ?? Time.unscaledDeltaTime;

        /// <summary>One more picture is done. Only the robot calls it.</summary>
        public static void Passed() => _passed += Delta;

        public static async Task Wait(float seconds)
        {
            if (Step == null) await Task.Delay(TimeSpan.FromSeconds(seconds));
            else for (var end = _passed + seconds; _passed < end;) await Task.Yield();
        }
#else
        /// <summary>Seconds since the last picture, whatever Time.timeScale says.</summary>
        public static float Delta => Time.unscaledDeltaTime;

        /// <summary>From the main thread, and back to it.</summary>
        public static Task Wait(float seconds) => Task.Delay(TimeSpan.FromSeconds(seconds));
#endif
    }
}
