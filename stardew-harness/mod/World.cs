using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.Characters;
using StardewValley.Monsters;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;
using SObject = StardewValley.Object;

namespace SdvHarness
{
    /// <summary>Describes a location for the AI: an ASCII map around the player plus a list of the things on it.</summary>
    public static class World
    {
        public const string Legend =
            "@ me, P other player, N villager, M monster, a animal/pet, . open ground, # blocked, ~ water, " +
            "D door/exit (see exits), i interactable (shop counter, mailbox, sign...; see interactables), " +
            "T tree, t young tree/sapling, B bush, R big stump/log/boulder, o stone, w weeds, x twig/branch, f forage, ? artifact/seed spot, " +
            ", tilled soil (dry), ; tilled soil (watered), c crop needing water, v crop (watered), C crop ready to harvest, d dead crop, " +
            "mines: L ladder down, H shaft (drops several levels), U ladder up/exit, E elevator; m machine (working), ! machine with something ready, $ chest or gift box, S shipping bin, h furniture, * other object, \" grass";

        static readonly Dictionary<string, string> InteractableNames = new Dictionary<string, string>
        {
            ["OpenShop"] = "shop counter", ["Buy"] = "shop counter", ["Saloon"] = "Saloon counter (Gus)", ["Carpenter"] = "Carpenter counter (Robin)",
            ["AnimalShop"] = "Animal shop counter (Marnie)", ["Blacksmith"] = "Blacksmith counter (Clint)", ["AdventureShop"] = "Adventurer's Guild counter (Marlon)",
            ["HospitalShop"] = "Clinic counter", ["JojaShop"] = "JojaMart checkout", ["Mailbox"] = "mailbox", ["Billboard"] = "calendar & help-wanted board",
            ["SpecialOrders"] = "special orders board", ["Kitchen"] = "kitchen (cooking)", ["kitchen"] = "kitchen (cooking)", ["DropBox"] = "drop box",
            ["MineElevator"] = "mine elevator", ["Mine"] = "mine ladder", ["NextMineLevel"] = "ladder down", ["ExitMine"] = "ladder up (exit)",
            ["MinecartTransport"] = "minecart", ["Garbage"] = "trash can", ["Forge"] = "forge", ["Tailoring"] = "sewing machine", ["Bookseller"] = "bookseller",
            ["IceCreamStand"] = "ice cream stand", ["ColaMachine"] = "Joja cola machine", ["ClubShop"] = "Casino shop", ["Letter"] = "letter", ["BuyBackpack"] = "backpack upgrade (Pierre)", ["Craft"] = "crafting",
            ["Crib"] = "crib", ["Jukebox"] = "jukebox", ["Arcade_Prairie"] = "arcade machine", ["Arcade_Minecart"] = "arcade machine", ["Notes"] = "notes",
            ["WizardShrine"] = "wizard shrine", ["MagicInk"] = "magic ink spot", ["Theater_BoxOffice"] = "box office", ["QiGemShop"] = "Qi gem shop",
            ["SpiritAltar"] = "spirit altar", ["Yoba"] = "Yoba shrine", ["LumberPile"] = "lumber pile", ["Lamp"] = "lamp", ["Starpoint"] = "telescope",
        };

        public class TileInfo { public char C; public string What; }

        public static string TileAction(GameLocation loc, int x, int y)
        {
            try { return loc.doesTileHaveProperty(x, y, "Action", "Buildings"); } catch { return null; }
        }

        public static string InteractableName(string action)
        {
            if (string.IsNullOrEmpty(action)) return null;
            string head = action.Split(' ')[0];
            if (head.Contains("Warp") || head == "Door" || head == "ConditionalDoor" || head == "None") return null;
            if (InteractableNames.TryGetValue(head, out var n))
            {
                if (head == "OpenShop") return "shop counter (" + action.Split(' ').ElementAtOrDefault(1) + ")";
                return n;
            }
            return null;
        }

        public static bool IsPassable(GameLocation loc, int x, int y)
        {
            var rect = new Rectangle(x * 64 + 1, y * 64 + 1, 62, 62);
            return !loc.isCollidingPosition(rect, Game1.viewport, true, 0, false, Game1.player, pathfinding: true);
        }

        /// <summary>Classify a single tile. Order matters: the most useful fact wins.</summary>
        public static char Classify(GameLocation loc, int x, int y, Dictionary<Point, char> overlay)
        {
            var p = new Point(x, y);
            var v = new Vector2(x, y);
            if (overlay.TryGetValue(p, out char oc)) return oc;
            int mw = loc.Map.Layers[0].LayerWidth, mh = loc.Map.Layers[0].LayerHeight;
            if (x < 0 || y < 0 || x >= mw || y >= mh) return ' ';
            if (loc.objects.TryGetValue(v, out var obj)) return ObjectChar(obj);
            if (loc.terrainFeatures.TryGetValue(v, out var tf))
            {
                switch (tf)
                {
                    case Tree tree: return tree.growthStage.Value >= 5 ? 'T' : 't';
                    case FruitTree ft: return ft.growthStage.Value >= 4 ? 'T' : 't';
                    case HoeDirt dirt:
                        if (dirt.crop != null)
                        {
                            if (dirt.crop.dead.Value) return 'd';
                            if (dirt.readyForHarvest()) return 'C';
                            return dirt.isWatered() ? 'v' : 'c';
                        }
                        return dirt.isWatered() ? ';' : ',';
                    case Grass: return '"';
                }
            }
            if (loc is StardewValley.Locations.MineShaft)
            {
                switch (loc.getTileIndexAt(x, y, "Buildings", "mine"))
                {
                    case 173: return 'L';
                    case 174: return 'H';
                    case 115: return 'U';
                    case 112: return 'E';
                }
            }
            if (loc.isWaterTile(x, y)) return '~';
            string act = TileAction(loc, x, y);
            if (InteractableName(act) != null) return 'i';
            return IsPassable(loc, x, y) ? '.' : '#';
        }

        public static char ObjectChar(SObject obj)
        {
            if (obj is Chest c && (c.playerChest.Value || c.giftbox.Value)) return '$';
            if (obj.IsBreakableStone()) return 'o';
            if (obj.IsWeeds()) return 'w';
            if (obj.IsTwig()) return 'x';
            if (obj.QualifiedItemId == "(O)590" || obj.QualifiedItemId == "(O)SeedSpot") return '?';
            if (obj.isForage() && obj.IsSpawnedObject) return 'f';
            if (obj.IsSpawnedObject) return 'f';
            if (obj.bigCraftable.Value) return obj.readyForHarvest.Value ? '!' : 'm';
            if (obj is Furniture) return 'h';
            return '*';
        }

        /// <summary>Things drawn on top of terrain: characters, doors, exits, buildings.</summary>
        public static Dictionary<Point, char> Overlay(GameLocation loc)
        {
            var o = new Dictionary<Point, char>();
            foreach (var b in loc.buildings)
            {
                var r = new Rectangle(b.tileX.Value, b.tileY.Value, b.tilesWide.Value, b.tilesHigh.Value);
                if (b.buildingType.Value == "Shipping Bin")
                    for (int x = r.Left; x < r.Right; x++) for (int y = r.Top; y < r.Bottom; y++) o[new Point(x, y)] = 'S';
                if (b.HasIndoors()) o[b.getPointForHumanDoor()] = 'D';
            }
            foreach (var rc in loc.resourceClumps)
                for (int x = 0; x < rc.width.Value; x++) for (int y = 0; y < rc.height.Value; y++)
                        o[new Point((int)rc.Tile.X + x, (int)rc.Tile.Y + y)] = 'R';
            foreach (var ltf in loc.largeTerrainFeatures)
                if (ltf is Bush bush)
                {
                    var bb = bush.getBoundingBox();
                    for (int x = bb.Left / 64; x <= (bb.Right - 1) / 64; x++) for (int y = bb.Top / 64; y <= (bb.Bottom - 1) / 64; y++) o[new Point(x, y)] = 'B';
                }
            foreach (var f in loc.furniture)
            {
                if (f.isPassable()) continue; // rugs, and the walkable part of beds
                var bb = f.GetBoundingBox();
                for (int x = bb.Left / 64; x <= (bb.Right - 1) / 64; x++) for (int y = bb.Top / 64; y <= (bb.Bottom - 1) / 64; y++) o[new Point(x, y)] = 'h';
            }
            foreach (var w in loc.warps) if (!w.npcOnly.Value) o[new Point(w.X, w.Y)] = 'D';
            foreach (var d in loc.doors.Keys) o[d] = 'D';
            foreach (var a in loc.animals.Values) o[a.TilePoint] = 'a';
            foreach (var c in loc.characters)
            {
                if (c.IsVillager && !Sightings.OnScreen(c)) continue; // villagers are seen, not tracked
                o[c.TilePoint] = c is Monster ? 'M' : (c is Pet || c is Horse) ? 'a' : 'N';
            }
            foreach (var f in loc.farmers) if (f != Game1.player) o[f.TilePoint] = 'P';
            if (loc == Game1.currentLocation) o[Game1.player.TilePoint] = '@';
            return o;
        }

        /// <summary>The ASCII map: rows top to bottom, each prefixed by its y; a header gives x.</summary>
        public static JObject Map(GameLocation loc, Point center, int radius)
        {
            var overlay = Overlay(loc);
            int w = loc.Map.Layers[0].LayerWidth, h = loc.Map.Layers[0].LayerHeight;
            int x0 = Math.Max(0, center.X - radius), x1 = Math.Min(w - 1, center.X + radius);
            int y0 = Math.Max(0, center.Y - radius), y1 = Math.Min(h - 1, center.Y + radius);
            var rows = new JArray();
            var head = new StringBuilder("x:   ");
            for (int x = x0; x <= x1; x++) head.Append((char)('0' + ((x % 10) + 10) % 10));
            rows.Add(head.ToString());
            for (int y = y0; y <= y1; y++)
            {
                var sb = new StringBuilder();
                sb.Append(y.ToString().PadLeft(3)).Append("  ");
                for (int x = x0; x <= x1; x++) sb.Append(Classify(loc, x, y, overlay));
                rows.Add(sb.ToString().TrimEnd());
            }
            return new JObject
            {
                ["location"] = Util.LocName(loc),
                ["x_range"] = new JArray(x0, x1),
                ["y_range"] = new JArray(y0, y1),
                ["rows"] = rows,
                ["legend"] = Legend,
            };
        }

        /// <summary>Exits out of a location: walk-over warps and doors, merged by destination.</summary>
        public static JArray Exits(GameLocation loc, Point from)
        {
            var arr = new JArray();
            foreach (var e in Nav.ExitsOf(loc).GroupBy(e => e.To).Select(g => g.OrderBy(e => Util.Dist(from, e.Tile)).First()).OrderBy(e => Util.Dist(from, e.Tile)).Take(25))
            {
                var o = new JObject { ["to"] = Util.LocLabel(Game1.getLocationFromName(e.To)) ?? e.To, ["tile"] = Util.P(e.Tile), ["how"] = e.Door ? "door (interact)" : "walk onto it" };
                var shut = e.ClosedReason();
                if (shut != null) o["closed"] = shut;
                arr.Add(o);
            }
            return arr;
        }

        public static JObject Things(GameLocation loc, Point center, int radius)
        {
            bool near(Point p) => Math.Abs(p.X - center.X) <= radius && Math.Abs(p.Y - center.Y) <= radius;
            bool nearV(Vector2 v) => near(new Point((int)v.X, (int)v.Y));
            var me = Game1.player;
            var outp = new JObject();

            var people = new JArray();
            foreach (var c in loc.characters.Where(c => !(c is Monster) && near(c.TilePoint) && (!c.IsVillager || Sightings.OnScreen(c))).OrderBy(c => Util.Dist(center, c.TilePoint)))
            {
                var o = new JObject { ["name"] = c.displayName, ["tile"] = Util.P(c.TilePoint), ["dist"] = Util.Dist(center, c.TilePoint) };
                if (c is Pet) o["kind"] = "pet";
                else if (c is Horse) o["kind"] = "horse";
                else if (c.IsVillager && me.friendshipData.TryGetValue(c.Name, out var fr))
                {
                    o["hearts"] = fr.Points / 250;
                    if (fr.TalkedToToday) o["talked_today"] = true;
                    if (fr.GiftsToday > 0) o["gifted_today"] = true;
                }
                else if (c.IsVillager) o["met"] = false;
                people.Add(o);
            }
            if (people.Count > 0) outp["npcs"] = people;

            var others = new JArray();
            foreach (var f in loc.farmers.Where(f => f != me))
                others.Add(new JObject { ["name"] = f.Name, ["tile"] = Util.P(f.TilePoint), ["dist"] = Util.Dist(center, f.TilePoint) });
            if (others.Count > 0) outp["players"] = others;

            var monsters = new JArray();
            foreach (var m in loc.characters.OfType<Monster>().Where(m => near(m.TilePoint)).OrderBy(m => Util.Dist(center, m.TilePoint)).Take(12))
                monsters.Add(new JObject { ["name"] = m.displayName ?? m.Name, ["tile"] = Util.P(m.TilePoint), ["hp"] = m.Health, ["dist"] = Util.Dist(center, m.TilePoint) });
            if (monsters.Count > 0) outp["monsters"] = monsters;

            var animals = new JArray();
            foreach (var a in loc.animals.Values.OrderBy(a => Util.Dist(center, a.TilePoint)).Take(20))
            {
                var o = new JObject { ["name"] = a.displayName, ["type"] = a.type.Value, ["tile"] = Util.P(a.TilePoint) };
                if (!a.wasPet.Value) o["petted_today"] = false;
                if (a.currentProduce.Value != null && a.GetHarvestType() != StardewValley.GameData.FarmAnimals.FarmAnimalHarvestType.DropOvernight) o["has_produce"] = true;
                animals.Add(o);
            }
            if (animals.Count > 0) outp["animals"] = animals;

            // Objects, grouped so a field of stones does not flood the list.
            var groups = new Dictionary<string, List<Point>>();
            var detailed = new JArray();
            foreach (var kv in loc.objects.Pairs)
            {
                if (!nearV(kv.Key)) continue;
                var obj = kv.Value;
                var p = new Point((int)kv.Key.X, (int)kv.Key.Y);
                char ch = ObjectChar(obj);
                if (ch == 'o' || ch == 'w' || ch == 'x')
                {
                    string g = ch == 'o' ? "stones" : ch == 'w' ? "weeds" : "twigs";
                    if (!groups.TryGetValue(g, out var l)) groups[g] = l = new List<Point>();
                    l.Add(p);
                    continue;
                }
                var o = new JObject { ["name"] = ObjName(obj), ["tile"] = Util.P(p), ["dist"] = Util.Dist(center, p) };
                if (obj is Chest gb && gb.giftbox.Value) o["what"] = "gift box (interact to open)";
                else if (ch == 'f') o["what"] = "forage (interact to pick up)";
                else if (ch == '?') o["what"] = "dig with hoe";
                else if (ch == '$') o["what"] = "chest" + ((obj as Chest).Items.CountItemStacks() > 0 ? $" ({(obj as Chest).Items.CountItemStacks()} stacks)" : " (empty)");
                else if (obj.bigCraftable.Value)
                {
                    if (obj.readyForHarvest.Value && obj.heldObject.Value != null) o["ready"] = obj.heldObject.Value.DisplayName;
                    else if (obj.heldObject.Value != null) o["working_on"] = obj.heldObject.Value.DisplayName + $" ({obj.MinutesUntilReady} min left)";
                }
                detailed.Add(o);
            }
            if (detailed.Count > 0) outp["objects"] = new JArray(detailed.OrderBy(t => (int)t["dist"]).Take(40));

            // Crops and soil
            var ready = new List<Point>(); var thirsty = new List<Point>(); var growing = new Dictionary<string, (List<Point> tiles, SortedDictionary<int, int> days)>(); var dead = new List<Point>(); int emptySoil = 0;
            foreach (var kv in loc.terrainFeatures.Pairs)
            {
                if (!nearV(kv.Key)) continue;
                var p = new Point((int)kv.Key.X, (int)kv.Key.Y);
                if (kv.Value is HoeDirt dirt)
                {
                    if (dirt.crop == null) { emptySoil++; continue; }
                    if (dirt.crop.dead.Value) { dead.Add(p); continue; }
                    if (dirt.readyForHarvest()) ready.Add(p);
                    else
                    {
                        string name = CropName(dirt.crop);
                        int days = DaysLeft(dirt.crop);
                        if (!growing.TryGetValue(name, out var g)) growing[name] = g = (new List<Point>(), new SortedDictionary<int, int>());
                        g.tiles.Add(p);
                        g.days[days] = g.days.TryGetValue(days, out int dc) ? dc + 1 : 1;
                    }
                    if (dirt.needsWatering() && !dirt.isWatered() && !dirt.readyForHarvest()) thirsty.Add(p);
                }
                else if (kv.Value is Tree || kv.Value is FruitTree)
                {
                    string g = kv.Value is FruitTree ? "fruit trees" : "trees";
                    if (!groups.TryGetValue(g, out var l)) groups[g] = l = new List<Point>();
                    l.Add(p);
                }
            }
            if (ready.Count + thirsty.Count + growing.Count + dead.Count + emptySoil > 0)
            {
                var crops = new JObject();
                if (ready.Count > 0) crops["ready_to_harvest"] = Tiles(ready, center);
                if (thirsty.Count > 0) crops["need_water"] = Tiles(thirsty, center);
                if (growing.Count > 0)
                {
                    var gj = new JObject();
                    foreach (var kv in growing) gj[kv.Key] = new JObject { ["count"] = kv.Value.tiles.Count, ["ready_in"] = World.ReadyIn(kv.Value.days), ["tiles"] = Tiles(kv.Value.tiles, center, 12) };
                    crops["growing"] = gj;
                }
                if (dead.Count > 0) crops["dead"] = Tiles(dead, center);
                if (emptySoil > 0) crops["empty_tilled_soil"] = emptySoil;
                outp["crops"] = crops;
            }
            foreach (var rc in loc.resourceClumps)
            {
                if (!nearV(rc.Tile)) continue;
                string g = ClumpName(rc);
                if (!groups.TryGetValue(g, out var l)) groups[g] = l = new List<Point>();
                l.Add(new Point((int)rc.Tile.X, (int)rc.Tile.Y));
            }
            if (groups.Count > 0)
            {
                var clutter = new JObject();
                foreach (var kv in groups) clutter[kv.Key] = new JObject { ["count"] = kv.Value.Count, ["nearest"] = Tiles(kv.Value, center, 6) };
                outp["clutter"] = clutter;
            }

            var inter = new JArray();
            int w = loc.Map.Layers[0].LayerWidth, h = loc.Map.Layers[0].LayerHeight;
            for (int x = Math.Max(0, center.X - radius); x <= Math.Min(w - 1, center.X + radius); x++)
                for (int y = Math.Max(0, center.Y - radius); y <= Math.Min(h - 1, center.Y + radius); y++)
                {
                    string name = InteractableName(TileAction(loc, x, y));
                    if (name == null) continue;
                    // Long counters and shelves repeat one action over many tiles: list it once.
                    if (inter.Any(t => (string)t["what"] == name && Util.Dist(new Point((int)t["tile"][0], (int)t["tile"][1]), new Point(x, y)) <= 2)) continue;
                    var it = new JObject { ["what"] = name, ["tile"] = new JArray(x, y) };
                    var counter = Places.CounterAt(loc, new Point(x, y));
                    if (counter != null)
                    {
                        it["stand_at"] = Util.P(counter.Stand);
                        if (counter.Hours != null) it["hours"] = counter.Hours;
                        if (counter.Owners.Count > 0) it["owner"] = string.Join("/", counter.Owners);
                        var why = counter.WhyClosed();
                        it["now"] = why ?? "open";
                    }
                    inter.Add(it);
                }
            if (loc is Farm farmLoc)
            {
                var mb = farmLoc.GetMainMailboxPosition();
                if (near(mb)) inter.Add(new JObject { ["what"] = "mailbox (" + Game1.MasterPlayer.Name + ")", ["tile"] = Util.P(mb) });
                foreach (var b in farmLoc.buildings.Where(b => b.isCabin && b.GetIndoors() is StardewValley.Locations.Cabin))
                {
                    var cab = (StardewValley.Locations.Cabin)b.GetIndoors();
                    var p = b.getMailboxPosition();
                    if (near(p)) inter.Add(new JObject { ["what"] = $"mailbox ({(cab.owner == me ? "yours" : cab.owner?.Name ?? "empty cabin")})", ["tile"] = Util.P(p) });
                }
            }
            if (loc is StardewValley.Locations.MineShaft ms)
            {
                for (int x = 0; x < w; x++)
                    for (int y = 0; y < h; y++)
                    {
                        int ti = loc.getTileIndexAt(x, y, "Buildings", "mine");
                        string what = ti switch { 173 => "ladder down (interact)", 174 => "shaft down (interact; drops 3-8 levels, costs health)", 115 => "ladder up: leave the mine (interact)", 112 => "elevator (interact)", _ => null };
                        if (what != null) inter.Add(new JObject { ["what"] = what, ["tile"] = new JArray(x, y), ["dist"] = Util.Dist(center, new Point(x, y)) });
                    }
                outp["mine_level"] = ms.mineLevel;
                if (!inter.Any(t => ((string)t["what"]).StartsWith("ladder down") || ((string)t["what"]).StartsWith("shaft")))
                    outp["mine_hint"] = "no way down yet: break stones (sdv_work task=mine) until a ladder appears, or kill all monsters on some floors";
            }
            foreach (var b in loc.buildings)
            {
                var p = new Point(b.tileX.Value, b.tileY.Value);
                if (!near(p) && !near(new Point(p.X + b.tilesWide.Value, p.Y + b.tilesHigh.Value))) continue;
                var o = new JObject { ["what"] = b.buildingType.Value, ["tile"] = Util.P(p), ["size"] = new JArray(b.tilesWide.Value, b.tilesHigh.Value) };
                if (b.HasIndoors()) o["door"] = Util.P(b.getPointForHumanDoor());
                if (b.daysOfConstructionLeft.Value > 0) o["under_construction"] = b.daysOfConstructionLeft.Value + " days";
                if (b.buildingType.Value == "Shipping Bin") o["how"] = "interact while holding an item to ship it, or sdv_ship";
                inter.Add(o);
            }
            if (inter.Count > 0) outp["interactables"] = inter;
            var exits = Exits(loc, center);
            var nearEx = new JArray(exits.Where(e => near(new Point((int)e["tile"][0], (int)e["tile"][1]))));
            var farEx = exits.Where(e => !near(new Point((int)e["tile"][0], (int)e["tile"][1]))).Select(e => $"{e["to"]} {Util.PS(new Point((int)e["tile"][0], (int)e["tile"][1]))}" + (e["closed"] != null ? " (closed)" : "")).ToList();
            if (nearEx.Count > 0) outp["exits"] = nearEx;
            if (farEx.Count > 0) outp["other_exits"] = new JArray(farEx);
            return outp;
        }

        public static string ObjName(SObject obj)
        {
            if (obj is Chest c && c.giftbox.Value) return "gift box";
            return obj.DisplayName;
        }

        static JArray Tiles(List<Point> pts, Point center, int max = 30)
        {
            var a = new JArray();
            foreach (var p in pts.OrderBy(p => Util.Dist(center, p)).Take(max)) a.Add(Util.P(p));
            return a;
        }

        /// <summary>{days: count} as {"2 days": 32, "3 days": 7}.</summary>
        public static JObject ReadyIn(SortedDictionary<int, int> byDays)
        {
            var o = new JObject();
            foreach (var kv in byDays) o[kv.Key == 1 ? "1 day" : $"{kv.Key} days"] = kv.Value;
            return o;
        }

        /// <summary>Days until a crop can be harvested (it grows overnight while watered).</summary>
        public static int DaysLeft(Crop crop)
        {
            if (crop.fullyGrown.Value) return Math.Max(0, crop.dayOfCurrentPhase.Value);
            int left = 0;
            for (int i = crop.currentPhase.Value; i < crop.phaseDays.Count - 1; i++)
                left += i == crop.currentPhase.Value ? Math.Max(0, crop.phaseDays[i] - crop.dayOfCurrentPhase.Value) : crop.phaseDays[i];
            return left;
        }

        public static string CropName(Crop crop)
        {
            try
            {
                var id = crop.indexOfHarvest.Value;
                if (!string.IsNullOrEmpty(id)) return ItemRegistry.GetDataOrErrorItem("(O)" + id).DisplayName;
            }
            catch { }
            return "crop";
        }

        public static string ClumpName(ResourceClump rc)
        {
            switch (rc.parentSheetIndex.Value)
            {
                case ResourceClump.stumpIndex: return "large stumps (copper axe)";
                case ResourceClump.hollowLogIndex: return "large logs (steel axe)";
                case ResourceClump.boulderIndex: return "boulders (steel pickaxe)";
                case ResourceClump.meteoriteIndex: return "meteorites (gold pickaxe)";
                default: return "big rocks";
            }
        }

        /// <summary>Describe what is on one tile (used after actions so the AI sees what changed).</summary>
        public static JObject DescribeTile(GameLocation loc, Point p)
        {
            var v = new Vector2(p.X, p.Y);
            var o = new JObject { ["tile"] = Util.P(p) };
            int mw = loc.Map.Layers[0].LayerWidth, mh = loc.Map.Layers[0].LayerHeight;
            if (p.X < 0 || p.Y < 0 || p.X >= mw || p.Y >= mh) { o["ground"] = "off the map"; return o; }
            if (loc.objects.TryGetValue(v, out var obj)) o["object"] = ObjName(obj) + (obj.readyForHarvest.Value && obj.heldObject.Value != null ? $" (ready: {obj.heldObject.Value.DisplayName})" : "");
            if (loc.terrainFeatures.TryGetValue(v, out var tf))
            {
                if (tf is HoeDirt d)
                {
                    string s = d.isWatered() ? "tilled soil, watered" : "tilled soil, dry";
                    if (d.crop != null)
                    {
                        string cn = CropName(d.crop);
                        if (d.crop.dead.Value) s += $", dead {cn}";
                        else if (d.readyForHarvest()) s += $", {cn} READY to harvest";
                        else s += $", {cn} growing (ready in {DaysLeft(d.crop)} days if watered)";
                    }
                    if (d.fertilizer.Value != null) s += ", fertilized";
                    o["ground"] = s;
                }
                else if (tf is Tree t) o["ground"] = t.growthStage.Value >= 5 ? "tree" : "young tree";
                else if (tf is FruitTree ft) o["ground"] = "fruit tree" + (ft.fruit.Count > 0 ? $" with {ft.fruit.Count} fruit" : "");
                else if (tf is Grass) o["ground"] = "grass";
                else if (tf is Flooring) o["ground"] = "path/flooring";
                else o["ground"] = tf.GetType().Name;
            }
            foreach (var rc in loc.resourceClumps)
                if (rc.occupiesTile(p.X, p.Y)) o["object"] = ClumpName(rc).Replace("s (", " (").Replace("large stumps", "large stump").Replace("large logs", "large log");
            var c = loc.isCharacterAtTile(v);
            if (c != null && (!c.IsVillager || Sightings.OnScreen(c))) o["character"] = c.displayName;
            string act = InteractableName(TileAction(loc, p.X, p.Y));
            if (act != null) o["interactable"] = act;
            if (loc is Farm f && (p == f.GetMainMailboxPosition() || f.buildings.Any(b => b.isCabin && b.getMailboxPosition() == p))) o["interactable"] = "mailbox";
            if (loc.isWaterTile(p.X, p.Y)) o["water"] = true;
            if (o.Count == 1) o["ground"] = IsPassable(loc, p.X, p.Y) ? "open ground" : "blocked";
            return o;
        }
    }
}
