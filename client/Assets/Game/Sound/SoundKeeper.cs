using System;
using System.Linq;
using Game.App;
using Game.Comfort;
using UnityEngine;

namespace Game.Audio
{
    /// <summary>
    /// Lives as long as the app: the ear of the game, a few voices for the cues, and the music. It is the only one who silences everything at once, also the
    /// blows of a fight and the portal, because it holds AudioListener.volume.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(1000)] // when all others have said what happened in this picture
    internal sealed class SoundKeeper : MonoBehaviour
    {
        private const int Voices = 8;

        private readonly AudioSource[] _voices = new AudioSource[Voices];
        private readonly MusicPlace[] _places = new MusicPlace[2];
        private SoundBoard _board = null!;
        private MusicMix _music = null!;
        private static readonly int Kinds = Enum.GetValues(typeof(Cue)).Length;
        private readonly ResourceRequest?[] _files = new ResourceRequest?[Kinds * CueFiles.Most];
        private readonly AudioClip[][] _clips = new AudioClip[Kinds][]; // the versions of each
        private readonly VoicePool _pool = new VoicePool(Voices);
        private readonly Versions _versions = new Versions();
        private readonly Limiter _limiter = new Limiter();
        private readonly float[] _loud = new float[Voices];
        private double _now;
        private int _rate;
        private bool _isAsked;
        private bool _isAway;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            var keeper = new GameObject("Sounds", typeof(AudioListener), typeof(SoundKeeper));
            DontDestroyOnLoad(keeper);
        }

        private void Awake()
        {
            Forget();
            _rate = AudioSettings.outputSampleRate;
            _board = new SoundBoard(() => Levels.Effects(GameComfort.Settings), cue => _clips[(int)cue].Length > 0);
            _music = new MusicMix(() => Levels.Music(GameComfort.Settings));
            // Not beside the ear: there Unity would run the limiter for each voice by itself and not for all of them together.
            var voices = new GameObject("Voices");
            voices.transform.SetParent(transform, false);
            for (var i = 0; i < Voices; i++) _voices[i] = NewSource(voices, 80);
            for (var i = 0; i < _places.Length; i++) _places[i] = new MusicPlace(voices);
            Cues.Listener = _board.Say;
            Cues.MusicListener = _music.Want;
            AudioSettings.OnAudioConfigurationChanged += Anew;
            Fill();
        }

        private void OnDestroy()
        {
            AudioSettings.OnAudioConfigurationChanged -= Anew;
            (Cues.Listener, Cues.MusicListener) = (null, null);
            Forget();
        }

        private void OnApplicationPause(bool away)
        {
            _isAway = away;
            Hush();
        }

        private void LateUpdate()
        {
            Hush();
            Look();
            var passed = Time.unscaledDeltaTime * 1000;
            _now += passed;
            if (_board.Take(passed, out var sound)) Play(sound);
            _music.Tick(passed);
            Mix.Now.Tick(passed);
            for (var i = 0; i < Voices; i++) _voices[i].volume = _loud[i] * Mix.Now.Loud(Bus.Menu);
            var room = Mix.Now.Loud(Bus.Music);
            for (var i = 0; i < _places.Length; i++) _places[i].Follow(_music.At(i), _music.Loud(i) * room, _music.UpperLoud(i) * room);
        }

        private void Hush()
        {
            _board.IsMute = _isAway || Phone.Hushes;
            AudioListener.volume = _board.IsMute ? 0 : 1;
        }

        /// <summary>It sits beside the ear of the game and beside no voice, so all that is heard goes through here. On the thread of the sound.</summary>
        private void OnAudioFilterRead(float[] data, int channels) => _limiter.Run(data, channels, _rate);

        private void Play(SoundNow sound)
        {
            var clips = _clips[(int)sound.Cue];
            if (clips.Length == 0) return;
            var clip = clips[_versions.Next((int)sound.Cue, clips.Length, UnityEngine.Random.value)];
            var at = _pool.Take((int)sound.Cue, (int)sound.Cue, _now, clip.length / sound.Pitch * 1000);
            if (at < 0) return;
            if (CueFiles.NeedsRoom(sound.Cue)) Mix.Now.Make(Room.Moment);
            _loud[at] = sound.Loud;
            var voice = _voices[at];
            (voice.clip, voice.pitch, voice.volume) = (clip, sound.Pitch, sound.Loud * Mix.Now.Loud(Bus.Menu));
            voice.Play();
        }

        /// <summary>The files, one by one beside the game.</summary>
        internal void Fill()
        {
            Forget();
            for (var i = 0; i < _files.Length; i++) _files[i] = Resources.LoadAsync<AudioClip>(CueFiles.Of((Cue)(i / CueFiles.Most), i % CueFiles.Most));
            _isAsked = true;
        }

        private void Look()
        {
            if (!_isAsked || !Array.TrueForAll(_files, f => f!.isDone)) return;
            _isAsked = false;
            for (var i = 0; i < Kinds; i++)
                _clips[i] = _files.Skip(i * CueFiles.Most).Take(CueFiles.Most).Select(f => f!.asset as AudioClip).Where(c => c != null).Select(c => c!).ToArray();
        }

        /// <summary>Headphones came or went, and Unity starts its sound anew.</summary>
        private void Anew(bool deviceWasChanged)
        {
            _rate = AudioSettings.outputSampleRate;
            foreach (var place in _places) place.Drop();
            Fill();
        }

        private void Forget()
        {
            for (var i = 0; i < Kinds; i++) _clips[i] = Array.Empty<AudioClip>();
            _pool.Empty();
        }

        /// <param name="priority">0 stays longest when Unity has too few voices.</param>
        private static AudioSource NewSource(GameObject on, int priority)
        {
            var source = on.AddComponent<AudioSource>();
            (source.playOnAwake, source.spatialBlend, source.priority) = (false, 0, priority);
            return source;
        }

        /// <summary>One of the two places of the music: a track, and its upper layer that runs along with it.</summary>
        private sealed class MusicPlace
        {
            private readonly AudioSource _low, _high;
            private Track? _track;
            private ResourceRequest? _lowFile, _highFile;

            public MusicPlace(GameObject on) => (_low, _high) = (NewSource(on, 0), NewSource(on, 0));

            public void Follow(Track? track, float loud, float upperLoud)
            {
                if (track != _track)
                {
                    Drop();
                    _track = track;
                    if (track is { } it)
                    {
                        _lowFile = Resources.LoadAsync<AudioClip>(MusicMix.FileOf(it));
                        _highFile = Resources.LoadAsync<AudioClip>(MusicMix.FileOf(it, true));
                    }
                }
                if (_lowFile is { isDone: true } && _highFile is { isDone: true }) Start(_lowFile.asset as AudioClip, _highFile.asset as AudioClip);
                (_low.volume, _high.volume) = (loud, upperLoud);
            }

            public void Drop()
            {
                foreach (var source in new[] { _low, _high })
                {
                    source.Stop();
#if !UNITY_EDITOR // there the import goes on with it
                    if (source.clip != null) Resources.UnloadAsset(source.clip);
#endif
                    source.clip = null;
                }
                (_track, _lowFile, _highFile) = (null, null, null);
            }

            /// <summary>Both at the very same moment. Without a file nothing plays, and nobody complains.</summary>
            private void Start(AudioClip? low, AudioClip? high)
            {
                (_lowFile, _highFile) = (null, null);
                if (low == null) return;
                var at = AudioSettings.dspTime + .1;
                foreach (var (source, clip) in new[] { (_low, low), (_high, high) })
                {
                    if (clip == null) continue;
                    (source.clip, source.loop) = (clip, MusicMix.GoesRound(_track!.Value));
                    source.PlayScheduled(at);
                }
            }
        }

        private static class Phone
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            private const float EverySeconds = .5f;
            private static AndroidJavaObject? _audio;
            private static float _asked = float.NegativeInfinity;
            private static bool _hushes;

            public static bool Hushes
            {
                get
                {
                    if (Time.unscaledTime - _asked < EverySeconds) return _hushes;
                    _asked = Time.unscaledTime;
                    try
                    {
                        if (_audio == null)
                        {
                            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                            _audio = activity.Call<AndroidJavaObject>("getSystemService", "audio");
                        }
                        _hushes = PhoneSays.Hush(_audio.Call<int>("getRingerMode"), _audio.Call<int>("getMode"));
                    }
                    catch (AndroidJavaException) { _hushes = false; } // the volume keys still work
                    return _hushes;
                }
            }
#else
            public static bool Hushes => false;
#endif
        }
    }
}
