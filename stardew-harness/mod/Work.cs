using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using StardewValley;
using StardewValley.GameData.Crops;
using StardewValley.TerrainFeatures;
using StardewValley.Tools;
using SObject = StardewValley.Object;

namespace SdvHarness
{
    /// <summary>Repeats one kind of chore over many tiles: water, harvest, forage, clear, till, plant, collect, chop.</summary>
    public static class Work
    {
        public static readonly string[] Tasks = { "water", "harvest", "forage", "clear", "till", "plant", "fertilize", "collect", "chop", "mine", "refill", "fight" };

        public class Step
        {
            public Point Tile;
            public bool Use;          // use tool/item (else action button)
            public string Item;       // what to hold (tool name or item); null = keep current
            public bool UntilDone;
            public string Why;
            public int Tries;
        }

        /// <summary>Did the chore actually take effect on this tile?</summary>
        public static bool Verify(string task, GameLocation loc, Point p)
        {
            var v = new Vector2(p.X, p.Y);
            loc.terrainFeatures.TryGetValue(v, out var tf);
            loc.objects.TryGetValue(v, out var obj);
            var dirt = tf as HoeDirt;
            switch (task)
            {
                case "water": return dirt != null && dirt.isWatered();
                case "till": return dirt != null;
                case "plant": return dirt != null && dirt.crop != null;
                case "fertilize": return dirt != null && dirt.fertilizer.Value != null;
                case "harvest": return (dirt == null || !dirt.readyForHarvest()) && (obj == null || !obj.readyForHarvest.Value);
                case "collect": return obj == null || !obj.readyForHarvest.Value;
                case "chop": return !(tf is Tree) && (obj == null || !obj.IsTwig());
                default: return obj == null || (!obj.IsBreakableStone() && !obj.IsWeeds() && !obj.IsTwig() && !obj.IsSpawnedObject);
            }
        }

        public static Job Make(Req r, out string err)
        {
            err = null;
            var me = Game1.player;
            var loc = me.currentLocation;
            string task = (r.Str("task") ?? "").ToLowerInvariant();
            if (!Tasks.Contains(task)) { err = "task must be one of: " + string.Join(", ", Tasks); return null; }
            int radius = Math.Clamp(r.Int("radius") ?? 10, 1, 60);
            List<Point> given = null;
            if (r.Args["tiles"] is JArray ta) given = ta.Select(Util.ParsePoint).Where(p => p.HasValue).Select(p => p.Value).ToList();
            if (r.Args["area"] is JArray area && area.Count == 4)
            {
                given = new List<Point>();
                int x0 = (int)area[0], y0 = (int)area[1], x1 = (int)area[2], y1 = (int)area[3];
                for (int y = Math.Min(y0, y1); y <= Math.Max(y0, y1); y++) for (int x = Math.Min(x0, x1); x <= Math.Max(x0, x1); x++) given.Add(new Point(x, y));
            }
            if (r.Args["stencil"] != null)
            {
                given = Stencil(r.Args["stencil"], Util.ParsePoint(r.Args["at"]), out err);
                if (given == null) return null;
            }
            // A layout the AI drew is done whole; a radius sweep stops at 40 tiles unless asked for more.
            int max = Math.Clamp(r.Int("max") ?? (given != null ? given.Count : 40), 1, 200);
            var center = me.TilePoint;
            bool inRange(Point p) => given != null ? given.Contains(p) : Math.Abs(p.X - center.X) <= radius && Math.Abs(p.Y - center.Y) <= radius;
            var steps = new List<Step>();
            var skipped = new Dictionary<string, int>();
            string item = r.Str("item");

            switch (task)
            {
                case "fight":
                {
                    int w = Util.FindSlot(me, "weapon");
                    if (w < 0) w = Util.FindSlot(me, "scythe");
                    if (w < 0) { err = "no weapon (a scythe works in a pinch)"; return null; }
                    return new FightJob(r, radius, w);
                }
                case "water":
                    if (Util.FindSlot(me, "can") < 0) { err = "no watering can"; return null; }
                    foreach (var kv in loc.terrainFeatures.Pairs)
                        if (kv.Value is HoeDirt d && d.crop != null && !d.isWatered() && d.needsWatering() && !d.readyForHarvest() && inRange(V(kv.Key)))
                            steps.Add(new Step { Tile = V(kv.Key), Use = true, Item = "can", Why = "water " + World.CropName(d.crop) });
                    if (given != null && (r.Bool("empty") ?? false)) // empty tilled soil only when asked
                        foreach (var p in given)
                            if (loc.terrainFeatures.TryGetValue(new Vector2(p.X, p.Y), out var tf) && tf is HoeDirt d2 && !d2.isWatered() && !steps.Any(s => s.Tile == p))
                                steps.Add(new Step { Tile = p, Use = true, Item = "can", Why = "water soil" });
                    break;
                case "harvest":
                    foreach (var kv in loc.terrainFeatures.Pairs)
                        if (kv.Value is HoeDirt d && d.readyForHarvest() && inRange(V(kv.Key)))
                        {
                            bool scythe = d.crop.GetHarvestMethod() == HarvestMethod.Scythe;
                            if (scythe && Util.FindSlot(me, "scythe") < 0) continue;
                            steps.Add(new Step { Tile = V(kv.Key), Use = scythe, Item = scythe ? "scythe" : null, Why = "harvest " + World.CropName(d.crop) });
                        }
                    foreach (var kv in loc.objects.Pairs)
                        if (kv.Value.IsSpawnedObject == false && kv.Value is SObject o && o.readyForHarvest.Value && !o.bigCraftable.Value && inRange(V(kv.Key)))
                            steps.Add(new Step { Tile = V(kv.Key), Why = "pick " + o.DisplayName });
                    break;
                case "forage":
                    foreach (var kv in loc.objects.Pairs)
                        if (kv.Value.IsSpawnedObject && !kv.Value.IsBreakableStone() && !kv.Value.IsWeeds() && !kv.Value.IsTwig() && inRange(V(kv.Key)) && kv.Value.QualifiedItemId != "(O)590" && kv.Value.QualifiedItemId != "(O)SeedSpot")
                            steps.Add(new Step { Tile = V(kv.Key), Why = "pick up " + kv.Value.DisplayName });
                    break;
                case "collect":
                    foreach (var kv in loc.objects.Pairs)
                        if (kv.Value.bigCraftable.Value && kv.Value.readyForHarvest.Value && inRange(V(kv.Key)))
                            steps.Add(new Step { Tile = V(kv.Key), Why = "collect " + kv.Value.heldObject.Value?.DisplayName });
                    break;
                case "clear":
                case "mine":
                case "chop":
                    foreach (var kv in loc.objects.Pairs)
                    {
                        if (!inRange(V(kv.Key))) continue;
                        var o = kv.Value;
                        if (task != "chop" && o.IsBreakableStone()) Add(steps, me, V(kv.Key), "pickaxe", "break " + o.DisplayName);
                        else if (task == "clear" && o.IsWeeds()) Add(steps, me, V(kv.Key), Util.FindSlot(me, "scythe") >= 0 ? "scythe" : "pickaxe", "cut weeds");
                        else if (task != "mine" && o.IsTwig()) Add(steps, me, V(kv.Key), "axe", "chop twig");
                    }
                    if (task == "chop")
                        foreach (var kv in loc.terrainFeatures.Pairs)
                            if (kv.Value is Tree t && inRange(V(kv.Key)) && (given != null || t.growthStage.Value >= 5))
                                steps.Add(new Step { Tile = V(kv.Key), Use = true, Item = "axe", UntilDone = true, Why = "chop tree" });
                    if (given != null && task == "clear" && (r.Bool("grass") ?? false))
                        foreach (var p in given)
                            if (loc.terrainFeatures.TryGetValue(new Vector2(p.X, p.Y), out var tf) && tf is Grass)
                                Add(steps, me, p, "scythe", "cut grass");
                    break;
                case "till":
                    if (given == null) { err = "till needs tiles or area [x0,y0,x1,y1] (it digs up whatever ground you give it)"; return null; }
                    foreach (var p in given)
                    {
                        var v = new Vector2(p.X, p.Y);
                        string why = loc.objects.TryGetValue(v, out var ob) ? $"{World.ObjName(ob)} in the way (clear first)"
                            : loc.terrainFeatures.TryGetValue(v, out var tfe) ? (tfe is HoeDirt ? "already tilled" : tfe is Grass ? "grass (cut it first: sdv_work task=clear grass=true on the same tiles)" : tfe is Tree ? "a tree" : "a path or floor")
                            : loc.doesTileHaveProperty(p.X, p.Y, "Diggable", "Back") == null ? "ground can't be dug" : null;
                        if (why != null) { skipped[why] = skipped.TryGetValue(why, out int c) ? c + 1 : 1; continue; }
                        steps.Add(new Step { Tile = p, Use = true, Item = "hoe", Why = "till" });
                    }
                    break;
                case "plant":
                case "fertilize":
                {
                    if (item == null) { err = $"{task} needs item (the seeds or fertilizer to use)"; return null; }
                    int slot = Util.FindSlot(me, item);
                    if (slot < 0) { err = $"no '{item}' in inventory"; return null; }
                    int have = me.Items[slot].Stack;
                    foreach (var kv in loc.terrainFeatures.Pairs)
                    {
                        if (!(kv.Value is HoeDirt d) || !inRange(V(kv.Key))) continue;
                        if (task == "plant" && d.crop != null) continue;
                        if (task == "fertilize" && d.fertilizer.Value != null) continue;
                        if (loc.objects.ContainsKey(kv.Key)) continue;
                        steps.Add(new Step { Tile = V(kv.Key), Use = true, Item = item, Why = task + " " + me.Items[slot].DisplayName });
                    }
                    steps = steps.Take(have).ToList();
                    break;
                }
                case "refill":
                    return new WorkJob(r, new List<Step>(), task, true);
            }
            if (steps.Count == 0)
            {
                string detail = $"nothing to {task} " + (given != null ? "on those tiles" : $"within {radius} tiles");
                if (skipped.Count > 0) detail += ": " + string.Join(", ", skipped.Select(kv => $"{kv.Value} x {kv.Key}"));
                if (task == "till") detail += ". Only bare, diggable ground can be tilled: grass, weeds, stones, twigs, trees and paths have to be cleared first, and floors, buildings and town ground can't be dug at all.";
                var o = new JObject { ["result"] = "nothing_to_do", ["detail"] = detail };
                if (skipped.Count > 0) o["skipped"] = JObject.FromObject(skipped);
                o["status"] = State.Brief();
                r.Reply(o);
                err = null;
                return null;
            }
            steps = Order(steps, center).Take(max).ToList();
            return new WorkJob(r, steps, task, false) { Skipped = skipped };
        }

        /// <summary>
        /// A layout drawn as text rows, its top-left corner on the tile `at`: x (or X, #, o, *) marks a tile, anything else
        /// (., space) leaves it alone. Rows are a list of strings or one string with line breaks.
        /// </summary>
        static List<Point> Stencil(JToken s, Point? at, out string err)
        {
            err = null;
            if (at == null) { err = "a stencil needs at=[x,y], the tile under its top-left character"; return null; }
            var rows = s is JArray a ? a.Select(x => (string)x ?? "").ToList() : ((string)s ?? "").Replace("\r", "").Split('\n').ToList();
            var tiles = new List<Point>();
            for (int y = 0; y < rows.Count; y++)
                for (int x = 0; x < rows[y].Length; x++)
                    if ("xX#o*".IndexOf(rows[y][x]) >= 0) tiles.Add(new Point(at.Value.X + x, at.Value.Y + y));
            if (tiles.Count == 0) { err = "the stencil marks no tiles: use x for the tiles to work and . for the rest"; return null; }
            if (tiles.Count > 200) { err = $"the stencil marks {tiles.Count} tiles; 200 at most per call"; return null; }
            return tiles;
        }

        static void Add(List<Step> steps, Farmer me, Point p, string tool, string why)
        {
            if (Util.FindSlot(me, tool) < 0) return;
            steps.Add(new Step { Tile = p, Use = true, Item = tool, UntilDone = tool == "pickaxe" || tool == "axe", Why = why });
        }

        static Point V(Vector2 v) => new Point((int)v.X, (int)v.Y);

        /// <summary>Nearest-neighbour order, so the walk between chores stays short.</summary>
        static List<Step> Order(List<Step> steps, Point start)
        {
            var left = new List<Step>(steps);
            var outp = new List<Step>();
            var at = start;
            while (left.Count > 0)
            {
                var next = left.OrderBy(s => Util.Dist(at, s.Tile)).First();
                left.Remove(next);
                outp.Add(next);
                at = next.Tile;
            }
            return outp;
        }

        public static Point? NearestWater(GameLocation loc, Point from, int radius = 40)
        {
            Point? best = null; int bd = int.MaxValue;
            int w = loc.Map.Layers[0].LayerWidth, h = loc.Map.Layers[0].LayerHeight;
            for (int y = Math.Max(0, from.Y - radius); y < Math.Min(h, from.Y + radius); y++)
                for (int x = Math.Max(0, from.X - radius); x < Math.Min(w, from.X + radius); x++)
                {
                    if (!loc.CanRefillWateringCanOnTile(x, y)) continue;
                    // Needs a walkable tile next to it.
                    bool reach = Util.DirOffsets.Any(o => World.IsPassable(loc, x + o.X, y + o.Y));
                    if (!reach) continue;
                    int d = Util.Dist(from, new Point(x, y));
                    if (d < bd) { bd = d; best = new Point(x, y); }
                }
            return best;
        }
    }

    public class WorkJob : Job
    {
        readonly List<Work.Step> steps;
        readonly string task;
        readonly bool refillOnly;
        int i;
        ActJob cur;
        Work.Step curStep;
        double elapsed;
        float e0;
        readonly JArray results = new JArray();
        int ok, failed, alreadyDone;
        bool refilling;
        int pickupWalks;
        GotoJob pickup;

        public Dictionary<string, int> Skipped;

        public WorkJob(Req r, List<Work.Step> steps, string task, bool refillOnly) : base(r)
        {
            this.steps = steps; this.task = task; this.refillOnly = refillOnly;
            e0 = Game1.player.Stamina;
        }

        public override string Describe() => $"{task} ({i}/{steps.Count})";

        public override bool Tick(double dt)
        {
            var me = Game1.player;
            elapsed += dt;
            double limit = Req.Num("timeout") ?? 300;
            if (cur != null)
            {
                // Someone else (another player) did this tile while we walked over: drop it, don't do it twice.
                if (!refilling && cur.Walking && AlreadyDone(curStep))
                {
                    cur.Cancel("already done");
                    cur = null; me.controller = null; me.Halt();
                    alreadyDone++;
                    return false;
                }
                cur.Tick(dt);
                if (cur.Result == null) return false;
                var res = cur.Result;
                cur = null;
                if (refilling)
                {
                    refilling = false;
                    results.Add(new JObject { ["refill"] = (string)res["result"] == "done" ? "watering can refilled" : res });
                    if (refillOnly) return Finish(null);
                    return false;
                }
                bool good = (string)res["result"] == "done" && Work.Verify(task, me.currentLocation, curStep.Tile);
                if (!good && curStep.Tries++ < 1 && (string)res["result"] == "done" && Game1.activeClickableMenu == null)
                {
                    i--; // try that tile once more (a press can miss while the farmer is still settling)
                    return false;
                }
                if (good) ok++; else failed++;
                var line = new JObject { ["tile"] = Util.P(curStep.Tile), ["did"] = curStep.Why };
                if (!good)
                {
                    line["problem"] = (string)res["result"] == "could_not_reach" ? "unreachable from here" : res["detail"] ?? ((string)res["result"] == "done" ? "no effect" : res["result"]);
                    line["stood"] = Util.P(me.TilePoint); line["facing"] = Util.Dir(me.FacingDirection);
                }
                else if (res["tile_after"] != null) line["now"] = Short((JObject)res["tile_after"]);
                results.Add(line);
                if (res["menu"] != null || Game1.activeClickableMenu != null) return Finish("a menu opened: " + Menus.Summary());
                return false;
            }
            if (elapsed > limit) return Finish($"stopped after {limit:0}s");
            if (Game1.activeClickableMenu != null) return Finish("a menu opened: " + Menus.Summary());
            double floor = Req.Num("min_energy") ?? Math.Max(10, me.MaxStamina * 0.15);
            if (me.Stamina < floor && task != "harvest" && task != "forage" && task != "collect")
                return Finish($"energy is down to {(int)me.Stamina} (keeping {(int)floor} in reserve; min_energy changes it): eat something or rest");
            if ((task == "harvest" || task == "forage" || task == "collect") && i < steps.Count && !CanCarry(me, steps[i].Tile))
                return Finish("inventory is full: sell, ship, store or drop something (sdv_drop) first");

            // Watering can empty (or a refill was asked for): walk to the nearest water and fill it.
            if (task == "water" || refillOnly)
            {
                int slot = Util.FindSlot(me, "can");
                if (slot >= 0 && me.Items[slot] is WateringCan can && (can.WaterLeft <= 0 || refillOnly) && !can.IsBottomless)
                {
                    if (refillOnly && can.WaterLeft >= can.waterCanMax) return Finish("the can is already full");
                    var water = Work.NearestWater(me.currentLocation, me.TilePoint);
                    if (water == null) return Finish("watering can is empty and there is no water nearby");
                    Util.Select(me, slot);
                    cur = new ActJob(null, true, water, null, 1, false) { Silent = true };
                    refilling = true;
                    return false;
                }
            }
            if (refillOnly) return Finish(null);

            if (i >= steps.Count)
            {
                // Things knocked loose (stone, wood, ore...) lie on the ground until walked over.
                if (pickup != null) { pickup.Tick(dt); if (pickup.Result == null) return false; pickup = null; }
                if (task == "clear" || task == "mine" || task == "chop" || task == "harvest")
                {
                    var drop = Drops(me).FirstOrDefault(d => steps.Any(s => Util.Dist(s.Tile, d) <= 3));
                    if (drop != default && pickupWalks++ < 12)
                    {
                        pickup = new GotoJob(null, new Dest { Label = "dropped items", Loc = me.currentLocation.NameOrUniqueName, Tile = drop }, 10) { Silent = true, ClearDebris = false };
                        return false;
                    }
                }
                return Finish(null);
            }
            curStep = steps[i++];
            // The list was made when the job started: the tile may have been done since (by another player).
            if (AlreadyDone(curStep)) { alreadyDone++; return false; }
            if (curStep.Item != null)
            {
                int slot = Util.FindSlot(me, curStep.Item);
                if (slot < 0) { failed++; results.Add(new JObject { ["tile"] = Util.P(curStep.Tile), ["problem"] = $"no {curStep.Item} left" }); return false; }
                Util.Select(me, slot);
            }
            cur = new ActJob(null, curStep.Use, curStep.Tile, null, 1, curStep.UntilDone) { Silent = true };
            return false;
        }

        /// <summary>Is this step's tile already in its finished state? (Not for grass: Verify can't tell cut grass from uncut.)</summary>
        bool AlreadyDone(Work.Step s) => s.Why != "cut grass" && Work.Verify(task, Game1.player.currentLocation, s.Tile);

        /// <summary>Would what this tile gives fit in the inventory?</summary>
        static bool CanCarry(Farmer me, Point p)
        {
            if (me.freeSpotsInInventory() > 0) return true;
            var loc = me.currentLocation; var v = new Vector2(p.X, p.Y);
            if (loc.objects.TryGetValue(v, out var o))
                return me.couldInventoryAcceptThisItem(o.bigCraftable.Value && o.heldObject.Value != null ? o.heldObject.Value : o);
            if (loc.terrainFeatures.TryGetValue(v, out var tf) && tf is HoeDirt d && d.crop != null)
                return me.couldInventoryAcceptThisItem(ItemRegistry.Create("(O)" + d.crop.indexOfHarvest.Value));
            return true;
        }

        /// <summary>Tiles with loose items lying more than a step away, nearest first.</summary>
        static List<Point> Drops(Farmer me)
        {
            var list = new List<Point>();
            foreach (var d in me.currentLocation.debris)
            {
                var type = d.debrisType.Value;
                if (type != Debris.DebrisType.OBJECT && type != Debris.DebrisType.RESOURCE && type != Debris.DebrisType.ARCHAEOLOGY && d.item == null) continue;
                if (d.Chunks.Count == 0) continue;
                var pos = d.Chunks[0].position.Value;
                var p = new Point((int)(pos.X / 64), (int)(pos.Y / 64));
                if (Util.Dist(p, me.TilePoint) <= 1 || Util.Dist(p, me.TilePoint) > 25) continue;
                if (!World.IsPassable(me.currentLocation, p.X, p.Y)) continue;
                list.Add(p);
            }
            return list.Distinct().OrderBy(p => Util.Dist(p, me.TilePoint)).ToList();
        }

        static string Short(JObject t)
        {
            var parts = new List<string>();
            if (t["object"] != null) parts.Add((string)t["object"]);
            if (t["ground"] != null) parts.Add((string)t["ground"]);
            return string.Join(", ", parts);
        }

        bool Finish(string why)
        {
            var me = Game1.player;
            var o = new JObject { ["result"] = "done", ["task"] = task, ["succeeded"] = ok, ["failed"] = failed, ["planned"] = steps.Count };
            if (i < steps.Count) o["not_reached"] = steps.Count - i;
            if (alreadyDone > 0) o["already_done_by_someone_else"] = alreadyDone;
            if (Skipped != null && Skipped.Count > 0) o["skipped"] = JObject.FromObject(Skipped);
            if (why != null) o["stopped_because"] = why;
            o["energy_used"] = Math.Round(e0 - me.Stamina, 1);
            o["seconds"] = Math.Round(elapsed, 1);
            // Keep the reply small: show problems, and only a sample of successes.
            var problems = new JArray(results.Where(x => x["problem"] != null).Take(15));
            if (problems.Count > 0) o["problems"] = problems;
            o["sample"] = new JArray(results.Where(x => x["problem"] == null).Take(4));
            return Done(o);
        }

        public override void Cancel(string why)
        {
            pickup?.Cancel(why);
            cur?.Cancel(why);
            base.Cancel(why);
        }
    }

    /// <summary>Fight the monsters around me: walk up to the nearest one, face it, swing; until none are left or health runs low.</summary>
    public class FightJob : Job
    {
        readonly int radius, weaponSlot;
        double t, swingCool;
        int kills, swings;
        GotoJob walk;
        StardewValley.Monsters.Monster target;
        readonly int hp0;

        public FightJob(Req r, int radius, int weaponSlot) : base(r) { this.radius = radius; this.weaponSlot = weaponSlot; hp0 = Game1.player.health; }
        public override string Describe() => "fighting";

        public override bool Tick(double dt)
        {
            var me = Game1.player;
            t += dt; swingCool -= dt;
            double limit = Req.Num("timeout") ?? 120;
            if (t > limit) return End("time is up");
            if (me.health < me.maxHealth / 4) return End("health is low: back off and eat");
            if (Game1.activeClickableMenu != null) return End("a menu opened");
            var loc = me.currentLocation;
            if (target == null || target.Health <= 0 || !loc.characters.Contains(target))
            {
                if (target != null && target.Health <= 0) kills++;
                target = loc.characters.OfType<StardewValley.Monsters.Monster>()
                    .Where(m => m.Health > 0 && !m.IsInvisible && Util.Dist(m.TilePoint, me.TilePoint) <= radius)
                    .OrderBy(m => Util.Dist(m.TilePoint, me.TilePoint)).FirstOrDefault();
                walk = null;
                if (target == null)
                {
                    int hidden = loc.characters.OfType<StardewValley.Monsters.Monster>().Count(m => m.Health > 0);
                    return End(kills > 0 ? null : hidden > 0 ? $"no monster in reach right now ({hidden} elsewhere here, maybe hidden underground or out of radius)" : "no monsters nearby");
                }
            }
            var mc = target.GetBoundingBox().Center; var pc = me.GetBoundingBox().Center;
            float dist = Vector2.Distance(new Vector2(mc.X, mc.Y), new Vector2(pc.X, pc.Y));
            if (dist <= 100)
            {
                if (walk != null) { walk.Cancel("in reach"); walk = null; me.controller = null; }
                if (swingCool > 0 || Act.Busy(me)) return false;
                if (me.CurrentToolIndex != weaponSlot) Util.Select(me, weaponSlot);
                int dir = Math.Abs(mc.X - pc.X) > Math.Abs(mc.Y - pc.Y) ? (mc.X > pc.X ? 1 : 3) : (mc.Y > pc.Y ? 2 : 0);
                me.faceDirection(dir);
                me.lastClick = new Vector2(mc.X, mc.Y);
                me.BeginUsingTool();
                swings++; swingCool = 0.45;
                return false;
            }
            if (walk == null || walk.Result != null)
                walk = new GotoJob(null, new Dest { Label = target.Name, Loc = loc.NameOrUniqueName, Tile = target.TilePoint, Adjacent = true }, 8) { Silent = true };
            walk.Tick(dt);
            return false;
        }

        bool End(string why)
        {
            var me = Game1.player;
            me.controller = null;
            var o = new JObject { ["result"] = "done", ["kills"] = kills, ["swings"] = swings, ["health_lost"] = hp0 - me.health };
            if (why != null) o["stopped_because"] = why;
            int left = me.currentLocation.characters.OfType<StardewValley.Monsters.Monster>().Count(m => m.Health > 0);
            if (left > 0) o["monsters_left_here"] = left;
            return Done(o);
        }
    }
}
