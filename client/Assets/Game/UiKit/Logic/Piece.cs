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
        public Box Box { get; }
        public string Picture { get; set; } = "";

        /// <summary>A token of a color, "" leaves the picture as it is painted.</summary>
        public string Tint { get; set; } = "";

        /// <summary>The picture keeps its shape and is cut where its place has another one.</summary>
        public bool Cover { get; set; }
        public float Share { get; set; } = 1;
        public string Text { get; set; } = "";
        public string Role { get; set; } = "";

        /// <summary>Another color than the one of the role, or "".</summary>
        public string WordColor { get; set; } = "";
        public string Align { get; set; } = "center";

        /// <summary>More than one line: the words break at the end of the box.</summary>
        public bool Lines { get; set; }

        /// <summary>box, mark, art or scrim: what it is for tools/ui.</summary>
        public string Counts { get; set; } = "art";

        /// <summary>Where a finger can press. Only on the first piece of a part.</summary>
        public Box? Hit { get; set; }
        public string? Part { get; set; }

        /// <summary>Only what lies in here can be seen and pressed: the window of a list that a finger can move.</summary>
        public Box? Window { get; set; }

        /// <summary>What was built for the other one serves for this one too: only text, share and place may be new.</summary>
        public bool SameBuild(Piece other) =>
            Id == other.Id && Kind == other.Kind && Picture == other.Picture && Tint == other.Tint && Cover == other.Cover && Role == other.Role
            && WordColor == other.WordColor && Align == other.Align && Lines == other.Lines && (!Cover && !Lines || SameContent(other));

        public bool SameContent(Piece other) => Text == other.Text && Share.Equals(other.Share) && Box.Equals(other.Box);
    }
}
