using System;

namespace Game.UiKit
{
    public enum PieceKind
    {
        /// <summary>A picture of the look, stretched in nine parts when the look says so.</summary>
        Picture,

        /// <summary>A piece of a ring: Share of the way round, from the top, clockwise.</summary>
        Ring,
        Word,
    }

    /// <summary>One thing to draw, the same for uGUI and UI Toolkit. Tint and Role are names of tokens.</summary>
    public sealed class Piece
    {
        public Piece(string id, PieceKind kind, Box box)
        {
            Id = id;
            Kind = kind;
            Box = box;
        }

        public string Id { get; }
        public PieceKind Kind { get; }
        public Box Box { get; internal set; }
        public string Picture { get; set; } = "";

        /// <summary>A token of a color, "" leaves the picture as it is painted.</summary>
        public string Tint { get; set; } = "";

        /// <summary>The picture keeps its shape and is cut where its place has another one.</summary>
        public bool Cover { get; set; }
        public float Share { get; set; } = 1;

        /// <summary>Degrees around the middle of Box, clockwise. Only a picture turns.</summary>
        public float Turn { get; set; }
        public string Text { get; set; } = "";
        public string Role { get; set; } = "";

        /// <summary>How many times as large as its role says: Larger. It can change with the words beside it.</summary>
        public float Scale { get; set; } = 1;

        /// <summary>Another color than the one of the role, or "".</summary>
        public string WordColor { get; set; } = "";
        public string Align { get; set; } = "center";

        /// <summary>These words lie in a box and need no outline: Under.</summary>
        public bool Bare { get; set; }

        /// <summary>More than one line: the words break at the end of the box.</summary>
        public bool Lines { get; set; }

        /// <summary>box, mark, art or scrim: what it is for tools/ui.</summary>
        public string Counts { get; set; } = "art";

        /// <summary>Where a finger can press. Only on the first piece of a part.</summary>
        public Box? Hit { get; set; }
        public string? Part { get; set; }

        /// <summary>Only what lies in here can be seen and pressed: the window of a list that a finger can move.</summary>
        public Box? Window { get; set; }

        /// <summary>
        /// What was built for the other one serves for this one too: only text and its size, share, turn, place, and picture and tint of a plain picture may
        /// be new. x and y: how far all of the part has moved since.
        /// </summary>
        public bool SameBuild(Piece other, float x = 0, float y = 0) =>
            Id == other.Id && Kind == other.Kind && Cover == other.Cover && Role == other.Role && WordColor == other.WordColor && Bare == other.Bare && Align == other.Align
            && Lines == other.Lines && (Kind == PieceKind.Picture && !Cover || SamePaint(other)) && (!Cover && !Lines || SameContent(other, x, y));

        public bool SamePaint(Piece other) => Picture == other.Picture && Tint == other.Tint;

        public bool SameContent(Piece other, float x = 0, float y = 0) =>
            Text == other.Text && Scale.Equals(other.Scale) && Share.Equals(other.Share) && Turn.Equals(other.Turn) && Near(Box.X, other.Box.X + x) && Near(Box.Y, other.Box.Y + y) && Near(Box.Width, other.Box.Width) && Near(Box.Height, other.Box.Height);

        private static bool Near(float a, float b) => Math.Abs(a - b) < .01f;
    }
}
