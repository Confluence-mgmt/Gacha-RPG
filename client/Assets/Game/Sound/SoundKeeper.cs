using System;
using System.Threading.Tasks;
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
        private readonly ResourceRequest?[] _files = new ResourceRequest?[Kinds];
        private readonly AudioClip?[] _clips = new AudioClip?[Kinds], _made = new AudioClip?[Kinds];
        private Task<float[]?[]>? _making;
        private bool _isAsked;
        private bool _isAway;
        private int _next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            var keeper = new GameObject("Sounds", typeof(AudioListener), typeof(SoundKeeper));
            DontDestroyOnLoad(keeper);
        }

        private void Awake()
        {
            _board = new SoundBoard(() => Levels.Effects(GameComfort.Settings), cue => _clips[(int)cue] != null);
            _music = new MusicMix(() => Levels.Music(GameComfort.Settings));
            for (var i = 0; i < Voices; i++) _voices[i] = NewSource(gameObject);
            for (var i = 0; i < _places.Length; i++) _places[i] = new MusicPlace(gameObject);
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
            if (_board.Take(passed, out var sound) && _clips[(int)sound.Cue] is { } clip) Play(clip, sound);
            _music.Tick(passed);
            for (var i = 0; i < _places.Length; i++) _places[i].Follow(_music.At(i), _music.Loud(i), _music.UpperLoud(i));
        }

        private void Hush()
        {
            _board.IsMute = _isAway || Phone.Hushes;
            AudioListener.volume = _board.IsMute ? 0 : 1;
        }

        private void Play(AudioClip clip, SoundNow sound)
        {
            var voice = _voices[_next];
            _next = (_next + 1) % Voices;
            (voice.clip, voice.pitch, voice.volume) = (clip, sound.Pitch, sound.Loud);
            voice.Play();
        }

        /// <summary>First the files, one by one beside the game, then the stand-ins for what has none, if they are on.</summary>
        internal void Fill()
        {
            Forget();
            for (var i = 0; i < _files.Length; i++) _files[i] = Resources.LoadAsync<AudioClip>(CueFiles.Of((Cue)i));
            _isAsked = true;
        }

        private void Look()
        {
            if (_isAsked && Array.TrueForAll(_files, f => f!.isDone))
            {
                _isAsked = false;
                for (var i = 0; i < _files.Length; i++) _clips[i] = _files[i]!.asset as AudioClip;
                if (!CueFiles.StandInsAreOn) return;
                var hasFile = Array.ConvertAll(_clips, c => c != null);
                _making = Task.Run(() => CueFiles.StandIns(hasFile, true));
            }
            if (!(_making is { IsCompleted: true } made)) return;
            _making = null;
            if (made.IsFaulted)
            {
                Debug.LogException(made.Exception!, this); // the game goes on without them
                return;
            }
            for (var i = 0; i < _clips.Length; i++)
            {
                if (!(made.Result[i] is { } wave)) continue;
                var clip = _clips[i] = _made[i] = AudioClip.Create("Cue " + (Cue)i, wave.Length, 1, CueSounds.Rate, false);
                clip.SetData(wave, 0);
            }
        }

        /// <summary>Headphones came or went, and Unity starts its sound anew. Its manual does not promise that clips made by code live through that, so all are filled again.</summary>
        private void Anew(bool deviceWasChanged)
        {
            foreach (var place in _places) place.Drop();
            Fill();
        }

        /// <summary>What we made goes. A file stays Unity's.</summary>
        private void Forget()
        {
            foreach (var clip in _made)
                if (clip != null) Destroy(clip);
            Array.Clear(_made, 0, _made.Length);
            Array.Clear(_clips, 0, _clips.Length);
            _making = null;
        }

        private static AudioSource NewSource(GameObject on)
        {
            var source = on.AddComponent<AudioSource>();
            (source.playOnAwake, source.spatialBlend) = (false, 0);
            return source;
        }

        /// <summary>One of the two places of the music: a track, and its upper layer that runs along with it.</summary>
        private sealed class MusicPlace
        {
            private readonly AudioSource _low, _high;
            private Track? _track;
            private ResourceRequest? _lowFile, _highFile;

            public MusicPlace(GameObject on) => (_low, _high) = (NewSource(on), NewSource(on));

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
