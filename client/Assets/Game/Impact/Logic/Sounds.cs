namespace Game.Impact
{
    /// <summary>What a blow, a cut-in or the portal lets be heard. Which file that is: <see cref="BlowSounds"/>. None of them is a bell (ruling R74).</summary>
    public enum Sound
    {
        None, Basic, Skill, Critical, Arts, Break, Victory,
        /// <summary>An Arts begins: air is drawn in, and something heavy wakes.</summary>
        CutIn,
        /// <summary>The panel slams in.</summary>
        Rush,
        /// <summary>It tears away.</summary>
        Tear,
        /// <summary>The portal of the summon opens: a deep groan of stone, then the light.</summary>
        Portal,
        /// <summary>The same in short, for a portal that opens after another one or is skipped to.</summary>
        PortalShort,
    }

    /// <summary>With what somebody strikes, as far as an ear cares.</summary>
    public enum Touch
    {
        Steel, Magic,
        /// <summary>An enemy strikes one of us: duller, for it is our body and not his.</summary>
        Body,
    }

    /// <summary>One sound to be played now.</summary>
    public readonly struct SoundAsk
    {
        public SoundAsk(Sound sound, string family, int version, float pitch, float loud, float side)
        {
            Sound = sound;
            Family = family;
            Version = version;
            Pitch = pitch;
            Loud = loud;
            Side = side;
        }

        public Sound Sound { get; }

        /// <summary>The name of its files without the number, such as skill_fire.</summary>
        public string Family { get; }

        /// <summary>From 0 on.</summary>
        public int Version { get; }

        /// <summary>1: as it was made.</summary>
        public float Pitch { get; }

        /// <summary>0 to 1.</summary>
        public float Loud { get; }

        /// <summary>-1: left. 1: right.</summary>
        public float Side { get; }
    }

    /// <summary>What swells before the heavy blow of an Arts. It is played by how near the blow is and not by a clock of its own, so it ends with it after any pause.</summary>
    public readonly struct Rise
    {
        public Rise(string family, float loud, float pitch, bool isHush)
        {
            Family = family;
            Loud = loud;
            Pitch = pitch;
            IsHush = isHush;
        }

        /// <summary>Such as rise_fire. Null: nobody is about to strike.</summary>
        public string? Family { get; }

        /// <summary>0 to 1.</summary>
        public float Loud { get; }
        public float Pitch { get; }

        /// <summary>The blow comes in the next pictures, and all others hold their breath.</summary>
        public bool IsHush { get; }
    }
}
