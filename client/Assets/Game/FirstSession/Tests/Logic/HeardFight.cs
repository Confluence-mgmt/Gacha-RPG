using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.App;
using Game.Audio;
using Game.Audio.Tests;
using Game.BattleOverlay;
using Game.Impact;
using Game.Menu.Tests;

namespace Game.FirstSession.Tests
{
    /// <summary>
    /// The first fight of a new player from its first picture to its end, and everything that is heard of it, mixed as Speaker and SoundKeeper do it in Unity: the same desks, voices, rooms
    /// and the same limiter, only the samples are added up here. The player does what the lessons say, three seconds after they say it. Made once for all tests.
    /// </summary>
    public sealed class HeardFight
    {
        private const float Picture = 1f / 60;
        private const int Samples = Wave.Rate / 60;
        private static readonly Lazy<HeardFight> Once = new Lazy<HeardFight>(() => new HeardFight());

        private readonly List<float> _left = new List<float>(), _right = new List<float>();
        private readonly Voice[] _blows = new Voice[BlowDesk.Voices], _cues = new Voice[8], _music = new Voice[2];
        private readonly Voice _rise = new Voice();
        private readonly Mix _mix = new Mix();

        public static HeardFight Now => Once.Value;

        public float[] Left { get; }
        public float[] Right { get; }

        /// <summary>Each blow that got a voice.</summary>
        public List<(double At, SoundAsk Ask)> Blows { get; } = new List<(double, SoundAsk)>();

        /// <summary>Each cue, and which version of it.</summary>
        public List<(double At, Cue Cue, int Version)> Menu { get; } = new List<(double, Cue, int)>();

        /// <summary>When the field began to jump, which is the picture of a contact, and when it stood still again.</summary>
        public List<(double From, double To)> Shakes { get; } = new List<(double, double)>();

        /// <summary>In each picture: how loud what swells is, and whether it is the hush before a heavy blow.</summary>
        public List<(double At, float Loud, bool IsHush)> Rises { get; } = new List<(double, float, bool)>();

        /// <summary>How far down the ordinary blows were at each picture, 0 to 1.</summary>
        public List<(double At, float Loud)> RoomForBlows { get; } = new List<(double, float)>();

        public double Seconds { get; private set; }
        public bool IsWon { get; }
        public float MostTurnedDown { get; private set; } = 1;

        private HeardFight()
        {
            var desk = new OpeningDesk();
            var config = PaperMenu.Config;
            var show = new ImpactShow(desk.Fight, config.Impact!, config.Combat.CutIn, new SeenCutIns(null, _ => { }), 0);
            show.Fit(desk.Field);
            desk.Overlay.Hands.Called += (column, level, isSoon) => show.Swipe(desk.Overlay.Hands.UnitOf(column), level, isSoon); // as ImpactScreen does it
            desk.Overlay.Hands.Dropped += column => show.Drop(desk.Overlay.Hands.UnitOf(column));
            for (var i = 0; i < _blows.Length; i++) _blows[i] = new Voice();
            for (var i = 0; i < _cues.Length; i++) _cues[i] = new Voice();
            for (var i = 0; i < _music.Length; i++) _music[i] = new Voice();

            var blows = new BlowDesk(_mix, (family, version) => Meter.Blow(BlowSounds.FileOf(family, version)).Seconds);
            var board = new SoundBoard(() => 1, cue => Meter.Of(cue).Length > 0);
            var track = new MusicMix(() => 1);
            var (pool, versions, dice) = (new VoicePool(_cues.Length), new Versions(), new Random(1));
            var before = (Cues.Listener, Cues.MusicListener);
            (Cues.Listener, Cues.MusicListener) = (board.Say, track.Want);
            try
            {
                new FightCues(desk.Fight, new FightWords(PaperMenu.Words, config), null).Begin(desk.Overlay.Hands, desk.Overlay.Balls);
                double waits = 0;
                var (rests, shook) = (3.0, false);
                while (Seconds < 300 && rests > 0)
                {
                    if (desk.Fight.IsOver) rests -= Picture;
                    if (desk.Lessons.Waits && (waits += Picture) > 3)
                    {
                        waits = 0;
                        if (desk.Lessons.Now == Lesson.Arts) desk.Overlay.Hands.Flicked(desk.Lessons.Column);
                        else desk.Tap(desk.Lessons.Column);
                    }
                    desk.Pass(Picture);
                    show.Draw(Picture);

                    // As Speaker.Play.
                    blows.Begin(show, Picture, 1);
                    if (blows.StopsAll) foreach (var voice in _blows) voice.Stop();
                    while (blows.Take(show, out var ask, out var at))
                    {
                        Blows.Add((Seconds, ask));
                        _blows[at].Begin(Meter.Blow(BlowSounds.FileOf(ask.Family, ask.Version)), ask.Pitch, ask.Side, blows.Loud(at));
                    }
                    for (var i = 0; i < _blows.Length; i++) _blows[i].Loud = blows.Loud(i);
                    _rise.Loud = blows.LoudOfTheRise(show);
                    if (show.Rise.Family != null && _rise.Loud > 0) _rise.GoOn(Meter.Blow(BlowSounds.FileOf(show.Rise.Family, 0)), show.Rise.Pitch);
                    Rises.Add((Seconds, _rise.Loud, show.Rise.IsHush));
                    var shakes = show.ShakeX != 0 || show.ShakeY != 0;
                    if (shakes) Shakes.Add((shook ? Shakes[Shakes.Count - 1].From : Seconds, Seconds));
                    if (shakes && shook) Shakes.RemoveAt(Shakes.Count - 2);
                    shook = shakes;

                    // As SoundKeeper.LateUpdate.
                    if (board.Take(Picture * 1000, out var sound))
                    {
                        var files = Meter.Of(sound.Cue);
                        var version = versions.Next((int)sound.Cue, files.Length, (float)dice.NextDouble());
                        var voice = pool.Take((int)sound.Cue, (int)sound.Cue, Seconds * 1000, files[version].Seconds / sound.Pitch * 1000);
                        if (voice >= 0)
                        {
                            if (CueFiles.NeedsRoom(sound.Cue)) _mix.Make(Room.Moment);
                            Menu.Add((Seconds, sound.Cue, version));
                            _cues[voice].Begin(files[version], sound.Pitch, 0, sound.Loud * _mix.Loud(Bus.Menu));
                            _cues[voice].Own = sound.Loud;
                        }
                    }
                    track.Tick(Picture * 1000);
                    _mix.Tick(Picture * 1000);
                    foreach (var voice in _cues) voice.Loud = voice.Own * _mix.Loud(Bus.Menu);
                    for (var i = 0; i < _music.Length; i++)
                    {
                        if (track.At(i) is { } it && Music(it) is { } wave) _music[i].GoOn(wave, 1);
                        _music[i].Loud = track.Loud(i) * _mix.Loud(Bus.Music);
                    }
                    RoomForBlows.Add((Seconds, _mix.Loud(Bus.Blows)));
                    Add();
                    Seconds += Picture;
                }
                IsWon = desk.Fight.IsOver && desk.Fight.State.Outcome == Game.Sim.BattleOutcome.Victory;
            }
            finally { (Cues.Listener, Cues.MusicListener) = before; }

            var both = new float[_left.Count * 2];
            for (var i = 0; i < _left.Count; i++) (both[2 * i], both[(2 * i) + 1]) = (_left[i], _right[i]);
            new Limiter().Run(both, 2, Wave.Rate);
            (Left, Right) = (both.Where((_, i) => i % 2 == 0).ToArray(), both.Where((_, i) => i % 2 == 1).ToArray());
            for (var i = 0; i < _left.Count; i++) if (Math.Abs(_left[i]) > .01f) MostTurnedDown = Math.Min(MostTurnedDown, Left[i] / _left[i]);
        }

        /// <summary>The tests hear no music: it is packed, and only Unity and ffmpeg unpack it. With SOUND_MUSIC, a folder of .wav, it is there (tools/sounds/README.md).</summary>
        private static Wave? Music(Track track)
        {
            var folder = Environment.GetEnvironmentVariable("SOUND_MUSIC");
            var path = string.IsNullOrEmpty(folder) ? "" : Path.Combine(folder, Path.GetFileName(MusicMix.FileOf(track)) + ".wav");
            return File.Exists(path) ? Meter.Of(path) : null;
        }

        private void Add()
        {
            float[] left = new float[Samples], right = new float[Samples];
            foreach (var voice in _blows.Concat(_cues).Concat(_music).Append(_rise)) voice.Add(left, right);
            _left.AddRange(left);
            _right.AddRange(right);
        }

        /// <summary>An AudioSource: a file, where in it, how high, how loud. From one picture to the next it slides, as in Unity.</summary>
        private sealed class Voice
        {
            private Wave? _wave;
            private double _at;
            private float _pitch, _side, _was;
            private bool _goesRound;

            public float Loud { get; set; }
            public float Own { get; set; }

            public void Begin(Wave wave, float pitch, float side, float loud) => (_wave, _at, _pitch, _side, _was, Loud, _goesRound) = (wave, 0, pitch, side, loud, loud, false);

            public void GoOn(Wave wave, float pitch)
            {
                if (_wave != wave) (_wave, _at, _was) = (wave, 0, 0);
                (_pitch, _goesRound) = (pitch, true);
            }

            public void Stop() => _wave = null;

            public void Add(float[] left, float[] right)
            {
                var step = (Loud - _was) / Samples;
                for (var i = 0; i < Samples && _wave != null && (Loud > 0 || _was > 0); i++, _at += _pitch)
                {
                    var n = (int)_at;
                    if (n + 1 >= _wave.Left.Length)
                    {
                        if (!_goesRound) { _wave = null; break; }
                        _at -= _wave.Left.Length - 1;
                        n = (int)_at;
                    }
                    var (between, loud) = ((float)(_at - n), _was + (step * i));
                    left[i] += loud * Math.Min(1, 1 - _side) * (_wave.Left[n] + (between * (_wave.Left[n + 1] - _wave.Left[n])));
                    right[i] += loud * Math.Min(1, 1 + _side) * (_wave.Right[n] + (between * (_wave.Right[n + 1] - _wave.Right[n])));
                }
                _was = Loud;
            }
        }
    }
}
