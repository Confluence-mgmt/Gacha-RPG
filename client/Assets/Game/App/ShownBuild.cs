using System;

namespace Game.App
{
    /// <summary>
    /// Which build this is, in one line, from BuildInfo to the page of the options (T-265). It lies here because both know this assembly: if BuildInfo named the menus, everybody who names BuildInfo would have to name all of them.
    /// Null in a build for the stores, and as long as nobody is signed in.
    /// </summary>
    public static class ShownBuild
    {
        public static Func<string?>? Line { get; set; }
    }
}
