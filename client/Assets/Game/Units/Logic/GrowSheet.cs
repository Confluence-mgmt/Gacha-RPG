using System;
using System.Collections.Generic;
using Game.Menu;
using Game.UiKit;

namespace Game.Units
{
    /// <summary>One value of a thing that grows: what it is, what it would be, and that it cannot be more.</summary>
    public sealed class GrowValue
    {
        public GrowValue(string name, long now, long? then = null, bool full = false, Func<long, string>? write = null, Func<long, string>? writeThen = null) =>
            (Name, Now, Then, Full, Write, WriteThen) = (name, now, then, full, write ?? Written.Number, writeThen ?? write ?? Written.Number);

        /// <summary>Ready to show, as all words in here.</summary>
        public string Name { get; }
        public long Now { get; }

        /// <summary>After the step. Null: the step changes nothing here, or none is chosen yet.</summary>
        public long? Then { get; }
        public bool Full { get; }
        public Func<long, string> Write { get; }
        public Func<long, string> WriteThen { get; }
    }

    /// <summary>One of the five places for material.</summary>
    public sealed class GrowPlace
    {
        /// <summary>A picture of the kit, or null: nothing lies there yet.</summary>
        public string? Icon { get; set; }
        public string? Tint { get; set; }

        /// <summary>A unit instead of a picture.</summary>
        public Element? Card { get; set; }

        /// <summary>How many, or have of need.</summary>
        public string? Text { get; set; }

        /// <summary>There is not enough of it.</summary>
        public bool Short { get; set; }

        /// <summary>Nothing can lie there now.</summary>
        public bool Closed { get; set; }
    }

    /// <summary>
    /// What a page shows on which a unit or an item grows: the same places for all of them, as in the reference. Head and values
    /// left, the figure right, a bar with steps, and the material at the foot. Places: README.md, "Beside the recording".
    /// </summary>
    public sealed class GrowSheet
    {
        public string Name { get; set; } = "";

        /// <summary>A unit has an element and a figure, an item a picture and a tint.</summary>
        public string? Element { get; set; }
        public string Picture { get; set; } = "figure";
        public string? PictureTint { get; set; }

        /// <summary>The unit that grows, standing in whole pixels, half as large again as in the team. Null: a thing, and Picture is its sign.</summary>
        public string? Unit { get; set; }

        /// <summary>It is ascended: the stage behind it is the deep red one.</summary>
        public bool Ascended { get; set; }

        /// <summary>One line beside the places, when not all five can be used: why. The others are not shown then.</summary>
        public string? PlacesLine { get; set; }

        /// <summary>The number on the star beside the name: limit breaks.</summary>
        public GrowValue? Star { get; set; }

        /// <summary>Two lines with their own ground.</summary>
        public GrowValue[] Lines { get; set; } = Array.Empty<GrowValue>();
        public string ValuesTitle { get; set; } = "";

        /// <summary>At most four.</summary>
        public GrowValue[] Values { get; set; } = Array.Empty<GrowValue>();

        /// <summary>At most three plates with what comes along, and what they become. Later: not with this step, so there is no arrow, and Then says when.</summary>
        public string? PlatesTitle { get; set; }
        public (string Text, string? Then, string Tint, bool Later)[] Plates { get; set; } = Array.Empty<(string, string?, string, bool)>();

        /// <summary>At the foot of the figure.</summary>
        public GrowValue? Level { get; set; }

        /// <summary>A small button beside the figure, called "Tag". Null: none.</summary>
        public string? Tag { get; set; }

        /// <summary>How far, of 1, and in how many steps. What the step adds shines behind it.</summary>
        public float Full { get; set; }
        public float FullThen { get; set; }
        public int Steps { get; set; }

        /// <summary>The bar is the way to the next step and not to the last one: with each step it gets full and begins anew.</summary>
        public bool Anew { get; set; }
        public string? Next { get; set; }

        public string PlacesTitle { get; set; } = "";
        public GrowPlace[] Places { get; set; } = Array.Empty<GrowPlace>();

        /// <summary>Two short lines below the places: where the things come from. Null: none. Not on a page with the button "Use what I have", which lies there.</summary>
        public string? Note { get; set; }
        public string? Cost { get; set; }
        public bool CostShort { get; set; }

        /// <summary>The button "Use what I have".</summary>
        public bool CanFill { get; set; }

        /// <summary>What a tap on it would lay down, beside it. Null: nothing, or something lies there already.</summary>
        public string? FillText { get; set; }

        /// <summary>One step less and one more, for a thing that grows by a number of levels.</summary>
        public bool HasSteps { get; set; }

        /// <summary>It is at the least that one can ask for, or at the most: minus or plus is dull then, as in the shop.</summary>
        public bool AtLeast { get; set; }
        public bool AtMost { get; set; }
    }
}
