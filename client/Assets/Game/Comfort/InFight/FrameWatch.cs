#if UNITY_EDITOR || GAME_TEST_BUILD
using System;
using Game.BattleView;
using Unity.Profiling;
using UnityEngine;

namespace Game.Comfort.InFight
{
    /// <summary>
    /// Feeds the <see cref="FrameMeter"/> with each frame of a fight and writes its line when the fight is over or left: in the log of the phone, "adb logcat -s Unity".
    ///
    /// The times come from the recorders, which also work in a build that is none for developers, and only while somebody listens:
    /// https://docs.unity3d.com/6000.3/Documentation/ScriptReference/FrameTimingManager.html
    /// </summary>
    [DisallowMultipleComponent]
    internal sealed class FrameWatch : MonoBehaviour
    {
        private const double Million = 1_000_000; // they count in nanoseconds

        private readonly FrameMeter _meter = new FrameMeter();
        private ProfilerRecorder _main, _render, _graphics;
        private BattleScreen? _screen;

        /// <summary>The editor has it off: a fight there says nothing about a phone. A test turns it on.</summary>
        public static bool IsOn { get; set; }

        /// <summary>For the test.</summary>
        internal static Action<string> Write { get; set; } = Log;

        public void Begin(BattleScreen screen) => _screen = screen;

        private void OnEnable()
        {
            _main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "CPU Main Thread Frame Time");
            _render = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "CPU Render Thread Frame Time");
            _graphics = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "GPU Frame Time");
        }

        private void OnDisable()
        {
            Tell();
            _main.Dispose();
            _render.Dispose();
            _graphics.Dispose();
        }

        private void Update()
        {
            if (_screen == null || !(_screen.Fight is { } fight)) return;
            if (fight.IsOver)
            {
                Tell();
                return;
            }
            if ((fight.Clock.Holds & (Hold.Player | Hold.Reading)) != 0) return; // it stands still, which is no work of a fight
            // The two threads of the processor work beside each other, so the longer one counts.
            _meter.Add(Time.unscaledDeltaTime * 1000, Math.Max(Of(_main), Of(_render)), Of(_graphics));
        }

        private static double Of(in ProfilerRecorder one) => one.Valid ? one.LastValue / Million : 0;

        private void Tell()
        {
            var about = $"{_screen?.Order?.Stage ?? FightOrder.TestStage}, {SystemInfo.deviceModel}, {SystemInfo.graphicsDeviceType}, {Screen.width} x {Screen.height}, sound {AudioSettings.GetConfiguration().dspBufferSize}";
            if (_meter.Line(about) is { } line) Write(line);
        }

        private static void Log(string line) => Debug.Log(line);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
#if GAME_TEST_BUILD
            IsOn = true;
#else
            IsOn = false;
#endif
            Write = Log;
        }
    }
}
#endif
