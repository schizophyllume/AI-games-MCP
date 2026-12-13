using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using StardewValley;
using StardewValley.Locations;
using StardewValley.TerrainFeatures;
using SObject = StardewValley.Object;

namespace SdvHarness
{
    /// <summary>The whole farm at a glance (farm, greenhouse, barns, coops, sheds, cabins): what needs doing today.</summary>
    public static class FarmReport
    {
        public static JObject Get()
        {
            var me = Game1.player;
            var farm = Game1.getFarm();
            var places = new List<GameLocation> { farm };
            foreach (var b in farm.buildings) { var i = b.GetIndoors(); if (i != null) places.Add(i); }
            var gh = Game1.getLocationFromName("Greenhouse");
            if (gh != null && !places.Contains(gh)) places.Add(gh);

            var areas = new JArray();
            int readyTotal = 0, thirstyTotal = 0;
            foreach (var loc in places)
            {
                var ready = new List<Point>(); var thirsty = new List<Point>(); var growing = new Dictionary<string, (List<Point> tiles, SortedDictionary<int, int> days)>(); int dead = 0, emptySoil = 0;
                foreach (var kv in loc.terrainFeatures.Pairs)
                {
                    if (!(kv.Value is HoeDirt d)) continue;
                    var p = new Point((int)kv.Key.X, (int)kv.Key.Y);
                    if (d.crop == null) { emptySoil++; continue; }
                    if (d.crop.dead.Value) { dead++; continue; }
                    if (d.readyForHarvest()) ready.Add(p);
                    else
                    {
                        string n = World.CropName(d.crop); int days = World.DaysLeft(d.crop);
                        if (!growing.TryGetValue(n, out var g)) growing[n] = g = (new List<Point>(), new SortedDictionary<int, int>());
                        g.tiles.Add(p);
                        g.days[days] = g.days.TryGetValue(days, out int dc) ? dc + 1 : 1;
                    }
                    if (d.needsWatering() && !d.isWatered() && !d.readyForHarvest()) thirsty.Add(p);
                }
                foreach (var pot in loc.objects.Values.OfType<StardewValley.Objects.IndoorPot>())
                    if (pot.hoeDirt.Value?.crop != null && pot.hoeDirt.Value.readyForHarvest()) ready.Add(new Point((int)pot.TileLocation.X, (int)pot.TileLocation.Y));
                var machinesReady = new JArray(); int working = 0;
                var produce = new JArray();
                foreach (var kv in loc.objects.Pairs)
                {
                    var o = kv.Value;
                    if (o.bigCraftable.Value && o.readyForHarvest.Value && o.heldObject.Value != null)
                        machinesReady.Add($"{o.DisplayName}: {o.heldObject.Value.DisplayName} at [{(int)kv.Key.X},{(int)kv.Key.Y}]");
                    else if (o.bigCraftable.Value && o.heldObject.Value != null) working++;
                    else if (loc is AnimalHouse && o.IsSpawnedObject) produce.Add($"{o.DisplayName} at [{(int)kv.Key.X},{(int)kv.Key.Y}]");
                }
                var a = new JObject { ["location"] = Util.LocLabel(loc) };
                if (ready.Count > 0) a["crops_ready"] = new JObject { ["count"] = ready.Count, ["tiles"] = new JArray(ready.Take(12).Select(Util.P)) };
                if (thirsty.Count > 0) a["crops_need_water"] = new JObject { ["count"] = thirsty.Count, ["tiles"] = new JArray(thirsty.Take(12).Select(Util.P)) };
                if (growing.Count > 0)
                {
                    var gj = new JObject();
                    foreach (var kv in growing) gj[kv.Key] = new JObject { ["count"] = kv.Value.tiles.Count, ["ready_in"] = World.ReadyIn(kv.Value.days), ["tiles"] = new JArray(kv.Value.tiles.Take(10).Select(Util.P)) };
                    a["growing"] = gj;
                }
                if (dead > 0) a["dead_crops"] = dead;
                if (emptySoil > 0) a["empty_tilled_soil"] = emptySoil;
                if (machinesReady.Count > 0) a["machines_ready"] = machinesReady;
                if (working > 0) a["machines_working"] = working;
                if (produce.Count > 0) a["animal_products_on_floor"] = produce;
                var animals = loc.animals.Values.ToList();
                if (animals.Count > 0)
                {
                    a["animals"] = animals.Count;
                    var unpet = animals.Where(x => !x.wasPet.Value).Select(x => x.displayName).ToList();
                    if (unpet.Count > 0) a["not_petted_today"] = new JArray(unpet);
                    var milk = animals.Where(x => x.currentProduce.Value != null && x.GetHarvestType() != StardewValley.GameData.FarmAnimals.FarmAnimalHarvestType.DropOvernight).Select(x => x.displayName).ToList();
                    if (milk.Count > 0) a["ready_to_milk_or_shear"] = new JArray(milk);
                }
                readyTotal += ready.Count; thirstyTotal += thirsty.Count;
                if (a.Count > 1 || loc == farm) areas.Add(a);
            }

            var o2 = new JObject
            {
                ["summary"] = $"{readyTotal} crops ready, {thirstyTotal} need water" + (Game1.IsRainingHere(farm) ? " (it's raining: no watering needed outside)" : ""),
                ["areas"] = areas,
            };
            var bin = farm.getShippingBin(me);
            if (bin.Count(i => i != null) > 0)
                o2["shipping_bin"] = new JObject
                {
                    ["items"] = new JArray(bin.Where(i => i != null).Select(i => $"{i.Stack} x {i.DisplayName}")),
                    ["value"] = bin.Where(i => i is SObject).Sum(i => ((SObject)i).sellToStorePrice() * i.Stack),
                };
            int weeds = 0, stones = 0, twigs = 0;
            foreach (var o in farm.objects.Values) { if (o.IsWeeds()) weeds++; else if (o.IsBreakableStone()) stones++; else if (o.IsTwig()) twigs++; }
            o2["farm_debris"] = new JObject { ["weeds"] = weeds, ["stones"] = stones, ["twigs"] = twigs, ["big_stumps_logs_boulders"] = farm.resourceClumps.Count };
            if (me.mailbox.Count > 0) o2["mail"] = $"{me.mailbox.Count} unread letter(s): sdv_goto place=mailbox, then sdv_interact (it faces the mailbox at {Util.PS(me.getMailboxPosition())})";
            o2["status"] = State.Brief();
            return o2;
        }
    }
}
