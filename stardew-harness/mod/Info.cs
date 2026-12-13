using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using StardewValley;
using StardewValley.ItemTypeDefinitions;
using SObject = StardewValley.Object;

namespace SdvHarness
{
    /// <summary>Looks things up in the game's own data: villagers (birthday, gift tastes), items, crops (seasons, growth days).</summary>
    public static class Info
    {
        public static JObject Get(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return new JObject { ["error"] = "query: a villager, item, crop or seed name, or 'villagers'" };
            if (Util.Norm(query) == "villagers" || Util.Norm(query) == "people") return Villagers();
            var o = new JObject { ["query"] = query };
            var npc = Util.FindNpc(query, out var where);
            if (npc != null && npc.IsVillager) o["villager"] = Villager(npc, where);
            var item = FindItem(query);
            if (item != null)
            {
                o["item"] = ItemInfo(item);
                var crop = CropFor(item);
                if (crop != null) o["crop"] = crop;
            }
            if (o.Count == 1) o["error"] = $"nothing called '{query}' (try an exact villager, item, crop or seed name)";
            return o;
        }

        static JObject Villager(NPC n, GameLocation where)
        {
            var me = Game1.player;
            // Where they are is for the AI to find out; it only gets what it has seen itself.
            var o = new JObject { ["name"] = n.displayName, ["seen"] = Sightings.LastSeen(n) };
            if (n.Birthday_Season != null) o["birthday"] = $"{n.Birthday_Season} {n.Birthday_Day}";
            if (me.friendshipData.TryGetValue(n.Name, out var f))
            {
                o["hearts"] = f.Points / 250;
                o["talked_today"] = f.TalkedToToday;
                o["gifts_this_week"] = f.GiftsThisWeek;
                o["gifted_today"] = f.GiftsToday > 0;
                if (f.IsDating()) o["dating"] = true;
                if (f.IsMarried()) o["married"] = true;
            }
            else o["met"] = false;
            if (Game1.NPCGiftTastes.TryGetValue(n.Name, out var tastes))
            {
                // Their own favourites by name (universal tastes and categories are left to the per-item verdict below).
                var parts = tastes.Split('/');
                var g = new JObject();
                foreach (var (label, idx) in new[] { ("loves", 1), ("likes", 3) })
                {
                    if (idx >= parts.Length) continue;
                    var names = parts[idx].Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(id => !id.StartsWith("-")).Select(IdName).Where(x => x != null).Distinct().Take(20).ToList();
                    if (names.Count > 0) g[label] = new JArray(names);
                }
                o["favourites"] = g;
            }
            // The game's own verdict (universal and personal tastes combined) on what I carry.
            var verdicts = new JObject();
            foreach (var it in me.Items.Where(i => i is StardewValley.Object so && so.canBeGivenAsGift()).Distinct())
            {
                string v;
                try { v = n.getGiftTasteForThisItem(it) switch { NPC.gift_taste_love => "love", NPC.gift_taste_like => "like", NPC.gift_taste_dislike => "dislike", NPC.gift_taste_hate => "hate", NPC.gift_taste_stardroptea => "love", _ => "neutral" }; }
                catch { continue; }
                verdicts[it.DisplayName] = v;
            }
            if (verdicts.Count > 0) o["my_items_as_gifts"] = verdicts;
            o["gift_rules"] = "2 gifts a week max, 1 a day; birthday gifts count 8x. Talk daily too.";
            return o;
        }

        static JObject Villagers()
        {
            var me = Game1.player;
            var list = new JArray();
            var seen = new HashSet<string>();
            foreach (var l in Util.AllLocations())
                foreach (var n in l.characters)
                {
                    if (!n.IsVillager || !n.CanSocialize || !seen.Add(n.Name)) continue;
                    var o = new JObject { ["name"] = n.displayName };
                    if (me.friendshipData.TryGetValue(n.Name, out var f))
                    {
                        o["hearts"] = f.Points / 250;
                        if (f.TalkedToToday) o["talked_today"] = true;
                        if (f.GiftsToday > 0) o["gifted_today"] = true;
                    }
                    else o["met"] = false;
                    if (n.isBirthday()) o["birthday"] = "TODAY";
                    o["seen"] = Sightings.LastSeen(n);
                    list.Add(o);
                }
            return new JObject { ["villagers"] = new JArray(list.OrderBy(x => x["met"] != null ? 0 : 1).ThenBy(x => (string)x["name"])), ["hint"] = "sdv_info <name> for birthday and gift tastes. Where people are is yours to find out: they keep daily schedules (worth noting down with sdv_note)." };
        }

        static string IdName(string id)
        {
            if (int.TryParse(id, out int cat) && cat < 0) return "category: " + Util.CategoryName(new SObject("0", 1) { Category = cat });
            var d = ItemRegistry.GetData("(O)" + id) ?? ItemRegistry.GetData(id);
            return d?.DisplayName;
        }

        public static ParsedItemData FindItem(string q)
        {
            string n = Util.Norm(q);
            ParsedItemData partial = null;
            foreach (var type in ItemRegistry.ItemTypes)
            {
                if (type.Identifier != "(O)" && type.Identifier != "(BC)" && type.Identifier != "(T)" && type.Identifier != "(W)") continue;
                foreach (var id in type.GetAllIds())
                {
                    var d = ItemRegistry.GetData(type.Identifier + id);
                    if (d == null) continue;
                    string dn = Util.Norm(d.DisplayName);
                    if (dn == n) return d;
                    if (partial == null && dn.Contains(n) && n.Length >= 4) partial = d;
                }
            }
            return partial;
        }

        static JObject ItemInfo(ParsedItemData d)
        {
            var o = new JObject { ["name"] = d.DisplayName, ["id"] = d.QualifiedItemId, ["description"] = d.Description };
            var it = ItemRegistry.Create(d.QualifiedItemId);
            if (it is SObject so)
            {
                o["sells_for"] = so.sellToStorePrice();
                o["category"] = Util.CategoryName(so);
                if (so.Edibility != -300 && so.Edibility > 0) o["edible"] = $"+{so.staminaRecoveredOnConsumption()} energy, +{so.healthRecoveredOnConsumption()} health";
            }
            return o;
        }

        static JObject CropFor(ParsedItemData d)
        {
            string id = d.ItemId;
            // As a seed:
            if (Game1.cropData.TryGetValue(id, out var c)) return CropJson(c, id);
            // As a harvest:
            foreach (var kv in Game1.cropData)
                if (kv.Value.HarvestItemId == id) return CropJson(kv.Value, kv.Key);
            return null;
        }

        static JObject CropJson(StardewValley.GameData.Crops.CropData c, string seedId)
        {
            var o = new JObject
            {
                ["seed"] = ItemRegistry.GetData("(O)" + seedId)?.DisplayName,
                ["harvest"] = ItemRegistry.GetData("(O)" + c.HarvestItemId)?.DisplayName,
                ["seasons"] = new JArray(c.Seasons.Select(s => s.ToString().ToLowerInvariant())),
                ["days_to_grow"] = c.DaysInPhase.Sum(),
            };
            if (c.RegrowDays > 0) o["regrows_every_days"] = c.RegrowDays;
            if (c.IsRaised) o["trellis"] = "grows on a trellis: you can't walk through it";
            if (c.NeedsWatering) o["needs_water"] = "every day";
            return o;
        }
    }
}
