using System;

namespace Game.StyleLab
{
    /// <summary>
    /// The layouts are drawn for 1080 x 2340. This puts them on every other screen: what belongs to the top stays at the top, what
    /// belongs to the thumb stays at the bottom, a tablet gets more picture and not bigger buttons. The same rule as in screen.html.
    /// </summary>
    public sealed class Placing
    {
        private const float DrawnWidth = 1080, DrawnHeight = 2340;
        private readonly bool _home;
        private readonly bool _small;
        private readonly float _width;
        private readonly float _height;
        private readonly float _scale;
        private readonly float _up;

        /// <summary>notch: how far the glass is not ours at the top. The design leaves 140 for it, a phone may need more or less.</summary>
        public Placing(string screen, float width, float height, float? notch = null)
        {
            _home = screen == "home";
            _width = width;
            _height = height;
            _small = height < 2200;
            _up = notch == null ? _small ? -92 : 0 : Math.Max(48, notch.Value) - 140;
            _scale = _small ? _home ? .74f : .82f : 1f;
        }

        public Box Rect(Element element)
        {
            var r = element.Rect;
            var side = (_width - DrawnWidth) / 2;
            switch (element.At)
            {
                case "fill":
                    return new Box(0, 0, _width, _home ? _height : _small ? 880 : 1200);
                case "top":
                    return new Box(r.X + side, r.Y + _up, r.Width, r.Height);
                case "bottom":
                    var down = r.Y + _height - DrawnHeight;
                    if (element.Id.StartsWith("Tabs/", StringComparison.Ordinal) && element.Id != "Tabs/Base")
                        return new Box(_width / 2 + (r.X + r.Width / 2 - 540) * _width / DrawnWidth - r.Width / 2, down, r.Width, r.Height);
                    return element.Id == "Tabs/Base" ? new Box(0, down, _width, r.Height) : new Box(r.X + side, down, r.Width, r.Height);
                case "figure":
                    return new Box(_width / 2 + (r.X - 540) * _scale, (r.Y - 1596) * _scale + 1596 + _height - DrawnHeight,
                        r.Width * _scale, r.Height * _scale);
                case "field":
                    var x = _width / 2 + (r.X + r.Width / 2 - 540) * (_width > 1100 ? 1.18f : _small ? .96f : 1f);
                    var y = (r.Y + r.Height / 2 - 1190) * _scale + (_small ? 870 : 1190);
                    var k = element.Kind == "text" ? 1f : _scale;
                    return new Box(x - r.Width * k / 2, y - r.Height * k / 2, r.Width * k, r.Height * k);
                case "fight":
                    var top = r.Y + (_small ? -320 : 0);
                    if (element.Id == "Strip") return new Box(0, top, _width, r.Height);
                    if (element.Id == "Desk") return new Box(0, top, _width, Math.Max(r.Height, _height - top));
                    return new Box(r.X + side, top, r.Width, r.Height);
                case "center":
                    return new Box(r.X + side, r.Y + (_height - DrawnHeight) / 2, r.Width, r.Height);
                default:
                    throw new FormatException(element.Id + ": nobody knows the place '" + element.At + "'");
            }
        }

        /// <summary>Where a finger counts. It may be bigger than what is drawn, never smaller than the design says.</summary>
        public Box? Hit(Element element)
        {
            if (element.HitNumbers == null) return null;
            var at = Rect(element);
            var h = element.HitNumbers;
            return new Box(h[0] + at.X - element.Numbers[0], h[1] + at.Y - element.Numbers[1], h[2], h[3]);
        }
    }
}
