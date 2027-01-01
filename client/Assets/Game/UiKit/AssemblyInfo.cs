using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Game.UiKit.Tests")]
[assembly: InternalsVisibleTo("Game.BattleOverlay")] // the battle draws the same art without making it twice
[assembly: InternalsVisibleTo("Game.Impact")] // the same for the letters of a cut-in
#if GAME_ROBOT || UNITY_EDITOR
[assembly: InternalsVisibleTo("Game.Robot")] // what a finger can reach, for the robot that plays the real app (T-254)
#endif
