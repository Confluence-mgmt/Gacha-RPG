#if GAME_ROBOT
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Game.App;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unity.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Game.Robot
{
    /// <summary>
    /// Lets tools/robot play this app: it hears one order after the other, moves a finger on Unity's own touch screen, and writes down each picture and the sound that belongs to it.
    /// It never calls anything of the game: whatever happens, happens through the same touch as on a phone. Between two orders the game stands still, so whoever plays can think as long as he likes.
    /// Only in the app for Linux, behind GAME_ROBOT: RobotBuildTests. Without "-robot (port)" it does nothing there either.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-1000)]
    internal sealed class RobotRunner : MonoBehaviour
    {
        private const int WatchesEachSecond = 2, ClapPictures = 3;

        /// <summary>After so many real seconds within one order it says that it lives. Only the thread of the game itself can, so whoever plays hears when that one is stuck: FROZEN in player.py.</summary>
        private const double SignOfLife = 5;

        private readonly BlockingCollection<string> _heard = new BlockingCollection<string>();
        private readonly System.Diagnostics.Stopwatch _real = System.Diagnostics.Stopwatch.StartNew();
        private readonly DeadEnd _alarm = new DeadEnd();
        private Stream _line = null!;
        private Touchscreen _glass = null!;
        private float _step;
        private Stream? _pictures, _sounds;
        private Texture2D? _shot;
        private byte[] _bytes = Array.Empty<byte>();
        private long _picture, _samples;
        private double _last, _said;
        private int _fingers, _white;
        private AudioSource _beep = null!;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            if (Word("-robot") is not { } port) return;
            var holder = new GameObject("Robot");
            DontDestroyOnLoad(holder);
            var robot = holder.AddComponent<RobotRunner>();
            robot._step = 1f / int.Parse(Word("-robot-pictures") ?? "30", System.Globalization.CultureInfo.InvariantCulture);
            robot.Open(int.Parse(port, System.Globalization.CultureInfo.InvariantCulture), Array.IndexOf(Environment.GetCommandLineArgs(), "-robot-film") >= 0);
        }

        private static string? Word(string name)
        {
            var words = Environment.GetCommandLineArgs();
            var at = Array.IndexOf(words, name);
            return at >= 0 && at + 1 < words.Length ? words[at + 1] : null;
        }

        /// <summary>We call, and the one who plays waits for it: so nobody else can get in. First the line for orders, then, for a film, one for the pictures and one for the sound.</summary>
        private void Open(int port, bool film)
        {
            GameTime.Step = _step;
            Time.captureDeltaTime = _step; // what counts by Time.deltaTime, and how much sound belongs to a picture
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; // a virtual screen gives no window the focus
            _glass = InputSystem.AddDevice<Touchscreen>("Robot");
            _beep = gameObject.AddComponent<AudioSource>();
            (_beep.ignoreListenerPause, _beep.ignoreListenerVolume, _beep.bypassEffects) = (true, true, true);
            var rate = AudioSettings.outputSampleRate;
            _beep.clip = AudioClip.Create("Clap", rate / 10, 1, rate, false);
            var wave = new float[rate / 10];
            for (var i = 0; i < wave.Length; i++) wave[i] = .8f * Mathf.Sin(2 * Mathf.PI * 1000 * i / rate);
            _beep.clip.SetData(wave, 0);
            Stream Call()
            {
                var client = new TcpClient();
                client.Connect(IPAddress.Loopback, port);
                return client.GetStream();
            }
            _line = Call();
            if (film)
            {
                if (!AudioRenderer.Start()) Debug.LogError("robot: Unity gives no sound");
                (_pictures, _sounds) = (Call(), Call());
            }
            new Thread(Hear) { IsBackground = true, Name = "robot hears" }.Start();
        }

        private void Hear()
        {
            try
            {
                using var reader = new StreamReader(_line, new UTF8Encoding(false), false, 1024, true);
                while (reader.ReadLine() is { } line) _heard.Add(line);
            }
            catch (IOException) { }
            _heard.Add("end"); // nobody is there any more
        }

        private void Say(JObject answer)
        {
            _said = _real.Elapsed.TotalSeconds;
            var bytes = Encoding.UTF8.GetBytes(answer.ToString(Formatting.None) + "\n");
            try { _line.Write(bytes, 0, bytes.Length); }
            catch (IOException) { }
        }

        private IEnumerator Start()
        {
            var end = new WaitForEndOfFrame();
            yield return end;
            Say(new JObject
            {
                ["width"] = Screen.width,
                ["height"] = Screen.height,
                ["pictures"] = 1 / _step,
                ["rate"] = AudioSettings.outputSampleRate,
                ["channels"] = Channels,
                ["device"] = SystemInfo.graphicsDeviceName,
                ["unity"] = Application.unityVersion,
            });
            while (true)
            {
                Order order;
                var line = _heard.Take(); // the game stands still until somebody says something
                try { order = Order.Read(line, Screen.width, Screen.height); }
                catch (FormatException e)
                {
                    Say(new JObject { ["refused"] = e.Message });
                    continue;
                }
                if (order.Kind == OrderKind.End) break;
                if (order.Kind == OrderKind.Look)
                {
                    JObject answer;
                    try
                    {
                        answer = Now(RobotEyes.Look());
                        if (order.File != "") Shoot(order.File);
                    }
                    catch (Exception e)
                    {
                        // Our own fault, and it must not look as if the game stood still.
                        Debug.LogError("robot: could not look: " + e);
                        answer = new JObject { ["refused"] = "the robot itself could not look: " + e.Message };
                    }
                    Say(answer);
                    continue;
                }
                var fingers = order.Fingers(_step);
                var first = _fingers + 1;
                _fingers += fingers.Count;
                if (order.Kind == OrderKind.Clap)
                {
                    _white = ClapPictures;
                    _beep.Play();
                }
                for (var i = 0; i < order.Lasts(_step); i++)
                {
                    for (var f = 0; f < fingers.Count; f++)
                        if (i >= fingers[f].From && i - fingers[f].From < fingers[f].Way.Count) Move(first + f, fingers[f].Way[i - fingers[f].From]);
                    yield return end;
                    Done();
                }
                Say(Now(new JObject()));
            }
            _pictures?.Dispose();
            _sounds?.Dispose();
            if (_pictures != null) AudioRenderer.Stop();
            Application.Quit();
        }

        private JObject Now(JObject answer)
        {
            answer["picture"] = _picture;
            answer["ms"] = Math.Round(_picture * (double)_step * 1000);
            answer["page"] = RobotEyes.Page();
            answer["deadEnd"] = _alarm.Page;
            answer["realMs"] = _real.ElapsedMilliseconds;
            return answer;
        }

        /// <summary>To the next picture, through the queue that a real touch screen fills too.</summary>
        private void Move(int finger, (FingerStep Step, float X, float Y) now) => InputSystem.QueueStateEvent(_glass, new TouchState
        {
            touchId = finger,
            phase = now.Step switch
            {
                FingerStep.Down => UnityEngine.InputSystem.TouchPhase.Began,
                FingerStep.Moves => UnityEngine.InputSystem.TouchPhase.Moved,
                FingerStep.Rests => UnityEngine.InputSystem.TouchPhase.Stationary,
                _ => UnityEngine.InputSystem.TouchPhase.Ended,
            },
            position = new Vector2(now.X, Screen.height - now.Y),
            pressure = 1,
        });

        /// <summary>A picture is done: it goes into the film with its sound, and time has passed.</summary>
        private void Done()
        {
            Film();
            _picture++;
            GameTime.Passed();
            if (_white > 0) _white--;
            if (_picture % Math.Max(1, (int)(1 / _step / WatchesEachSecond)) == 0) _alarm.Pass(1f / WatchesEachSecond, RobotEyes.Page(), RobotEyes.Ways(), RobotEyes.Moves());
            // Never quicker than life: the server and its answers take real time.
            var rest = _last + _step - _real.Elapsed.TotalSeconds;
            if (rest > 0) Thread.Sleep((int)(rest * 1000));
            _last = _real.Elapsed.TotalSeconds;
            if (_last - _said >= SignOfLife) Say(new JObject { ["alive"] = _picture });
        }

        private static int Channels => AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;

        private void Film()
        {
            if (_pictures == null) return;
            // Each time, also when it is nothing: "otherwise the capture stops producing samples" (AudioRenderer.Render).
            var count = AudioRenderer.GetSampleCountForCaptureFrame();
            using (var sound = new NativeArray<float>(count * Channels, Allocator.Temp))
            {
                if (!AudioRenderer.Render(sound)) Debug.LogError("robot: no sound for picture " + _picture);
                Write(_sounds!, sound.Reinterpret<byte>(sizeof(float)));
            }
            _samples += count;
            Write(_pictures, Read().GetRawTextureData<byte>());
        }

        private Texture2D Read()
        {
            if (_shot == null) _shot = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            _shot.ReadPixels(new Rect(0, 0, _shot.width, _shot.height), 0, 0, false);
            return _shot;
        }

        private void Write(Stream to, NativeArray<byte> bytes)
        {
            if (_bytes.Length < bytes.Length) _bytes = new byte[bytes.Length];
            NativeArray<byte>.Copy(bytes, _bytes, bytes.Length);
            to.Write(_bytes, 0, bytes.Length);
        }

        private void Shoot(string file) => File.WriteAllBytes(file, Read().EncodeToPNG());

        /// <summary>The white of the clap, drawn by Unity over all the rest like a real picture.</summary>
        private void OnGUI()
        {
            if (_white > 0 && Event.current.type == EventType.Repaint) GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        }
    }
}
#endif
