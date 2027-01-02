#if !UNITY_5_3_OR_NEWER // it needs nothing of Unity, and reads picture files with what only dotnet has: UnityJobTests.WhatUnityLeavesOutRunsHere
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleView;
using Game.Effects;
using Game.FramePlayer;
using Game.Motion;
using Figure = Game.BattleView.Figure;

namespace Game.Impact.Tests
{
    /// <summary>The atlases of the painted effects, read and lit as Effects.shader does it.</summary>
    internal sealed class PaintedPages : IPaintedPages
    {
        private static readonly string Folder = ArtsStage.InRepo("client/Assets/Art/Effects/Resources/PaintedEffects/fire/");
        private readonly PaintedGlass.Image[] _pages;
        private readonly byte[] _lights;

        public PaintedPages()
        {
            var book = PaintedBook.Read(File.ReadAllText(Folder + PaintedBook.FileName + ".json"));
            _pages = Enumerable.Range(0, book.PageSizes.Count).Select(i => PaintedGlass.Image.OfFile($"{Folder}{PaintedBook.FileName}_{i}.png")).ToArray();
            _lights = book.PaintLights();
        }

        /// <summary>What it adds, and how much it hides of what is behind it.</summary>
        public (float Red, float Green, float Blue, float Alpha) Read(in EffectCorner corner, float u, float v, float ofRim, float ofBody)
        {
            var (red, green, blue, alpha) = _pages[(int)corner.Page - 1].At(u, 1 - v);
            if (alpha <= 0) return default;
            float soft = Part(alpha * 4), depth = Part((alpha - .25f) / .75f), light = (Power(red) * .35f) + (Power(green) * .45f) + (Power(blue) * .2f);
            var rim = Smooth(.34f, .46f, light) * (1 - Smooth(.74f, .86f, light));
            if (corner.Tone > -.5f)
            {
                var isStorm = (int)corner.Tone % 3 == 1;
                var edge = isStorm ? Part((depth - .7f) / .3f) : 0;
                var at = (((int)corner.Tone * PaintedBook.LightSteps) + (int)((isStorm ? Part(depth / .7f) : Part(light)) * (PaintedBook.LightSteps - 1))) * 4;
                red = Mix(Glass.Linear(_lights[at] / 255f), 1, edge);
                green = Mix(Glass.Linear(_lights[at + 1] / 255f), .71f, edge);
                blue = Mix(Glass.Linear(_lights[at + 2] / 255f), .21f, edge);
            }
            if (corner.Light < .999f && corner.Tone > 5.5f) // only fire gets red as it cools, another element gets a deeper tone of its own
            {
                float all = ((red * .2126f) + (green * .7152f) + (blue * .0722f)) * corner.Light, deeper = 2.6f - (1.6f * corner.Light);
                float Deep(float one) => (float)Math.Pow(Math.Max(one, .0001f), deeper);
                (red, green, blue) = (Deep(red), Deep(green), Deep(blue));
                var share = all / Math.Max((red * .2126f) + (green * .7152f) + (blue * .0722f), .0001f);
                (red, green, blue) = (red * share, green * share, blue * share);
            }
            else if (corner.Light < .999f)
            {
                float all = ((red * .2126f) + (green * .7152f) + (blue * .0722f)) * corner.Light, cool = blue * (float)Math.Pow(corner.Light, 4);
                var middle = Math.Max((all - (.2126f * red) - (.0722f * cool)) / .7152f, .04f * red);
                var share = all / Math.Max((red * .2126f) + (middle * .7152f) + (cool * .0722f), .0001f);
                (red, green, blue) = (red * share, middle * share, cool * share);
            }
            var there = Math.Min(.97f, Mix(ofBody, ofRim, rim));
            var shines = there * (1.8f - (.8f * there)) * soft;
            return (red * shines, green * shines, blue * shines, there * soft);
        }

        private static float Part(float value) => Math.Min(1, Math.Max(0, value));
        private static float Mix(float a, float b, float share) => a + ((b - a) * share);
        private static float Power(float value) => (float)Math.Pow(Math.Max(value, .0001f), .4545f);

        private static float Smooth(float from, float to, float value)
        {
            var part = Part((value - from) / (to - from));
            return part * part * (3 - (2 * part));
        }
    }

    /// <summary>A played fight on <see cref="Glass"/>: place and enemies as <see cref="PaintedGlass"/> has them, and the heroes in the pictures that they show at this moment, with what flies from them and behind them, as FrameLooks lays them.</summary>
    internal sealed class PlayedGlass : Glass.IPaintedGlass
    {
        private static readonly ConcurrentDictionary<string, (FrameSet Set, PaintedGlass.Image Image)> Known = new ConcurrentDictionary<string, (FrameSet, PaintedGlass.Image)>();
        private readonly ArtsStage _stage;
        private readonly PaintedGlass _others;

        public PlayedGlass(ArtsStage stage, string place) =>
            (_stage, _others) = (stage, new PaintedGlass(Place.Of(Fights.Config, place), true) { Fight = stage.Fight, HasCaptain = EnemyFigures.HasCaptain(Fights.Config, place) });

        /// <summary>As FrameLook lays it.</summary>
        public (float X, float Wide, float Dark)? ShadowOf(Figure figure, FigurePlace place)
        {
            if (figure.IsEnemy || _stage.HeroOf(figure.Unit.Index) is not { } hero) return null;
            var x = ((float)hero.Frames.Feet.X + (float)hero.Frames.Shade) * FieldLayout.ArtPixel * (place.Flipped ? -1 : 1);
            return (place.X + figure.AsideX + x, place.Width * 1.1f * (1 - Math.Min(.5f, (float)hero.Frames.Feet.Y / 120)), .35f * hero.Body.Alpha);
        }

        public void PutPlace(Glass glass, FieldLayout layout) => _others.PutPlace(glass, layout);

        public bool Put(Glass glass, Figure figure, FigurePlace place, double time, ((float Right, float Up) Aside, int Shade, float Alpha)? flat)
        {
            if (figure.IsEnemy || _stage.HeroOf(figure.Unit.Index) is not { } hero) return _others.Put(glass, figure, place, time, flat);
            if (flat != null) return true;
            var (set, image) = Known.GetOrAdd(figure.Id, Read);
            var tint = PlainLooks.Of(figure.Unit.Config.Element);
            for (var i = hero.Ghosts.Length - 1; i >= 0; i--) Lay(hero.Ghosts[i], true);
            Lay(hero.Body, false);
            for (var i = hero.Bolts.Length - 1; i >= 0; i--) Lay(hero.Bolts[i], true);
            return true;

            void Lay(LaidPicture laid, bool isTinted)
            {
                if (laid.Action == null) return;
                var pictures = set.Actions[laid.Action].Pictures;
                var one = pictures[Math.Min(pictures.Count, Math.Max(1, laid.Frame)) - 1];
                int pivotX = one.X + (int)Math.Round(one.PivotX * one.Width), pivotY = one.Y + (int)Math.Round(one.PivotY * one.Height);
                float cos = (float)Math.Cos(laid.Turn * Math.PI / 180), sin = (float)Math.Sin(laid.Turn * Math.PI / 180), way = place.Flipped ? -1 : 1;
                glass.Put((right, up) =>
                {
                    // From the glass into his own pixels: the holder, then the turn, then how far he is pressed.
                    float x = right * way / FieldLayout.ArtPixel, y = up / FieldLayout.ArtPixel;
                    int column = pivotX + (int)Math.Floor(((x * cos) + (y * sin)) / laid.Wide), row = pivotY + (int)Math.Floor(((y * cos) - (x * sin)) / laid.High);
                    if (column < one.X || column >= one.X + one.Width || row < one.Y || row >= one.Y + one.Height) return default;
                    var (red, green, blue, there) = image.Pixel(column, image.High - 1 - row);
                    if (!isTinted) return (red, green, blue, there * laid.Alpha);
                    return (Tinted(red, tint.R), Tinted(green, tint.G), Tinted(blue, tint.B), there * laid.Alpha);
                }, place.X + figure.AsideX + (laid.X * way * FieldLayout.ArtPixel), place.FeetY + figure.AsideY - (laid.Up * FieldLayout.ArtPixel), 420, laid.Equals(hero.Body) ? figure.Unit.Index : -1);
            }

            static float Tinted(float art, float glow) => BodyLight.Light(BodyLight.Mixed(art, glow, FighterShow.GhostMix));
        }

        private static (FrameSet, PaintedGlass.Image) Read(string id)
        {
            var folder = ArtsStage.InRepo("client/Assets/Art/Units/") + id + "/";
            var set = ArtsStage.Art(id)!.Parts[0].Set;
            return (set, PaintedGlass.Image.OfFile(folder + set.Atlases[0].File));
        }
    }
}
#endif
