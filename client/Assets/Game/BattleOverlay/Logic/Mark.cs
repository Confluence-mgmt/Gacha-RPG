using System;
using System.Collections.Generic;
using Game.UiKit;

namespace Game.BattleOverlay
{
    /// <summary>
    /// One picture or word of the overlay. It is made once and then only told what is new, and it remembers whether anything was: a
    /// fight draws 60 pictures each second, and none of them may leave garbage. How it is painted is the business of the kit.
    /// </summary>
    public sealed class Mark
    {
        private const int Longest = 20; // of a number with its signs

        private char[] _letters = Array.Empty<char>();
        private string? _said;
        private long _number;
        private string _before = "", _after = "";

        public Mark(Piece piece)
        {
            Id = piece.Id;
            Kind = piece.Kind;
            Role = piece.Role;
            Align = piece.Align;
            Lines = piece.Lines;
            Cover = piece.Cover;
            Counts = piece.Counts;
            Part = piece.Part;
            Hit = piece.Hit;
            Drawn = piece.Box;
            _box = piece.Box;
            _picture = piece.Picture;
            _tint = piece.Tint;
            _wordColor = piece.WordColor;
            _share = piece.Share;
            if (piece.Kind == PieceKind.Word) Say(piece.Text);
        }

        public string Id { get; }
        public PieceKind Kind { get; }
        public string Role { get; }
        public string Align { get; }
        public bool Lines { get; }
        public bool Cover { get; }
        public string Counts { get; }
        public string? Part { get; }
        public Box? Hit { get; }

        /// <summary>Where the layout put it.</summary>
        public Box Drawn { get; }

        /// <summary>One higher each time something but the letters is new.</summary>
        public int Version { get; private set; }

        /// <summary>One higher each time the letters are new.</summary>
        public int Said { get; private set; }

        private Box _box;
        public Box Box { get => _box; set { if (_box.Equals(value)) return; _box = value; Version++; } }

        private string _picture;
        public string Picture { get => _picture; set { if (_picture == value) return; _picture = value; Version++; } }

        private string _tint;
        public string Tint { get => _tint; set { if (_tint == value) return; _tint = value; Version++; } }

        private string _wordColor;
        public string WordColor { get => _wordColor; set { if (_wordColor == value) return; _wordColor = value; Version++; } }

        private float _alpha = 1;
        public float Alpha { get => _alpha; set { if (_alpha == value) return; _alpha = value; Version++; } }

        private float _share;
        public float Share { get => _share; set { if (_share == value) return; _share = value; Version++; } }

        private bool _on = true;
        public bool On { get => _on; set { if (_on == value) return; _on = value; Version++; } }

        private int _seen = int.MaxValue;

        /// <summary>So many of the letters are there already, from the left: a number comes digit by digit. Whoever uses it makes the box as wide as what is there, or the digits would move.</summary>
        public int Seen { get => _seen; set { if (_seen == value) return; _seen = value; Said++; } }

        public char[] Letters => _letters;
        public int Count { get; private set; }

        /// <summary>For tests and captures: this one makes a new string.</summary>
        public string Text => new string(_letters, 0, Count);

        public void Say(string text)
        {
            if (ReferenceEquals(_said, text) || _said == text) return;
            _said = text;
            if (_letters.Length < text.Length) _letters = new char[Math.Max(text.Length, Longest)];
            text.CopyTo(0, _letters, 0, text.Length);
            Count = text.Length;
            Said++;
        }

        /// <summary>Whole numbers with a comma for each thousand, as everywhere in the game.</summary>
        public void Say(long number, string before = "", string after = "")
        {
            if (_said == null && number == _number && _before == before && _after == after && Count > 0) return;
            (_said, _number, _before, _after) = (null, number, before, after);
            if (_letters.Length < Longest + before.Length + after.Length) _letters = new char[Longest + 8 + before.Length + after.Length];
            var at = _letters.Length;
            for (var i = after.Length - 1; i >= 0; i--) _letters[--at] = after[i];
            var left = Math.Abs(number);
            var digits = 0;
            do
            {
                if (digits > 0 && digits % 3 == 0) _letters[--at] = ',';
                _letters[--at] = (char)('0' + left % 10);
                left /= 10;
                digits++;
            }
            while (left > 0);
            if (number < 0) _letters[--at] = '-';
            for (var i = before.Length - 1; i >= 0; i--) _letters[--at] = before[i];
            Count = _letters.Length - at;
            Array.Copy(_letters, at, _letters, 0, Count);
            Said++;
        }

        /// <summary>A bar that is so full, from the place it was drawn in.</summary>
        public void Fill(float share)
        {
            share = Math.Min(1, Math.Max(0, share));
            On = share > 0;
            // In half units: a bar moves a little all the time, and nobody sees less than that.
            if (On) Box = new Box(Drawn.X, Drawn.Y, Math.Max(2, (float)Math.Round(Drawn.Width * share * 2) / 2), Drawn.Height);
        }
    }

    /// <summary>Marks that move, fade and grow together: a card, a number, the strip of the boss.</summary>
    public sealed class Group
    {
        private readonly Dictionary<string, Mark> _byName = new Dictionary<string, Mark>(StringComparer.Ordinal);
        private readonly List<Mark> _marks = new List<Mark>();

        public Group(string id, Box box, int layer = 0)
        {
            Id = id;
            Box = box;
            Layer = layer;
        }

        /// <summary>Those of one layer are painted together. What moves all the time has another one than what stands still.</summary>
        public int Layer { get; }

        public string Id { get; }

        /// <summary>It grows and shrinks round the middle of it.</summary>
        public Box Box { get; }
        public IReadOnlyList<Mark> Marks => _marks;
        public int Version { get; private set; }

        private float _x, _y, _scale = 1, _alpha = 1, _dark, _turn;
        private bool _on = true;

        public float X { get => _x; set { if (_x == value) return; _x = value; Version++; } }
        public float Y { get => _y; set { if (_y == value) return; _y = value; Version++; } }
        public float Scale { get => _scale; set { if (_scale == value) return; _scale = value; Version++; } }
        public float Alpha { get => _alpha; set { if (_alpha == value) return; _alpha = value; Version++; } }

        /// <summary>0 to 1: how much of the light is gone.</summary>
        public float Dark { get => _dark; set { if (_dark == value) return; _dark = value; Version++; } }

        /// <summary>In degrees, against the clock.</summary>
        public float Turn { get => _turn; set { if (_turn == value) return; _turn = value; Version++; } }
        public bool On { get => _on; set { if (_on == value) return; _on = value; Version++; } }

        /// <summary>name: without the id of the group, "" for the plate.</summary>
        public Mark this[string name] => _byName.TryGetValue(name, out var mark) ? mark : throw new KeyNotFoundException(Id + " has no mark '" + name + "'");

        public Mark Add(Piece piece)
        {
            var mark = new Mark(piece);
            _byName.Add(piece.Id.StartsWith(Id, StringComparison.Ordinal) ? piece.Id.Substring(Id.Length) : piece.Id, mark);
            _marks.Add(mark);
            return mark;
        }

        /// <summary>Everything of a part of the kit.</summary>
        public Group Add(Element element, Box box, Look look)
        {
            foreach (var piece in Parts.Build(element, box, look)) Add(piece);
            return this;
        }

        /// <summary>Paints one right over another, under all that came between.</summary>
        internal void PutOver(Mark mark, Mark other)
        {
            _marks.Remove(mark);
            _marks.Insert(_marks.IndexOf(other) + 1, mark);
        }

        public Mark Picture(string name, Box box, string picture, string tint, string counts = "art") =>
            Add(new Piece(Id + name, PieceKind.Picture, box) { Picture = picture, Tint = tint, Counts = counts });

        public Mark Word(string name, Box box, string role, string align = "center", string text = "") =>
            Add(new Piece(Id + name, PieceKind.Word, box) { Role = role, Align = align, Text = text, Counts = "text" });
    }

    /// <summary>All groups, the first one at the back. The view builds them once, and then asks what is new.</summary>
    public sealed class Sheet
    {
        private readonly List<Group> _groups = new List<Group>();

        public Sheet(Look look, Glass glass)
        {
            Look = look;
            Glass = glass;
        }

        public Look Look { get; }
        public Glass Glass { get; }
        public IReadOnlyList<Group> Groups => _groups;

        /// <summary>For the groups that are added from now on. It only grows, so that the order stays.</summary>
        public int Layer { get; private set; }

        public void NextLayer() => Layer++;

        public Group Add(string id, Box box)
        {
            var group = new Group(id, box, Layer);
            _groups.Add(group);
            Version++;
            return group;
        }

        /// <summary>One higher when a group came or went. That happens when a text opens, never from picture to picture.</summary>
        public int Version { get; private set; }

        public void Remove(Group group)
        {
            if (_groups.Remove(group)) Version++;
        }

        /// <summary>A part of the kit as one group.</summary>
        public Group Add(Element element, Box box) => Add(element.Id, box).Add(element, box, Look);

        /// <summary>What can be seen now, as the kit writes it down: for captures and the checks of tools/ui. Not for the fight, it makes garbage.</summary>
        public IEnumerable<Piece> Pieces()
        {
            foreach (var painted in Painted()) yield return painted.Piece;
        }

        /// <summary>The same with how solid, how dark and how large each one is.</summary>
        /// <param name="which">Only of these groups. Null: of all.</param>
        public IEnumerable<(Piece Piece, float Alpha, float Dark, float Scale)> Painted(Func<Group, bool>? which = null)
        {
            foreach (var group in _groups)
            {
                if (!group.On || group.Alpha <= .02f || which?.Invoke(group) == false) continue;
                foreach (var m in group.Marks)
                {
                    if (!m.On || m.Alpha <= .02f || (m.Kind == PieceKind.Word && m.Count == 0)) continue;
                    var piece = new Piece(m.Id, m.Kind, Placed(group, m.Box))
                    {
                        Picture = m.Picture,
                        Tint = m.Tint,
                        Share = m.Share,
                        Text = m.Seen < m.Count ? m.Text.Substring(0, m.Seen) : m.Text,
                        Role = m.Role,
                        WordColor = m.WordColor,
                        Align = m.Align,
                        Lines = m.Lines,
                        Cover = m.Cover,
                        Counts = m.Counts,
                        Part = m.Part,
                        Hit = m.Hit is { } hit ? Placed(group, hit) : (Box?)null,
                    };
                    yield return (piece, group.Alpha * m.Alpha, group.Dark, group.Scale);
                }
            }
        }

        private static Box Placed(Group g, Box b)
        {
            float x = g.Box.MiddleX, y = g.Box.MiddleY;
            return new Box(x + (b.X - x) * g.Scale + g.X, y + (b.Y - y) * g.Scale + g.Y, b.Width * g.Scale, b.Height * g.Scale);
        }
    }
}
