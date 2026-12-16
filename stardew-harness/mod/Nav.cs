using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using StardewValley;
using StardewValley.Pathfinding;

namespace SdvHarness
{
    /// <summary>A way out of a location: a warp you walk onto, or a door you use.</summary>
    public class Exit
    {
        public string From, To;
        public Point Tile, Arrive;
        public bool Door;
        public string Action;

        /// <summary>Why this door would not open right now, or null. Mirrors GameLocation.lockedDoorWarp's checks.</summary>
        public string ClosedReason()
        {
            if (Action == null) return null;
            var a = Action.Split(' ');
            if (a[0] != "LockedDoorWarp" || a.Length < 6) return null;
            if (!int.TryParse(a[4], out int open) || !int.TryParse(a[5], out int close)) return null;
            if (Game1.player.HasTownKey) return null;
            if (a[3] == "SeedShop" && Game1.shortDayNameFromDayOfSeason(Game1.dayOfMonth) == "Wed" && !Utility.HasAnyPlayerSeenEvent("191393"))
                return "closed: Pierre's is closed on Wednesdays";
            if (a[3] == "FishShop" && Game1.player.mailReceived.Contains("willyHours")) open = 800;
            int t = Game1.timeOfDay;
            if (t < open || t >= close) return $"closed now (open {Util.Time(open)} to {Util.Time(close)})";
            if (a.Length >= 8 && int.TryParse(a[7], out int minF) && minF > 0)
            {
                var loc = Game1.getLocationFromName(From);
                bool winter = loc != null && loc.IsWinterHere();
                if (!winter && (!Game1.player.friendshipData.TryGetValue(a[6], out var f) || f.Points < minF))
                    return $"locked: needs {minF / 250} hearts with {a[6]}";
            }
            return null;
        }
    }

    public static class Nav
    {
        public static List<Exit> ExitsOf(GameLocation loc)
        {
            var list = new List<Exit>();
            if (loc == null) return list;
            string from = loc.NameOrUniqueName;
            foreach (var w in loc.warps)
            {
                if (w.npcOnly.Value) continue;
                if (WarpPathfindingCache.GenderRestrictions.TryGetValue(w.TargetName, out var g) && g != Game1.player.Gender) continue;
                string to = w.TargetName == "BoatTunnel" ? "BoatTunnel" : w.TargetName;
                list.Add(new Exit { From = from, To = to, Tile = new Point(w.X, w.Y), Arrive = RealArrival(from, to, new Point(w.TargetX, w.TargetY)) });
            }
            foreach (var kv in loc.doors.Pairs)
            {
                var p = kv.Key;
                string act = World.TileAction(loc, p.X, p.Y);
                if (act != null && (act.StartsWith("WarpWomensLocker") || act.StartsWith("WarpMensLocker")))
                    if ((act.StartsWith("WarpWomensLocker") && Game1.player.IsMale) || (act.StartsWith("WarpMensLocker") && !Game1.player.IsMale)) continue;
                var warp = loc.getWarpFromDoor(p, Game1.player);
                if (warp == null) continue;
                list.Add(new Exit { From = from, To = warp.TargetName, Tile = p, Arrive = new Point(warp.TargetX, warp.TargetY), Door = true, Action = act });
            }
            foreach (var b in loc.buildings)
            {
                var inside = b.GetIndoors();
                if (inside == null || b.daysOfConstructionLeft.Value > 0) continue;
                var door = b.getPointForHumanDoor();
                var arrive = inside.warps.Count > 0 ? new Point(inside.warps[0].X, inside.warps[0].Y - 1) : Point.Zero;
                list.Add(new Exit { From = from, To = inside.NameOrUniqueName, Tile = door, Arrive = arrive, Door = true });
            }
            return list;
        }

        /// <summary>Where a warp really puts the player. Game1.warpFarmer moves some arrivals: the Farm's entries on
        /// farm maps other than the standard one (the warps still say 79,17 / 40,0 / ...), and the bus stop's left edge.</summary>
        public static Point RealArrival(string from, string to, Point t)
        {
            if (to == "BusStop") return t.X < 10 ? new Point(10, t.Y) : t;
            if (to != "Farm") return t;
            var farm = Game1.getFarm();
            Point p;
            switch (from)
            {
                case "FarmCave":
                    if (t != new Point(34, 6)) break;
                    if (farm.TryGetMapPropertyAs("FarmCaveEntry", out p, required: false)) return p;
                    if (Game1.whichFarm == 6) return new Point(34, 16);
                    if (Game1.whichFarm == 5) return new Point(30, 36);
                    break;
                case "Forest":
                    if (t != new Point(41, 64)) break;
                    if (farm.TryGetMapPropertyAs("ForestEntry", out p, required: false)) return p;
                    if (Game1.whichFarm == 6) return new Point(82, 103);
                    if (Game1.whichFarm == 5) return new Point(40, 64);
                    break;
                case "BusStop":
                    if (t == new Point(79, 17) && farm.TryGetMapPropertyAs("BusStopEntry", out p, required: false)) return p;
                    break;
                case "Backwoods":
                    if (t == new Point(40, 0) && farm.TryGetMapPropertyAs("BackwoodsEntry", out p, required: false)) return p;
                    break;
            }
            return t;
        }

        /// <summary>Plan the chain of exits from here to a location (Dijkstra; cost = rough walking distance).</summary>
        public static List<Exit> Route(GameLocation start, Point startTile, string targetLoc, Point? targetTile, HashSet<string> avoid, out string why)
        {
            why = null;
            if (start.NameOrUniqueName == targetLoc) return new List<Exit>();
            var best = new Dictionary<string, int>();
            var prev = new Dictionary<string, (string node, Exit exit)>();
            var pq = new PriorityQueue<(string loc, Point at, string key), int>();
            string startKey = start.NameOrUniqueName + "@" + startTile;
            best[startKey] = 0;
            pq.Enqueue((start.NameOrUniqueName, startTile, startKey), 0);
            string goalKey = null; int goalCost = int.MaxValue;
            var closedSeen = new List<string>();
            string closedTarget = null;
            int expansions = 0;
            while (pq.TryDequeue(out var cur, out int cost))
            {
                if (cost > best[cur.key]) continue;
                if (cost >= goalCost) break;
                if (++expansions > 4000) break;
                var loc = Game1.getLocationFromName(cur.loc);
                if (loc == null) continue;
                foreach (var e in ExitsOf(loc))
                {
                    if (avoid != null && avoid.Contains(ExitKey(e))) continue;
                    // Walking back into where we started never helps: we're already there. (Allowing it once made
                    // farmhands bounce Farm <-> BusStop for minutes, chasing an arrival tile the game never uses.)
                    if (e.To == start.NameOrUniqueName) continue;
                    var shut = e.ClosedReason();
                    if (shut != null)
                    {
                        if (e.To == targetLoc && closedTarget == null) closedTarget = $"{targetLoc} is {shut}. Its door is in {e.From} at [{e.Tile.X},{e.Tile.Y}] (goto location={e.From} tile=[{e.Tile.X},{e.Tile.Y + 1}] to wait outside)";
                        closedSeen.Add($"{e.To} from {e.From}: {shut}");
                        continue;
                    }
                    int c = cost + Util.Dist(cur.at, e.Tile) + (e.Door ? 8 : 2);
                    string key = e.To + "@" + e.Arrive;
                    if (e.To == targetLoc)
                    {
                        int total = c + (targetTile.HasValue ? Util.Dist(e.Arrive, targetTile.Value) : 0);
                        if (total < goalCost)
                        {
                            goalCost = total; goalKey = key;
                            best[key] = c; prev[key] = (cur.key, e);
                        }
                        continue;
                    }
                    if (best.TryGetValue(key, out int old) && old <= c) continue;
                    best[key] = c; prev[key] = (cur.key, e);
                    pq.Enqueue((e.To, e.Arrive, key), c);
                }
            }
            if (goalKey == null)
            {
                if (closedTarget != null) { why = closedTarget; return null; }
                why = $"no known way from {start.NameOrUniqueName} to {targetLoc}";
                if (closedSeen.Count > 0) why += "; closed doors on the way: " + string.Join("; ", closedSeen.Distinct().Take(4));
                return null;
            }
            var route = new List<Exit>();
            for (string k = goalKey; k != startKey; k = prev[k].node) route.Add(prev[k].exit);
            route.Reverse();
            return route;
        }

        public static string ExitKey(Exit e) => e.From + ">" + e.To + "@" + e.Tile;

        /// <summary>A* over the location's tiles. Goals may be impassable (doors, map-edge warps); everything else must be walkable.</summary>
        /// <summary>Closed interior doors the player may open (bedroom doors need 2 hearts with whoever lives there).</summary>
        public static Dictionary<Point, string> Doors(GameLocation loc, Farmer me, List<string> locked = null)
        {
            var d = new Dictionary<Point, string>();
            foreach (var kv in loc.interiorDoors.Pairs)
            {
                if (kv.Value) continue; // already open
                string act = World.TileAction(loc, kv.Key.X, kv.Key.Y);
                var names = act != null && act.StartsWith("Door") ? act.Split(' ').Skip(1).Where(n => n.Length > 0).ToList() : new List<string>();
                bool ok = names.Count == 0 || names.Any(n => me.getFriendshipHeartLevelForNPC(n) >= 2 || me.mailReceived.Contains("doorUnlock" + n));
                if (ok) d[kv.Key] = "door";
                else locked?.Add($"{string.Join("/", names)}'s room at {Util.PS(kv.Key)} (needs 2 hearts)");
            }
            return d;
        }

        /// <summary>Debris the player could clear with a tool they carry: weeds (scythe), stones (pickaxe), twigs (axe).</summary>
        public static Dictionary<Point, string> Breakable(GameLocation loc, Farmer me)
        {
            var d = Doors(loc, me);
            bool scythe = Util.FindSlot(me, "scythe") >= 0, pick = Util.FindSlot(me, "pickaxe") >= 0, axe = Util.FindSlot(me, "axe") >= 0;
            foreach (var kv in loc.objects.Pairs)
            {
                var o = kv.Value; var p = new Point((int)kv.Key.X, (int)kv.Key.Y);
                if (o.IsWeeds() && (scythe || pick)) d[p] = scythe ? "scythe" : "pickaxe";
                else if (o.IsBreakableStone() && pick) d[p] = "pickaxe";
                else if (o.IsTwig() && axe) d[p] = "axe";
            }
            return d;
        }

        public static Stack<Point> FindPath(GameLocation loc, Point start, ICollection<Point> goals, int limit = 30000, Dictionary<Point, string> breakable = null)
        {
            if (goals.Count == 0) return null;
            if (goals.Contains(start)) return new Stack<Point>(new[] { start });
            int w = loc.Map.Layers[0].LayerWidth, h = loc.Map.Layers[0].LayerHeight;
            var pass = new Dictionary<Point, bool>();
            // Villagers and monsters stand in the way (the farmer can't walk through them); other farmers can be passed.
            foreach (var c in loc.characters) if (!goals.Contains(c.TilePoint) && c.TilePoint != start) pass[c.TilePoint] = false;
            bool Passable(Point p)
            {
                if (goals.Contains(p)) return true;
                if (breakable != null && breakable.ContainsKey(p)) return true;
                if (p.X < 0 || p.Y < 0 || p.X >= w || p.Y >= h) return false;
                if (!pass.TryGetValue(p, out bool ok)) pass[p] = ok = World.IsPassable(loc, p.X, p.Y);
                return ok;
            }
            int H(Point p) { int m = int.MaxValue; foreach (var g in goals) m = Math.Min(m, Util.Dist(p, g)); return m; }
            var open = new PriorityQueue<Point, int>();
            var gScore = new Dictionary<Point, int> { [start] = 0 };
            var came = new Dictionary<Point, Point>();
            open.Enqueue(start, H(start));
            int n = 0;
            while (open.TryDequeue(out var cur, out _))
            {
                if (goals.Contains(cur))
                {
                    var path = new List<Point> { cur };
                    while (came.TryGetValue(cur, out var pr)) { cur = pr; path.Add(cur); }
                    path.Reverse();
                    var st = new Stack<Point>();
                    for (int i = path.Count - 1; i >= 0; i--) st.Push(path[i]);
                    return st;
                }
                if (++n > limit) return null;
                int g0 = gScore[cur];
                for (int d = 0; d < 4; d++)
                {
                    var nb = new Point(cur.X + Util.DirOffsets[d].X, cur.Y + Util.DirOffsets[d].Y);
                    if (!Passable(nb)) continue;
                    int g = g0 + (breakable != null && breakable.ContainsKey(nb) ? 6 : 1);
                    if (gScore.TryGetValue(nb, out int old) && old <= g) continue;
                    gScore[nb] = g; came[nb] = cur;
                    open.Enqueue(nb, g + H(nb));
                }
            }
            return null;
        }

        /// <summary>Walkable tiles next to a target, best first (the side facing the player, then below).</summary>
        public static List<Point> Around(GameLocation loc, Point t, Point from)
        {
            var list = new List<Point>();
            foreach (var o in new[] { new Point(0, 1), new Point(-1, 0), new Point(1, 0), new Point(0, -1) })
            {
                var p = new Point(t.X + o.X, t.Y + o.Y);
                if (World.IsPassable(loc, p.X, p.Y) || p == from) list.Add(p);
            }
            return list.OrderBy(p => Util.Dist(p, from)).ToList();
        }
    }

    /// <summary>Where a goto is headed. Exactly one of the target kinds is set.</summary>
    public class Dest
    {
        public string Label;
        public string Loc;           // location name
        public Point? Tile;          // tile in Loc (null = just arrive in the location)
        public bool Adjacent;        // stop next to Tile and face it (counters, objects, people)
        public string NpcName;       // follow a villager wherever they are
        public long? FarmerId;       // another player
        public int Facing = -1;      // final facing when not adjacent

        public JObject Json()
        {
            var o = new JObject { ["label"] = Label };
            if (Loc != null) o["location"] = Loc;
            if (Tile.HasValue) o["tile"] = Util.P(Tile.Value);
            return o;
        }
    }

    /// <summary>Walks to a destination across maps: plans exits, walks each leg with the game's PathFindController, uses doors.</summary>
    public class GotoJob : Job
    {
        readonly Dest dest;
        public string Label => dest.Label;
        readonly double timeout;
        readonly HashSet<string> avoid = new HashSet<string>();
        readonly HashSet<Point> badTiles = new HashSet<Point>();
        readonly Dictionary<string, int> visits = new Dictionary<string, int>();
        List<Exit> route;
        GameLocation legLoc;
        Point legGoal;          // tile we walk to in this location
        bool legGoalSet;
        int replans, stuckTicks, doorWait, nudge;
        double elapsed;
        Vector2 lastPos;
        int noMoveTicks;
        readonly List<string> log = new List<string>();
        Point? npcTileWhenPlanned;
        public string Status = "walking";
        public bool ClearDebris = true;
        int counterFacing = -1;
        public Places.Counter AtCounter;
        public bool NoCounter;
        Point? clearTile; string clearTool; ActJob clearing;
        int cleared;

        public GotoJob(Req req, Dest dest, double timeout) : base(req)
        {
            this.dest = dest;
            this.timeout = timeout;
        }

        public override string Describe() => $"going to {dest.Label}";

        GameLocation Here => Game1.player.currentLocation;

        (string loc, Point? tile, bool adjacent) CurrentTarget()
        {
            if (dest.NpcName != null)
            {
                // Only someone who was seen here, and is still here: once they walk out, they have to be found again.
                var live = Here.characters.FirstOrDefault(c => c.Name == dest.NpcName);
                if (live == null) return (null, null, false);
                counterFacing = -1;
                if (!NoCounter)
                {
                    // A shopkeeper behind their counter is served across it, from the customer side.
                    var counter = Places.CounterOf(live, Here);
                    if (counter != null && World.IsPassable(Here, counter.Stand.X, counter.Stand.Y))
                    {
                        counterFacing = counter.FaceDir;
                        AtCounter = counter;
                        return (Here.NameOrUniqueName, counter.Stand, false);
                    }
                }
                return (Here.NameOrUniqueName, live.TilePoint, true);
            }
            if (dest.FarmerId.HasValue)
            {
                var f = Game1.getOnlineFarmers().FirstOrDefault(x => x.UniqueMultiplayerID == dest.FarmerId.Value);
                if (f == null || f.currentLocation == null) return (null, null, false);
                return (f.currentLocation.NameOrUniqueName, f.TilePoint, true);
            }
            return (dest.Loc, dest.Tile, dest.Adjacent);
        }

        public override bool Tick(double dt)
        {
            elapsed += dt;
            var me = Game1.player;
            if (elapsed > timeout) return Finish("timeout", $"gave up after {timeout:0}s");
            if (Game1.eventUp) return Finish("interrupted", "a cutscene/event started (see menu in sdv_state; sdv_menu skip may skip it)");
            if (Game1.activeClickableMenu != null || Game1.dialogueUp)
            {
                // Doors that refuse to open put up a message box: report it.
                return Finish("interrupted", "a menu or dialogue opened: " + Menus.Summary());
            }
            if (Game1.isWarping || Game1.fadeToBlack || Game1.locationRequest != null || me.currentLocation == null)
            {
                // A warp is underway: stop walking, or the path follower re-sends the warp every frame until it lands
                // (about a second for a farmhand, who has to ask the host) and floods the host with warp requests.
                if (me.controller != null) { me.controller = null; me.Halt(); }
                return false;
            }
            if (!me.CanMove && me.controller == null) { if (++stuckTicks > 600) return Finish("stuck", "the player cannot move (busy?)"); return false; }

            var (tloc, ttile, adj) = CurrentTarget();
            if (tloc == null) return Finish("target_gone", dest.NpcName != null ? $"{dest.Label} walked out of {Util.LocLabel(Here)}: you'd have to find them again" : $"can't find {dest.Label} right now");

            // Arrived?
            if (Here.NameOrUniqueName == tloc)
            {
                if (!ttile.HasValue)
                {
                    StopWalking();
                    return Finish("arrived", null);
                }
                var tp = me.TilePoint;
                bool there = adj ? Util.Dist(tp, ttile.Value) == 1 : tp == ttile.Value;
                if (there && me.controller == null)
                {
                    if (adj) me.faceDirection(Util.DirTo(tp, ttile.Value));
                    else if (counterFacing >= 0) me.faceDirection(counterFacing);
                    else if (dest.Facing >= 0) me.faceDirection(dest.Facing);
                    return Finish("arrived", null);
                }
                // Moving targets: replan when the target walked off.
                if (adj && npcTileWhenPlanned.HasValue && Util.Dist(npcTileWhenPlanned.Value, ttile.Value) > 1 && me.controller != null)
                {
                    me.controller = null;
                    legGoalSet = false;
                }
            }

            if (legLoc != Here)
            {
                legGoalSet = false; route = null; legLoc = Here; noMoveTicks = 0;
                // Safety net: a route never needs a map three times. Stop instead of bouncing between two load zones.
                string here = Here.NameOrUniqueName;
                visits[here] = visits.TryGetValue(here, out int v) ? v + 1 : 1;
                if (visits[here] >= 3) return Finish("stuck", $"kept coming back to {Util.LocLabel(Here)} (went back and forth between maps); stopped here");
            }

            if (me.controller != null)
            {
                // Watch progress; PathFindController gives up by itself after 5 s without moving.
                if (me.Position == lastPos) noMoveTicks++; else noMoveTicks = 0;
                lastPos = me.Position;
                if (noMoveTicks > 120)
                {
                    me.controller = null;
                    noMoveTicks = 0;
                    return Replan("blocked while walking");
                }
                return false;
            }

            if (!legGoalSet)
            {
                if (Here.NameOrUniqueName != tloc)
                {
                    route = Nav.Route(Here, me.TilePoint, tloc, ttile, avoid, out string why);
                    if (route == null) return Finish("no_route", why);
                    if (route.Count == 0) return Finish("no_route", "already here?");
                    var e = route[0];
                    legGoal = e.Door ? DoorStand(e) : e.Tile;
                    log.Add($"{Util.LocLabel(Here)} -> {Util.LocLabel(Game1.getLocationFromName(e.To)) ?? e.To}");
                }
                else
                {
                    legGoal = ttile.Value;
                    npcTileWhenPlanned = adj ? ttile : null;
                }
                legGoalSet = true;
                doorWait = 0; nudge = 0;

                List<Point> goals;
                if (Here.NameOrUniqueName == tloc && adj) goals = Nav.Around(Here, legGoal, me.TilePoint).Where(p => !badTiles.Contains(p)).ToList();
                else goals = new List<Point> { legGoal };
                if (goals.Count == 0) return Finish("no_path", $"nothing walkable next to {Util.PS(legGoal)}");
                var path = Nav.FindPath(Here, me.TilePoint, goals);
                if (path == null)
                {
                    // Boxed in by closed doors or weeds/stones/twigs: plan through them, open/clear the first one in the way.
                    var brk = ClearDebris ? Nav.Breakable(Here, me) : Nav.Doors(Here, me);
                    var p2 = brk.Count > 0 ? Nav.FindPath(Here, me.TilePoint, goals, breakable: brk) : null;
                    if (p2 != null)
                    {
                        var list = p2.ToList();
                        int k = list.FindIndex(pt => brk.ContainsKey(pt));
                        if (k > 0)
                        {
                            clearTile = list[k]; clearTool = brk[list[k]];
                            var prefix = new Stack<Point>();
                            for (int i = k - 1; i >= 0; i--) prefix.Push(list[i]);
                            path = prefix;
                        }
                    }
                }
                if (path == null)
                {
                    if (route != null && route.Count > 0 && Here.NameOrUniqueName != tloc) { avoid.Add(Nav.ExitKey(route[0])); return Replan($"no walkable path to the exit toward {route[0].To}"); }
                    var locked = new List<string>();
                    Nav.Doors(Here, me, locked);
                    return Finish("no_path", $"no walkable path to {Util.PS(legGoal)} in {Util.LocLabel(Here)}" + (locked.Count > 0 ? "; locked rooms here: " + string.Join(", ", locked) : ""));
                }
                if (path.Count > 1)
                {
                    me.setRunning(true);
                    var end = path.Last();
                    // PathFindController expects the path without our own tile.
                    path.Pop();
                    me.controller = new PathFindController(path, Here, me, end) { allowPlayerPathingInEvent = false };
                    lastPos = me.Position;
                    noMoveTicks = 0;
                }
                return false;
            }

            // Something in the way to clear first.
            if (clearing != null)
            {
                clearing.Tick(dt);
                if (clearing.Result == null) return false;
                bool ok = Work.Verify("clear", Here, clearTile.Value);
                clearing = null; clearTile = null;
                if (ok) cleared++;
                else return Replan("could not clear the way");
                legGoalSet = false;
                return false;
            }
            if (clearTile.HasValue && clearTool == "door")
            {
                if (Util.Dist(me.TilePoint, clearTile.Value) != 1) { clearTile = null; legGoalSet = false; return false; }
                if (doorWait == 0) Act.PressAction(clearTile.Value);
                bool open = Here.interiorDoors.TryGetValue(clearTile.Value, out bool isOpen) && isOpen;
                if (open || ++doorWait > 60)
                {
                    clearTile = null; doorWait = 0; legGoalSet = false;
                    if (!open) return Replan("a door would not open");
                }
                return false;
            }
            if (clearTile.HasValue)
            {
                if (Util.Dist(me.TilePoint, clearTile.Value) != 1) { clearTile = null; legGoalSet = false; return false; }
                int slot = Util.FindSlot(me, clearTool);
                if (slot >= 0) Util.Select(me, slot);
                clearing = new ActJob(null, true, clearTile, null, 1, true) { Silent = true };
                return false;
            }

            // Leg finished walking (controller null). Doors need using; edge warps sometimes need a final push.
            if (Here.NameOrUniqueName != tloc && route != null && route.Count > 0)
            {
                var e = route[0];
                var tp = me.TilePoint;
                if (e.Door)
                {
                    if (Util.Dist(tp, e.Tile) > 1) { legGoalSet = false; if (++replans > 8) return Finish("stuck", "could not reach the door"); return false; }
                    if (doorWait == 0)
                    {
                        me.faceDirection(Util.DirTo(tp, e.Tile));
                        Act.PressAction(e.Tile);
                    }
                    if (++doorWait > 120)
                    {
                        avoid.Add(Nav.ExitKey(e));
                        return Replan($"door to {e.To} did not open");
                    }
                    return false;
                }
                // Walk-over warp: step into it (warps only fire while moving). Warps at the map edge sit just outside the map.
                if (++nudge > 3) { avoid.Add(Nav.ExitKey(e)); return Replan($"warp to {e.To} did not trigger"); }
                var step = e.Tile;
                if (tp == e.Tile) { var o = Util.DirOffsets[EdgeDir(Here, e.Tile, me.FacingDirection)]; step = new Point(e.Tile.X + o.X, e.Tile.Y + o.Y); }
                if (Util.Dist(tp, step) > 1) { legGoalSet = false; return false; }
                me.setRunning(true);
                me.controller = new PathFindController(new Stack<Point>(new[] { step }), Here, me, step);
                lastPos = me.Position; noMoveTicks = 0;
                return false;
            }

            // In the target location but not there yet: path again (target moved, or we got pushed).
            legGoalSet = false;
            if (++replans > 12) return Finish("stuck", "kept failing to reach the target");
            return false;
        }

        bool Replan(string why)
        {
            log.Add(why);
            legGoalSet = false;
            if (++replans > 12) return Finish("stuck", why);
            return false;
        }

        static Point DoorStand(Exit e)
        {
            // Doors are entered from below in almost every map.
            var loc = Game1.getLocationFromName(e.From);
            var below = new Point(e.Tile.X, e.Tile.Y + 1);
            if (loc == null || World.IsPassable(loc, below.X, below.Y)) return below;
            foreach (var p in Nav.Around(loc, e.Tile, below)) return p;
            return below;
        }

        static int EdgeDir(GameLocation loc, Point t, int fallback)
        {
            int w = loc.Map.Layers[0].LayerWidth, h = loc.Map.Layers[0].LayerHeight;
            if (t.X <= 0) return 3;
            if (t.X >= w - 1) return 1;
            if (t.Y <= 0) return 0;
            if (t.Y >= h - 1) return 2;
            return fallback;
        }


        void StopWalking()
        {
            var me = Game1.player;
            me.controller = null;
            me.Halt();
        }

        bool Finish(string status, string detail)
        {
            var me = Game1.player;
            if (status != "arrived") { me.controller = null; me.Halt(); }
            me.Halt();
            Status = status;
            var o = new JObject { ["result"] = status, ["destination"] = dest.Label, ["seconds"] = Math.Round(elapsed, 1) };
            if (detail != null) o["detail"] = detail;
            if (log.Count > 0) o["route"] = new JArray(log.Distinct());
            if (cleared > 0) o["cleared_on_the_way"] = cleared;
            if (status == "arrived")
            {
                var off = Util.DirOffsets[Math.Clamp(me.FacingDirection, 0, 3)];
                o["facing_tile"] = Util.P(new Point(me.TilePoint.X + off.X, me.TilePoint.Y + off.Y));
                o["location"] = Util.LocLabel(me.currentLocation);
            }
            Reply(o);
            return true;
        }

        public override void Cancel(string why)
        {
            clearing?.Cancel(why);
            StopWalking();
            base.Cancel(why);
        }
    }
}
