using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Net.Tests;

namespace Game.Town.Tests
{
    /// <summary>Crafting as the real server does it, in small.</summary>
    public sealed class ForgeCalls
    {
        private readonly FakePlayer _player;
        private int _mark;

        public ForgeCalls(FakePlayer player)
        {
            _player = player;
            player.Wallet["enhance_small"] = 25;
            Recipes = new List<RecipeLook>
            {
                Recipe("craft_worn_clapper_spear", "eq_worn_clapper_spear", 3, 1, true, ("enhance_small", 10), ("gold", 5000)),
                Recipe("craft_storm_glass", "eq_storm_glass", 5, 6, false, ("enhance_small", 80), ("gold", 90_000)),
            };
            player.Server
                .Read("IEquipmentService/GetRecipes", () => new GetRecipesReply { Recipes = Recipes.Select(Now).ToArray() })
                .Read<CraftRequest, CraftPreview>("IEquipmentService/GetCraftPreview", Preview)
                .Change<CraftRequest, CraftReply>("IEquipmentService/Craft", Craft);
        }

        public List<RecipeLook> Recipes { get; }
        public int ToMail { get; set; }

        /// <summary>Something is new: what a player saw before does not count any more.</summary>
        public void Changed() => _mark++;

        private static RecipeLook Recipe(string id, string makes, int stars, int chapter, bool open, params (string, long)[] price) => new RecipeLook
        {
            Recipe = id,
            Makes = makes,
            Stars = stars,
            AfterChapter = chapter,
            Open = open,
            Numbers = new ItemNumbersInfo { Hp = 120, Atk = 340, Def = 0 },
            Price = price.Select(p => new NeedInfo { Item = p.Item1, Count = p.Item2 }).ToArray(),
        };

        private NeedInfo[] Needs(RecipeLook recipe, int count) => recipe.Price.Select(p =>
        {
            var have = _player.Wallet.GetValueOrDefault(p.Item);
            return new NeedInfo { Item = p.Item, Count = p.Count * count, Have = have, Missing = Math.Max(0, p.Count * count - have) };
        }).ToArray();

        private RecipeLook Now(RecipeLook r)
        {
            r.Price = Needs(r, 1);
            r.Most = r.Open ? (int)r.Price.Min(p => p.Have / p.Count) : 0;
            return r;
        }

        private CraftPreview Preview(CraftRequest r)
        {
            var recipe = Recipes.FirstOrDefault(x => x.Recipe == r.Recipe);
            if (recipe == null) return new CraftPreview { Refused = EquipmentErrorCodes.UnknownRecipe };
            if (!recipe.Open) return new CraftPreview { Refused = EquipmentErrorCodes.ChapterNotWon };
            var price = Needs(recipe, r.Count);
            var missing = price.Where(p => p.Missing > 0).Select(p => new ItemCount { Item = p.Item, Count = p.Missing }).ToArray();
            return new CraftPreview
            {
                Seen = r.Recipe + r.Count + "-" + _mark,
                Refused = missing.Length > 0 ? WalletErrorCodes.NotEnough : null,
                Missing = missing,
                Step = new CraftStep { Makes = recipe.Makes, Count = r.Count, ToMail = Math.Min(ToMail, r.Count), Price = price },
            };
        }

        private CraftReply Craft(CraftRequest r)
        {
            var preview = Preview(r);
            var why = preview.Refused ?? (preview.Seen != r.Seen ? EquipmentErrorCodes.Changed : null);
            if (why != null) throw FakeServer.Refused(why, EquipmentRefused.Trailer, new EquipmentRefused { Missing = preview.Missing, Recipe = Recipes.Where(x => x.Recipe == r.Recipe).Select(Now).FirstOrDefault() });
            var price = preview.Step!.Price.Select(p => new ItemCount { Item = p.Item, Count = p.Count }).ToArray();
            _player.Pay(price);
            _mark++;
            var got = _player.Got(new ItemCount { Item = preview.Step.Makes, Count = r.Count });
            got.Balances = _player.Now(price.Select(p => p.Item));
            return new CraftReply { Step = preview.Step, Received = got };
        }
    }

    public static class ForgePlayer
    {
        public static ForgeCalls WithForge(this FakePlayer player) => new ForgeCalls(player);
    }
}
