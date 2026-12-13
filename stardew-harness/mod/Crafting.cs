using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using StardewValley;
using StardewValley.Inventories;
using StardewValley.Locations;

namespace SdvHarness
{
    /// <summary>Crafting and cooking with the game's own recipes: same ingredient check, consumption and result as the crafting page.</summary>
    public static class Crafting
    {
        static IEnumerable<(CraftingRecipe recipe, bool cooking)> Known(Farmer me)
        {
            foreach (var name in me.craftingRecipes.Keys) yield return (new CraftingRecipe(name, false), false);
            foreach (var name in me.cookingRecipes.Keys) yield return (new CraftingRecipe(name, true), true);
        }

        static bool AtKitchen(Farmer me) => me.currentLocation is FarmHouse fh && fh.upgradeLevel >= 1 || me.currentLocation is IslandFarmHouse;

        static string Ingredients(CraftingRecipe r) =>
            string.Join(", ", r.recipeList.Select(kv => $"{kv.Value} x {(int.TryParse(kv.Key, out int cat) && cat < 0 ? "any " + Util.CategoryName(new StardewValley.Object("0", 1) { Category = cat }) : ItemRegistry.GetDataOrErrorItem(kv.Key).DisplayName)}"));

        public static JObject List()
        {
            var me = Game1.player;
            var arr = new JArray();
            foreach (var (r, cooking) in Known(me))
                arr.Add(new JObject { ["name"] = r.DisplayName, ["cooking"] = cooking, ["needs"] = Ingredients(r), ["can_make_now"] = r.doesFarmerHaveIngredientsInInventory(Fridge(me)) });
            return new JObject { ["recipes"] = arr, ["note"] = "cooking needs a kitchen (upgraded farmhouse); crafting works anywhere" };
        }

        /// <summary>For sdv_state: what I could make right now, so crafting isn't forgotten.</summary>
        public static JObject Summary(Farmer me)
        {
            var known = Known(me).ToList();
            var now = known.Where(k => (!k.cooking || AtKitchen(me)) && k.recipe.doesFarmerHaveIngredientsInInventory(Fridge(me))).Select(k => k.recipe.DisplayName).Distinct().ToList();
            return new JObject
            {
                ["can_make_now"] = new JArray(now),
                ["recipes_known"] = known.Count,
                ["how"] = "sdv_craft item=<name> makes it; sdv_craft with no item lists every recipe and what it needs. Place things (chests, scarecrows, sprinklers) with sdv_use.",
            };
        }

        static IList<Item> Fridge(Farmer me)
        {
            if (me.currentLocation is FarmHouse fh && fh.fridge.Value != null) return fh.fridge.Value.Items;
            return null;
        }

        public static JObject Craft(string name, int count)
        {
            var me = Game1.player;
            if (string.IsNullOrWhiteSpace(name)) return List();
            string q = Util.Norm(name);
            var found = Known(me).FirstOrDefault(k => Util.Norm(k.recipe.DisplayName) == q || Util.Norm(k.recipe.name) == q);
            if (found.recipe == null) found = Known(me).FirstOrDefault(k => Util.Norm(k.recipe.DisplayName).Contains(q));
            if (found.recipe == null) return new JObject { ["result"] = "failed", ["detail"] = $"you don't know a recipe called '{name}'", ["known"] = new JArray(Known(me).Select(k => k.recipe.DisplayName)) };
            var r = found.recipe;
            if (found.cooking && !AtKitchen(me)) return new JObject { ["result"] = "failed", ["detail"] = "cooking needs a kitchen: be inside an upgraded farmhouse" };
            var extra = new List<IInventory>();
            if (me.currentLocation is FarmHouse fh && fh.fridge.Value != null) extra.Add(fh.fridge.Value.Items);
            int made = 0;
            var items = new JArray();
            for (int i = 0; i < count; i++)
            {
                if (!r.doesFarmerHaveIngredientsInInventory(Fridge(me))) break;
                var item = r.createItem();
                if (!me.couldInventoryAcceptThisItem(item)) return Out(made, r, "inventory is full");
                r.consumeIngredients(extra);
                me.addItemToInventoryBool(item);
                if (found.cooking) { me.cookedRecipe(item.ItemId); Game1.stats.checkForCookingAchievements(); }
                else { Game1.stats.checkForCraftingAchievements(); if (me.craftingRecipes.ContainsKey(r.name)) me.craftingRecipes[r.name] += r.numberProducedPerCraft; }
                made++;
            }
            Game1.playSound(found.cooking ? "smallSelect" : "coin");
            return Out(made, r, made < count ? "ran out of ingredients (needs " + Ingredients(r) + ")" : null);
        }

        static JObject Out(int made, CraftingRecipe r, string why)
        {
            var o = new JObject { ["result"] = made > 0 ? "crafted" : "failed", ["item"] = r.DisplayName, ["count"] = made, ["status"] = State.Brief() };
            if (why != null) o["detail"] = why;
            return o;
        }
    }
}
