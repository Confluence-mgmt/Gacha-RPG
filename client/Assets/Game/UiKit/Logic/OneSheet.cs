using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.UiKit
{
    /// <summary>
    /// Small pictures in one large one, that a phone draws in one go (<see cref="Shelves"/>), and all that Unity does not do for it. It came from no file, so when Android takes the memory of the
    /// graphics card away from an app in the background, nobody gives it back. So its pixels stay here, and after each return it is sent to the card again.
    /// </summary>
    /// <typeparam name="T">A pixel.</typeparam>
    public sealed class OneSheet<T>
    {
        /// <summary>In so many pictures after a return: nobody promises that the card is there again when the app hears of it.</summary>
        public const int Times = 3;

        private readonly (int X, int Y)[] _places;
        private readonly (int Width, int Height)[] _sizes;
        private int _again;

        /// <param name="pixels">Of each picture, row by row from below, as Unity gives them.</param>
        public OneSheet(IReadOnlyList<string> names, IReadOnlyList<(int Width, int Height)> sizes, IReadOnlyList<T[]> pixels)
        {
            Names = names.ToArray();
            _sizes = sizes.ToArray();
            (_places, Width, Height) = Shelves.Lay(_sizes);
            Pixels = new T[Width * Height];
            for (var i = 0; i < _sizes.Length; i++) Put(pixels[i], _sizes[i], _places[i]);
        }

        public IReadOnlyList<string> Names { get; }
        public int Width { get; }
        public int Height { get; }
        public T[] Pixels { get; }

        /// <summary>The whole picture, from the lower left corner.</summary>
        public (int X, int Y, int Width, int Height) Of(int i) => (_places[i].X, _places[i].Y, _sizes[i].Width, _sizes[i].Height);

        /// <summary>The app was away.</summary>
        public void Return() => _again = Times;

        /// <summary>Before each picture. It has to be sent once more.</summary>
        public bool IsDue()
        {
            if (_again <= 0) return false;
            _again--;
            return true;
        }

        /// <summary>With its edge once more all around it: a solid strip is cut off at its edge, and the card mixes in what lies beside it.</summary>
        private void Put(T[] picture, (int Width, int Height) size, (int X, int Y) at)
        {
            if (picture.Length != size.Width * size.Height) throw new ArgumentException("not as large as it says", nameof(picture));
            for (var y = -1; y <= size.Height; y++)
                for (var x = -1; x <= size.Width; x++)
                {
                    int toX = at.X + x, toY = at.Y + y;
                    if (toX < 0 || toY < 0 || toX >= Width || toY >= Height) continue; // at the rim of the sheet the card itself repeats the edge
                    Pixels[(toY * Width) + toX] = picture[(Math.Min(size.Height - 1, Math.Max(0, y)) * size.Width) + Math.Min(size.Width - 1, Math.Max(0, x))];
                }
        }
    }
}
