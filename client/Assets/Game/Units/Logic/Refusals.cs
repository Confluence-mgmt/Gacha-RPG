using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;

namespace Game.Units
{
    /// <summary>A code of the server in the words of /strings: a few for a button, a sentence for a message.</summary>
    public static class Refusals
    {
        private const string Sentence = "refused.";

        public static string Short(MenuDesk desk, string code) => desk.Words.Text(desk.Words.HasText(TextIds.Short + code) ? TextIds.Short + code : TextIds.CannotNow);

        public static string Long(MenuDesk desk, string code, IEnumerable<ItemCount>? missing = null)
        {
            var text = desk.Words.HasText(Sentence + code) ? desk.Words.Text(Sentence + code) : desk.Words.Text(TextIds.CannotNow);
            var things = missing?.Where(m => m.Count > 0).Select(m => Amount(desk, m.Item, m.Count)).ToArray();
            return things == null || things.Length == 0 ? text : text + "\n" + desk.Words.Text(TextIds.MissingOf, ("things", string.Join(", ", things)));
        }

        /// <summary>Such as "3 x Break Stone".</summary>
        public static string Amount(MenuDesk desk, string item, long count) =>
            desk.Words.Text(TextIds.Amount, ("count", Written.Number(count)), ("thing", Things.Name(desk.Words, item)));
    }
}
