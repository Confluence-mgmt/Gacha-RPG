using System.Threading.Tasks;
using Game.App;
using Game.Strings;

namespace Game.Boot
{
    /// <summary>The old name of Game.App.Words, for code from before it.</summary>
    public static class GameTexts
    {
        public static Task<StringTable> LoadAsync() => Words.LoadAsync();
    }
}
