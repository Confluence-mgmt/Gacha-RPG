using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.App;
using Game.Menu.Tests;

namespace Game.Audio.Tests
{
    /// <summary>A sound file as numbers: two channels, also when the file has one (Unity plays that one in both ears).</summary>
    public sealed class Wave
    {
        public const int Rate = 48_000;

        public Wave(float[] left, float[] right, bool isStereo) => (Left, Right, IsStereo) = (left, right, isStereo);

        public float[] Left { get; }
        public float[] Right { get; }
        public bool IsStereo { get; }
        public float Seconds => Left.Length / (float)Rate;

        /// <summary>16 bits and 48,000 in a second, as tools/sounds/make.py writes them and every phone plays them.</summary>
        public static Wave Read(string path)
        {
            var bytes = File.ReadAllBytes(path);
            int channels = 0, rate = 0, bits = 0;
            for (var at = 12; at + 8 <= bytes.Length;)
            {
                var (name, size) = (System.Text.Encoding.ASCII.GetString(bytes, at, 4), BitConverter.ToInt32(bytes, at + 4));
                at += 8;
                if (name == "fmt ") (channels, rate, bits) = (BitConverter.ToInt16(bytes, at + 2), BitConverter.ToInt32(bytes, at + 4), BitConverter.ToInt16(bytes, at + 14));
                if (name == "data")
                {
                    if (rate != Rate || bits != 16 || channels < 1 || channels > 2) throw new InvalidDataException($"{path}: {rate} Hz, {bits} bits, {channels} channels");
                    var many = size / 2 / channels;
                    float[] left = new float[many], right = new float[many];
                    for (var i = 0; i < many; i++)
                    {
                        left[i] = BitConverter.ToInt16(bytes, at + (i * channels * 2)) / 32768f;
                        right[i] = channels == 1 ? left[i] : BitConverter.ToInt16(bytes, at + (i * 4) + 2) / 32768f;
                    }
                    return new Wave(left, right, channels == 2);
                }
                at += size + (size & 1);
            }
            throw new InvalidDataException(path + " has no sound in it");
        }

        public static void Write(string path, float[] left, float[] right)
        {
            using var to = new BinaryWriter(File.Create(path));
            void Word(string word) => to.Write(System.Text.Encoding.ASCII.GetBytes(word));
            Word("RIFF");
            to.Write(36 + (left.Length * 4));
            Word("WAVEfmt ");
            to.Write(16);
            to.Write((short)1);
            to.Write((short)2);
            to.Write(Rate);
            to.Write(Rate * 4);
            to.Write((short)4);
            to.Write((short)16);
            Word("data");
            to.Write(left.Length * 4);
            for (var i = 0; i < left.Length; i++)
            {
                to.Write((short)Math.Round(Math.Clamp(left[i], -1, 1) * 32767));
                to.Write((short)Math.Round(Math.Clamp(right[i], -1, 1) * 32767));
            }
        }
    }

    /// <summary>What a machine can say about a sound. Loudness as in ITU-R BS.1770-4 (LUFS); the rest is explained where it stands.</summary>
    public static class Meter
    {
        private static readonly Dictionary<string, Wave> Read = new Dictionary<string, Wave>();

        public static string Folder(params string[] parts) => Path.Combine(new[] { PaperMenu.Repo, "client", "Assets", "Game" }.Concat(parts).ToArray());

        public static Wave Blow(string file) => Of(Folder("Impact", "Resources", file + ".wav"));

        public static string FileOf(Cue cue, int version = 0) => Folder("Sound", "Resources", CueFiles.Of(cue, version) + ".wav");

        /// <summary>All versions of it. Empty: it is silent in the game.</summary>
        public static Wave[] Of(Cue cue) => Enumerable.Range(0, CueFiles.Most).Select(v => FileOf(cue, v)).Where(File.Exists).Select(Of).ToArray();

        public static Wave Of(string path)
        {
            lock (Read) return Read.TryGetValue(path, out var wave) ? wave : Read[path] = Wave.Read(path);
        }

        public static float Peak(IEnumerable<float> wave) => wave.Max(Math.Abs);
        public static float Peak(Wave wave) => Math.Max(Peak(wave.Left), Peak(wave.Right));

        /// <summary>The highest place of the wave between its numbers too (ITU-R BS.1770-4, annex 2), which is where a phone really goes: four places for each number. 1 is full.</summary>
        public static float TruePeak(float[] wave)
        {
            const int reach = 12;
            var steps = new double[3][];
            for (var q = 1; q < 4; q++)
            {
                steps[q - 1] = new double[2 * reach];
                for (var i = 0; i < 2 * reach; i++)
                {
                    var away = Math.PI * (i - reach + 1 - (q / 4.0));
                    steps[q - 1][i] = Math.Sin(away) / away * (.5 + (.5 * Math.Cos(away / reach)));
                }
            }
            double most = Peak(wave);
            // Between two soft numbers it goes nowhere near.
            var counts = most * .6;
            for (var n = reach; n + reach < wave.Length; n++)
            {
                if (Math.Abs(wave[n]) < counts && Math.Abs(wave[n + 1]) < counts) continue;
                foreach (var step in steps)
                {
                    double sum = 0;
                    for (var i = 0; i < 2 * reach; i++) sum += step[i] * wave[n - reach + 1 + i];
                    most = Math.Max(most, Math.Abs(sum));
                }
            }
            return (float)most;
        }

        /// <summary>
        /// How much of a sound is a bell, 0 to 1: what sounds on in eight fixed heights at most, in the 340 ms that begin 60 ms after its loudest moment, against all of it. Without what lies under 600 Hz:
        /// a deep blow is one wave too, and no bell. Bells of .6 to 2 seconds have .25 to .6; a splash, a sword, a coin in a hand less than .1.
        /// </summary>
        public static double Rings(float[] wave)
        {
            const int window = 16_384, line = 4;
            var high = Above(wave, 600);
            var sums = new double[high.Length + 1];
            for (var i = 0; i < high.Length; i++) sums[i + 1] = sums[i] + (high[i] * high[i]);
            var (at, most) = (0, 0.0);
            for (var i = 0; i + (Wave.Rate / 20) < sums.Length; i++)
                if (sums[i + (Wave.Rate / 20)] - sums[i] > most) (at, most) = (i, sums[i + (Wave.Rate / 20)] - sums[i]);
            at += Wave.Rate * 6 / 100;
            if (at >= high.Length || sums[high.Length] <= 0) return 0;
            var part = new float[window];
            for (var i = 0; i < window && at + i < high.Length; i++) part[i] = (float)(high[at + i] * (.5 - (.5 * Math.Cos(2 * Math.PI * i / (window - 1)))));
            var power = Power(part, out _);
            double all = power.Sum(), lines = 0;
            if (all <= 0) return 0;
            for (var n = 0; n < 8; n++)
            {
                var top = Array.IndexOf(power, power.Max());
                for (var i = Math.Max(0, top - line); i <= Math.Min(power.Length - 1, top + line); i++) (lines, power[i]) = (lines + power[i], 0);
            }
            return lines / all * (sums[Math.Min(high.Length, at + window)] - sums[at]) / sums[high.Length];
        }

        private static double[] Above(float[] wave, double hertz)
        {
            var size = 1;
            while (size < wave.Length) size *= 2;
            double[] re = new double[size], im = new double[size];
            for (var i = 0; i < wave.Length; i++) re[i] = wave[i];
            Turn(re, im);
            for (var i = 0; i < size; i++)
                if (Math.Min(i, size - i) * (double)Wave.Rate / size < hertz) (re[i], im[i]) = (0, 0);
            Turn(im, re); // the way back: the same with both parts changed over
            return Enumerable.Range(0, wave.Length).Select(i => re[i] / size).ToArray();
        }

        /// <summary>LUFS of the loudest 400 ms, with the silence before and after it.</summary>
        public static float Momentary(Wave wave) => Momentary(wave.Left, wave.Right);

        public static float Momentary(float[] left, float[] right)
        {
            var sums = Sums(left, right, Wave.Rate * 2 / 5);
            double most = 1e-12;
            const int window = Wave.Rate * 2 / 5;
            for (var i = window; i < sums.Length; i += 48) most = Math.Max(most, sums[i] - sums[i - window]);
            return Lufs(most / window);
        }

        /// <summary>LUFS of all of it, by pieces of 400 ms, without the silent ones.</summary>
        public static float Whole(float[] left, float[] right)
        {
            const int window = Wave.Rate * 2 / 5, step = Wave.Rate / 10;
            var sums = Sums(left, right, 0);
            var pieces = new List<double>();
            for (var i = window; i < sums.Length; i += step) pieces.Add((sums[i] - sums[i - window]) / window);
            pieces.RemoveAll(p => Lufs(p) < -70);
            if (pieces.Count == 0) return -70;
            var gate = Lufs(pieces.Average()) - 10;
            return Lufs(pieces.Where(p => Lufs(p) > gate).Average());
        }

        /// <summary>The loudest 50 ms, in decibels under the most there can be. Without what lies below 400 Hz, which the small speaker of a phone hardly plays. For what is very short.</summary>
        public static float Loudness(float[] wave)
        {
            const int window = Wave.Rate / 20, step = Wave.Rate / 100;
            var keep = (float)Math.Exp(-2 * Math.PI * 400 / Wave.Rate);
            var sums = new double[wave.Length + 1];
            float before = 0, high = 0;
            for (var i = 0; i < wave.Length; i++)
            {
                high = keep * (high + wave[i] - before);
                before = wave[i];
                sums[i + 1] = sums[i] + ((double)high * high);
            }
            double most = 1e-12;
            for (var i = 0; i < wave.Length; i += step) most = Math.Max(most, sums[Math.Min(wave.Length, i + window)] - sums[i]);
            return (float)(10 * Math.Log10(most / window));
        }

        /// <summary>How many heights it is made of (two to the power of the entropy of its spectrum): a beep has three, a real blow some hundreds. And how much of it lies above 3,000 Hz, 0 to 1.</summary>
        public static (double Heights, double High) Rich(float[] wave)
        {
            var power = Power(wave, out var size);
            var all = power.Sum();
            double entropy = 0, high = 0;
            for (var i = 0; i < power.Length; i++)
            {
                var part = power[i] / all;
                if (part > 1e-20) entropy -= part * Math.Log(part);
                if (i * (double)Wave.Rate / size > 3000) high += part;
            }
            // Counted as if each were as long as it is and no longer: the silence added for the transform makes no new heights.
            return (Math.Exp(entropy) * wave.Length / size, high);
        }

        /// <summary>1: the same wave, wherever it begins and however loud. 0: nothing in common.</summary>
        public static double Alike(float[] a, float[] b)
        {
            var size = 1;
            while (size < a.Length + b.Length) size *= 2;
            double[] ar = new double[size], ai = new double[size], br = new double[size], bi = new double[size];
            for (var i = 0; i < a.Length; i++) ar[i] = a[i];
            for (var i = 0; i < b.Length; i++) br[i] = b[i];
            Turn(ar, ai);
            Turn(br, bi);
            for (var i = 0; i < size; i++) (ar[i], ai[i]) = ((ar[i] * br[i]) + (ai[i] * bi[i]), (ai[i] * br[i]) - (ar[i] * bi[i]));
            Turn(ar, ai); // once more the same way: only the order is another, and the order does not matter here
            return ar.Max(Math.Abs) / size / Math.Sqrt(a.Sum(v => (double)v * v) * b.Sum(v => (double)v * v));
        }

        private static double[] Power(float[] wave, out int size)
        {
            size = 1;
            while (size < wave.Length) size *= 2;
            double[] re = new double[size], im = new double[size];
            for (var i = 0; i < wave.Length; i++) re[i] = wave[i];
            Turn(re, im);
            return Enumerable.Range(0, size / 2).Select(i => (re[i] * re[i]) + (im[i] * im[i])).ToArray();
        }

        /// <summary>The fast Fourier transform, for lengths that are a power of two.</summary>
        private static void Turn(double[] re, double[] im)
        {
            var n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                var bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j) ((re[i], re[j]), (im[i], im[j])) = ((re[j], re[i]), (im[j], im[i]));
            }
            for (var length = 2; length <= n; length *= 2)
            {
                var half = length / 2;
                var (cos, sin) = (new double[half], new double[half]);
                for (var k = 0; k < half; k++) (cos[k], sin[k]) = (Math.Cos(-2 * Math.PI * k / length), Math.Sin(-2 * Math.PI * k / length));
                for (var i = 0; i < n; i += length)
                    for (var k = 0; k < half; k++)
                    {
                        int a = i + k, b = a + half;
                        double x = (re[b] * cos[k]) - (im[b] * sin[k]), y = (re[b] * sin[k]) + (im[b] * cos[k]);
                        (re[b], im[b]) = (re[a] - x, im[a] - y);
                        (re[a], im[a]) = (re[a] + x, im[a] + y);
                    }
            }
        }

        private static float Lufs(double power) => (float)(-.691 + (10 * Math.Log10(Math.Max(power, 1e-12))));

        /// <summary>The square of what a head hears of both channels, added up. The numbers of the two filters are those of BS.1770-4 for 48,000 Hz.</summary>
        private static double[] Sums(float[] left, float[] right, int silence)
        {
            var sums = new double[left.Length + (2 * silence) + 1];
            foreach (var wave in new[] { left, right })
            {
                double a1 = 0, a2 = 0, b1 = 0, b2 = 0;
                for (var i = 0; i < wave.Length + silence; i++)
                {
                    var x = i < wave.Length ? wave[i] : 0;
                    var shelf = (1.53512485958697 * x) + a1;
                    a1 = (-2.69169618940638 * x) + (1.69065929318241 * shelf) + a2;
                    a2 = (1.19839281085285 * x) - (.73248077421585 * shelf);
                    var heard = shelf + b1;
                    b1 = (-2 * shelf) + (1.99004745483398 * heard) + b2;
                    b2 = shelf - (.99007225036621 * heard);
                    sums[silence + i + 1] += heard * heard;
                }
            }
            for (var i = 1; i < sums.Length; i++) sums[i] += sums[i - 1];
            return sums;
        }
    }
}
