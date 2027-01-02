using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.ShopScreens;
using Game.UiKit;

namespace Game.Town
{
    /// <summary>What can be made, as the server lists it. A tap opens one with its price; nothing is made from the list.</summary>
    public sealed class ForgePage : MenuPage
    {
        private const float First = 858;
        private LongList _list = Under(0);
        private float _larger;

        private static LongList Under(float larger) => new LongList("Recipe", 1, new Box(60, First + larger, 960, 150), 0, 166);

        /// <summary>With a few recipes, and no banner under them, one sees more of the smithy: so much that a seventh of the glass stays free (T-280).</summary>
        private float Larger() => _recipes == null || _recipes.Length == 0 || MenuFrame.LeadPlace(Desk, LeadsTo!) != null ? 0
            : Math.Max(0, Math.Min(600, MenuFrame.Under(Desk, this, First + 166 * _recipes.Length) - Desk.GlassHigh / 7));
        private RecipeLook[]? _recipes;

        public override string? Title => Desk.Words.Text(TextIds.Forge);
        public override string? LeadsTo => TownPlaces.Alchemist;

        public override IEnumerable<Element> Parts()
        {
            if (Larger() is var larger && larger != _larger) (_larger, _list) = (larger, Under(larger));
            yield return Make.Part("Smithy/Frame", "panel", "top", 50, 492, 980, 340 + larger);
            yield return Make.Part("Smithy", "art", "top", 60, 502, 960, 320 + larger, e =>
            {
                e.Art = "banner_tools";
                if (larger > 0) e.Form = "cover";
            });
            if (_recipes == null)
            {
                for (var i = 0; i < 4; i++) yield return Make.Part("Coming " + i, "list-row", "list", 60, First + 166 * i, 960, 150, e => (e.Text, e.State) = ("", State.Loading));
                yield break;
            }
            if (_recipes.Length == 0) yield return Make.Part("None", "empty-state", "list", 160, First + 100, 760, 460, e => (e.Icon, e.Text2) = ("blade", Desk.Words.Text(TextIds.NoRecipes)));
            foreach (var e in _list.Parts(_recipes.Length, Row, Pushed)) yield return e;
        }

        private Element Row(int index)
        {
            var words = Desk.Words;
            var recipe = _recipes![index];
            var e = new Element
            {
                Part = "list-row",
                Means = recipe.Makes,
                Form = "words",
                Art = Things.OwnPicture(recipe.Makes),
                Icon = Things.Icon(recipe.Makes),
                Text = Things.Name(words, recipe.Makes),
                Text2 = words.Text(TextIds.Stars, ("stars", recipe.Stars)),
                Text3 = !recipe.Open ? words.Text(TextIds.AfterChapter, ("chapter", recipe.AfterChapter)) : recipe.Most > 0 ? words.Text(TextIds.Most, ("count", recipe.Most)) : words.Text(TextIds.Lacks),
            };
            if (recipe.Most == 0) e.Tint = "off";
            return e;
        }

        public override async Task LoadAsync()
        {
            _recipes = (await Desk.Server.Service<IEquipmentService>().GetRecipes()).Recipes;
            Show();
        }

        public override void Tapped(string id)
        {
            if (_recipes != null && _list.IndexOf(id) is { } index && index < _recipes.Length) Desk.Open(new CraftPopUp(_recipes[index]));
        }

        public override void Tick(float milliseconds)
        {
            if (_recipes == null) return;
            foreach (var e in _list.Walked(Pushed)) Change(e);
        }
    }

    /// <summary>
    /// One recipe: what comes, what it takes of what the player has, how many. All of it is the preview of the server, and its mark goes
    /// back with the step, so nothing is made that the player did not see.
    /// </summary>
    internal sealed class CraftPopUp : MenuPopUp
    {
        /// <summary>In the words of the pages of the units.</summary>
        private const string Hp = "units.hp", Atk = "units.atk", Def = "units.def";

        private RecipeLook _recipe;
        private int _count = 1, _asked;
        private CraftPreview? _preview;

        /// <summary>The price that the player could read last for this count, and what came for it. Null: nothing yet for it.</summary>
        private (string Makes, NeedInfo[] Price)? _read;

        public override string? Target => _count.ToString();

        public CraftPopUp(RecipeLook recipe) => (_recipe, _read) = (recipe, (recipe.Makes, recipe.Price));

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var numbers = _recipe.Numbers;
            yield return Make.Part("Box", "pop-up", "middle", 60, 560, 960, 1120, e => e.Text = Things.Name(words, _recipe.Makes));
            yield return Make.Part("Thing/Glow", "art", "middle", 110, 680, 290, 290, e => (e.Art, e.Tint) = ("grow_glow", "lost"));
            yield return Make.Part("Thing", "art", "middle", 120, 690, 270, 270, e => (e.Art, e.Tint) = Things.Picture(_recipe.Makes));
            yield return Make.Part("Stars", "star-row", "middle", 430, 712, 260, 56, e => (e.Count, e.Max) = (_recipe.Stars, 5));
            var values = new[] { (Hp, (long)numbers.Hp), (Atk, (long)numbers.Atk), (Def, (long)numbers.Def) };
            for (var i = 0; i < values.Length; i++)
            {
                yield return Make.Text("Value/" + i + "/Name", "middle", 434 + 180 * i, 800, 160, 48, words.Text(values[i].Item1), "label");
                yield return Make.Text("Value/" + i, "middle", 434 + 180 * i, 850, 170, 70, Written.Number(values[i].Item2), "numberBig");
            }
            var price = _preview?.Step?.Price ?? _recipe.Price;
            var step = Math.Min(72, 210f / Math.Max(1, price.Length));
            for (var i = 0; i < price.Length; i++)
            {
                var (row, need, y) = (i, price[i], 984 + step * i);
                yield return Make.Part("Need/" + row, "art", "middle", 130, y, step - 12, step - 12, e => (e.Art, e.Tint) = Things.Picture(need.Item));
                yield return Make.Text("Need/" + row + "/Words", "middle", 130 + step, y + (step - 12) / 2 - 28, 760, 56, words.Text(TextIds.NeedLine, ("name", Things.Name(words, need.Item)), ("have", Written.Number(need.Have)), ("need", Written.Number(need.Count))), need.Missing > 0 ? "quiet" : "body");
            }
            if (_recipe.Most > 1)
            {
                yield return Make.Part("Fewer", "icon-button", "middle", 262, 1206, 124, 124, e => Dull(e, "minus", _count <= 1));
                yield return Make.Part("Count", "name-plate", "middle", 406, 1228, 268, 80, e => (e.Text, e.Role) = (Written.Number(_count), "numberBig"));
                yield return Make.Part("MorePieces", "icon-button", "middle", 694, 1206, 124, 124, e => Dull(e, "plus", _count >= _recipe.Most));
            }
            var note = _preview?.Refused is { } why ? why == EquipmentErrorCodes.ChapterNotWon ? words.Text(TextIds.AfterChapter, ("chapter", _recipe.AfterChapter)) : ShopWords.Why(words, why)
                : _preview?.Step is { ToMail: > 0 } made ? words.Text(TextIds.ToMail, ("count", made.ToMail)) : null;
            yield return Make.Text("Note", "middle", 110, 1364, 860, 120, note, "quiet", "center", true);
            yield return Make.Part("Close", "second-button", "middle", 110, 1510, 410, 130, e => e.Text = words.Text(Menu.TextIds.Close));
            yield return Make.Part("Craft", "main-button", "middle", 560, 1510, 410, 130, e =>
            {
                e.Text = words.Text(TextIds.Craft);
                if (_preview == null) e.State = State.Loading;
                else if (_preview.Refused != null) e.Tint = "off"; // it still answers: a tap says why
            });
        }

        private static void Dull(Element e, string icon, bool dull)
        {
            e.Icon = icon;
            if (dull) e.Tint = "off";
        }

        /// <summary>Only the answer to the last question counts: fingers are faster than the network.</summary>
        public override async Task LoadAsync()
        {
            var mine = ++_asked;
            var preview = await Desk.Server.Service<IEquipmentService>().GetCraftPreview(new CraftRequest { RequestId = Guid.NewGuid(), Recipe = _recipe.Recipe, Count = _count });
            if (mine != _asked || !Stands) return;
            _preview = preview;
            if (preview.Step is { } step)
            {
                // The app can ask again while the player looks at it. He never pays another price than the one that he has read.
                var changed = _read is { } read && !(read.Makes == step.Makes && read.Price.Length == step.Price.Length && read.Price.Zip(step.Price, (a, b) => a.Item == b.Item && a.Count == b.Count).All(same => same));
                _read = (step.Makes, step.Price);
                if (changed) Desk.Say(EquipmentErrorCodes.Changed);
            }
            Show();
        }

        public override void Tapped(string id)
        {
            if (Desk.Busy) return; // it is being made: what comes of it is said here
            if (id == "Close") Desk.Close(this);
            else if (id == "Fewer") Choose(_count - 1);
            else if (id == "MorePieces") Choose(_count + 1);
            else if (id == "Craft" && _preview is { } preview)
            {
                if (preview.Refused != null) Desk.Say(preview.Refused);
                else Craft(preview.Seen);
            }
        }

        private void Choose(int count)
        {
            count = Math.Max(1, Math.Min(_recipe.Most, count));
            if (count == _count) return;
            _count = count;
            Ask();
        }

        /// <summary>Until the answer is there nothing can be made: what stands there is of before.</summary>
        private void Ask()
        {
            (_preview, _read) = (null, null);
            Show();
            Desk.Load(this);
        }

        private void Craft(string seen) => _ = Desk.ChangeAsync(new CraftRequest { RequestId = Guid.NewGuid(), Seen = seen, Recipe = _recipe.Recipe, Count = _count }, (s, r) => s.Service<IEquipmentService>().Craft(r), reply =>
        {
            Desk.Fly(reply.Received, "Thing");
            Desk.Close(this);
            Desk.Player.Take(reply.Received);
            if (Desk.Page is { } page) Desk.Load(page);
        }, refusal =>
        {
            if (EquipmentRefused.Of(refusal)?.Recipe is { } now)
            {
                _recipe = now;
                _count = Math.Max(1, Math.Min(_recipe.Most, _count));
                Ask();
            }
            else Desk.Close(this);
            if (Desk.Page is { } page) Desk.Load(page);
            return false; // the frame says why
        });
    }
}
