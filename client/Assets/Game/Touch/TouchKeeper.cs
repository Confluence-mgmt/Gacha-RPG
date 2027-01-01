using Game.App;
using Game.Comfort;
using UnityEngine;

namespace Game.Haptics
{
    /// <summary>Lives as long as the app, hears what <see cref="Feels"/> is told, and hands on what the gate lets through.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(1000)] // when all others have said what happened in this picture
    internal sealed class TouchKeeper : MonoBehaviour
    {
        private readonly FeelGate _gate = new FeelGate(() => GameComfort.Settings.Vibration);
        private IMotor? _motor;

        /// <summary>For the test: another motor. Null: none.</summary>
        internal void Use(IMotor? motor) => _motor = motor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin() => DontDestroyOnLoad(new GameObject("Touch", typeof(TouchKeeper)));

        private void Awake()
        {
            _motor = OfThisPhone();
            Feels.Listener = _gate.Say;
        }

        private void OnDestroy() => Feels.Listener = null;

        private void LateUpdate()
        {
            if (_gate.Take(GameTime.Delta, out var feel)) _motor?.Shake(feel);
        }

        /// <summary>Null: it has none that is good enough, or nobody has written its part yet, as for the iPhone.</summary>
        private static IMotor? OfThisPhone() =>
#if UNITY_ANDROID && !UNITY_EDITOR
            AndroidMotor.Find();
#else
            null;
#endif
    }
}
