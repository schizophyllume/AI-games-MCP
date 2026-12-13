using System;
using System.Collections.Generic;
using System.Linq;
using System.Collections;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using StardewValley;
using StardewValley.Tools;
using SObject = StardewValley.Object;

namespace SdvHarness
{
    public static class Util
    {
        public static readonly string[] DirNames = { "up", "right", "down", "left" };
        public static readonly Point[] DirOffsets = { new Point(0, -1), new Point(1, 0), new Point(0, 1), new Point(-1, 0) };

        public static string Dir(int d) => d >= 0 && d < 4 ? DirNames[d] : "?";

        public static int ParseDir(string s)
        {
            if (string.IsNullOrEmpty(s)) return -1;
            switch (s.ToLowerInvariant())
            {
                case "up": case "north": case "n": case "0": return 0;
                case "right": case "east": case "e": case "1": return 1;
                case "down": case "south": case "s": case "2": return 2;
                case "left": case "west": case "w": case "3": return 3;
            }
            return -1;
        }

        /// <summary>Direction from a tile to an adjacent (or any) tile, by the bigger axis.</summary>
        public static int DirTo(Point from, Point to)
        {
            int dx = to.X - from.X, dy = to.Y - from.Y;
            if (Math.Abs(dx) > Math.Abs(dy)) return dx > 0 ? 1 : 3;
            return dy > 0 ? 2 : 0;
        }

        public static JArray P(Point p) => new JArray(p.X, p.Y);
        public static string PS(Point p) => $"[{p.X},{p.Y}]";
        public static JArray P(Vector2 v) => new JArray((int)v.X, (int)v.Y);

        public static int Dist(Point a, Point b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

        public static Point? ParsePoint(JToken t)
        {
            if (t is JArray a && a.Count >= 2) return new Point((int)a[0], (int)a[1]);
            return null;
        }

        public static string Time(int t)
        {
            int h = t / 100 % 24, m = t % 100;
            string ap = h >= 12 ? "pm" : "am";
            int h12 = h % 12 == 0 ? 12 : h % 12;
            return $"{h12}:{m:00} {ap}" + (t >= 2400 ? " (next day)" : "");
        }

        public static string Norm(string s) => new string((s ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

        public static JObject Item(Item it, int? slot = null)
        {
            if (it == null) return null;
            var o = new JObject { ["name"] = it.DisplayName };
            if (slot.HasValue) o["slot"] = slot.Value;
            if (it.Stack > 1) o["stack"] = it.Stack;
            if (it.Quality > 0) o["quality"] = it.Quality == 1 ? "silver" : it.Quality == 2 ? "gold" : "iridium";
            if (it is Tool tool)
            {
                o["kind"] = "tool";
                if (tool.UpgradeLevel > 0 && !(tool is MeleeWeapon)) o["level"] = tool.UpgradeLevel;
                if (tool is WateringCan can) o["water"] = $"{can.WaterLeft}/{can.waterCanMax}";
                if (tool is MeleeWeapon mw) o["kind"] = mw.isScythe() ? "tool (scythe: cuts grass/weeds, harvests wheat etc.)" : "weapon";
                if (tool is FishingRod) o["kind"] = "fishing rod";
            }
            else if (it is SObject obj)
            {
                o["kind"] = obj.bigCraftable.Value ? "placeable machine/furniture" : CategoryName(obj);
                if (obj.Edibility != -300 && obj.Edibility > 0 && !obj.bigCraftable.Value) o["edible"] = $"+{obj.staminaRecoveredOnConsumption()} energy, +{obj.healthRecoveredOnConsumption()} health";
                int price = obj.sellToStorePrice();
                if (price > 0) o["sells_for"] = price;
            }
            else o["kind"] = it.TypeDefinitionId switch { "(H)" => "hat", "(B)" => "boots", "(S)" => "shirt", "(P)" => "pants", "(F)" => "furniture", "(TR)" => "trinket", _ => it.Category < 0 ? CategoryName(it) : "item" };
            return o;
        }

        public static string CategoryName(Item it)
        {
            if (it is SObject o && o.IsTapper()) return "tapper";
            switch (it.Category)
            {
                case SObject.SeedsCategory: return "seeds";
                case SObject.VegetableCategory: return "vegetable";
                case SObject.FruitsCategory: return "fruit";
                case SObject.flowersCategory: return "flower";
                case SObject.FishCategory: return "fish";
                case SObject.EggCategory: return "egg";
                case SObject.MilkCategory: return "milk";
                case SObject.CookingCategory: return "cooked dish";
                case SObject.CraftingCategory: return "crafting item";
                case SObject.BigCraftableCategory: return "machine";
                case SObject.mineralsCategory: return "mineral";
                case SObject.GemCategory: return "gem";
                case SObject.metalResources: return "metal/ore";
                case SObject.buildingResources: return "building material";
                case SObject.fertilizerCategory: return "fertilizer";
                case SObject.junkCategory: return "trash";
                case SObject.baitCategory: return "bait";
                case SObject.tackleCategory: return "tackle";
                case SObject.sellAtFishShopCategory: return "fishing bits";
                case SObject.monsterLootCategory: return "monster loot";
                case SObject.artisanGoodsCategory: return "artisan good";
                case SObject.syrupCategory: return "syrup";
                case SObject.ingredientsCategory: return "ingredient";
                case SObject.GreensCategory: return "forage greens";
                case SObject.furnitureCategory: return "furniture";
                case SObject.ringCategory: return "ring";
                case SObject.litterCategory: return "litter";
            }
            if (it is SObject so && so.Type == "Arch") return "artifact";
            if (it is SObject so2 && so2.Type == "Basic" && so2.Category == 0) return "item";
            return "item";
        }

        /// <summary>Find an inventory slot by item name (exact, then partial), or by slot number.</summary>
        public static int FindSlot(Farmer who, string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return -1;
            if (int.TryParse(query, out int n) && n >= 0 && n < who.Items.Count) return n;
            string q = Norm(query);
            var items = who.Items;
            for (int i = 0; i < items.Count; i++)
                if (items[i] != null && (Norm(items[i].DisplayName) == q || Norm(items[i].Name) == q)) return i;
            // generic tool words
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                if (it == null) continue;
                if (q == "scythe" && it is MeleeWeapon mw && mw.isScythe()) return i;
                if (q == "sword" || q == "weapon")
                    if (it is MeleeWeapon w && !w.isScythe()) return i;
                if (q == "can" || q == "wateringcan")
                    if (it is WateringCan) return i;
                if (q == "rod" || q == "fishingrod")
                    if (it is FishingRod) return i;
            }
            for (int i = 0; i < items.Count; i++)
                if (items[i] != null && (Norm(items[i].DisplayName).Contains(q) || Norm(items[i].Name).Contains(q))) return i;
            return -1;
        }

        /// <summary>Make the given slot the held item, the way scrolling the toolbar would (moves it into the toolbar row if needed).</summary>
        public static string Select(Farmer who, int slot)
        {
            if (slot < 0 || slot >= who.Items.Count) return "no such slot";
            if (slot >= 12)
            {
                // Swap into the toolbar row, into an empty spot if there is one, else over the current one.
                int target = -1;
                for (int i = 0; i < 12; i++) if (who.Items[i] == null) { target = i; break; }
                if (target < 0) target = who.CurrentToolIndex;
                var a = who.Items[slot];
                who.Items[slot] = who.Items[target];
                who.Items[target] = a;
                slot = target;
            }
            if (who.netItemStowed.Value) { who.netItemStowed.Set(false); who.UpdateItemStow(); }
            who.CurrentToolIndex = slot;
            if (who.ActiveObject != null) who.showCarrying(); else who.showNotCarrying();
            return null;
        }

        public static JArray Inventory(Farmer who)
        {
            var arr = new JArray();
            for (int i = 0; i < who.Items.Count; i++)
                if (who.Items[i] != null) arr.Add(Item(who.Items[i], i));
            return arr;
        }

        public static string LocName(GameLocation loc)
        {
            if (loc == null) return null;
            return loc.NameOrUniqueName;
        }

        public static string LocDisplay(GameLocation loc)
        {
            if (loc == null) return null;
            try { var d = loc.DisplayName; if (!string.IsNullOrEmpty(d) && d != loc.Name) return d; } catch { }
            return null;
        }

        public static GameLocation FindLocation(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            var loc = Game1.getLocationFromName(name);
            if (loc != null) return loc;
            string q = Norm(name);
            foreach (var l in AllLocations())
                if (Norm(LocLabel(l)) == q) return l;
            foreach (var l in AllLocations())
                if (Norm(l.NameOrUniqueName) == q || Norm(l.Name) == q) return l;
            foreach (var l in AllLocations())
            {
                string d = null;
                try { d = l.DisplayName; } catch { }
                if (d != null && Norm(d) == q) return l;
            }
            return null;
        }

        /// <summary>Every location, including building interiors (cabins, barns, sheds...).</summary>
        public static IEnumerable<GameLocation> AllLocations()
        {
            var seen = new HashSet<GameLocation>();
            foreach (var l in Game1.locations)
            {
                if (l == null || !seen.Add(l)) continue;
                yield return l;
                foreach (var b in l.buildings)
                {
                    var inside = b.GetIndoors();
                    if (inside != null && seen.Add(inside)) yield return inside;
                }
            }
        }

        /// <summary>A friendly name: "your cabin", "Hostie's cabin", "the farmhouse"; else the location name.</summary>
        public static string LocLabel(GameLocation loc)
        {
            if (loc == null) return null;
            if (loc is StardewValley.Locations.Cabin cab)
                return cab.owner == Game1.player ? "your cabin" : (cab.owner?.Name is string n && n.Length > 0 ? n + "'s cabin" : "an empty cabin");
            if (loc is StardewValley.Locations.FarmHouse && !(loc is StardewValley.Locations.Cabin))
                return Game1.player.IsMainPlayer ? "your farmhouse" : Game1.MasterPlayer.Name + "'s farmhouse";
            return loc.NameOrUniqueName;
        }

        public static Farmer FindFarmer(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            string q = Norm(name);
            foreach (var f in Game1.getOnlineFarmers())
                if (Norm(f.Name) == q) return f;
            foreach (var f in Game1.getOnlineFarmers())
                if (Norm(f.Name).Contains(q)) return f;
            return null;
        }

        public static NPC FindNpc(string name, out GameLocation where)
        {
            where = null;
            if (string.IsNullOrEmpty(name)) return null;
            string q = Norm(name);
            // Prefer the current location (the NPC object there is the live one).
            foreach (var c in Game1.currentLocation.characters)
                if (Norm(c.Name) == q || Norm(c.displayName) == q) { where = Game1.currentLocation; return c; }
            foreach (var l in AllLocations())
                foreach (var c in l.characters)
                    if (Norm(c.Name) == q || Norm(c.displayName) == q) { where = l; return c; }
            return null;
        }

        public static string Plural(int n, string word) => n == 1 ? $"1 {word}" : $"{n} {word}s";
    }
}
