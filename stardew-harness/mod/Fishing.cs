using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Tools;

namespace SdvHarness
{
    /// <summary>Presses real buttons through SMAPI's input layer (for things the game only reads from input, like the fishing bar).</summary>
    public static class InputSim
    {
        static MethodInfo overrideButton;

        /// <summary>Hold the use-tool key for the next game tick. Call every tick to keep holding.</summary>
        /// <summary>
        /// The game aims tools and casts at the mouse while the cursor is visible. An AI copy's mouse just sits in a
        /// corner, so hide the cursor: the game then aims where the farmer faces, as with a controller.
        /// </summary>
        public static void HideCursor()
        {
            Game1.mouseCursorTransparency = 0f;
            Game1.wasMouseVisibleThisFrame = false;
            Game1.lastCursorMotionWasMouse = false;
        }

        public static void HoldUseTool()
        {
            HideCursor();
            var input = Game1.input;
            overrideButton ??= input.GetType().GetMethod("OverrideButton", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var key = Game1.options.useToolButton.FirstOrDefault(b => b.key != Microsoft.Xna.Framework.Input.Keys.None).key;
            overrideButton?.Invoke(input, new object[] { key.ToSButton(), true });
        }
    }

    /// <summary>
    /// Fishing: go to water, cast, hook a nibble, collect the catch, for several casts. The fight is the AI's to play: the
    /// bar freezes at each read and the AI guesses the fish's next move (reel = it rises, hold = it holds still, slack = it
    /// dives). The fish then makes a move by its real habits (sinkers dive, floaters rise, darters switch, harder fish are
    /// more erratic), the bar follows it or misses, and the catch meter fills or drains: full lands it, empty loses it.
    /// </summary>
    public class FishJob : Job
    {
        /// <summary>While true the open bobber bar doesn't update: fish, bar and catch meter wait for the AI's call.</summary>
        public static bool Freeze;
        /// <summary>During a stretch: where the fish swims to, and the catch meter (the AI's calls decide it, not the bar).</summary>
        public static float? DriveFish, Meter;

        public static bool BarUpdatePrefix(BobberBar __instance)
        {
            if (Freeze) return false;
            if (DriveFish is float to) { __instance.bobberTargetPosition = to; __instance.floaterSinkerAcceleration = 0; }
            if (Meter is float m) __instance.distanceFromCatching = m;
            return true;
        }

        public static void ReleaseBar() { Freeze = false; DriveFish = null; Meter = null; }

        const double FirstLook = 1.0;   // seconds of real play after the hook, before the first read
        const double Stretch = 1.5;     // seconds each call plays out before the next read
        const float Step = 140f;        // how far one move takes the fish (the track is 0-532, 0 = top)
        static readonly string[] Plays = { "reel", "hold", "slack" };
        bool waitingPlay;
        string mode;                    // auto (first look), or the AI's call: reel, hold, slack
        string cur;                     // what the fish is doing now: up, down, still
        string verdict;                 // the last call against what the fish did: right, half, wrong
        double stretchT, waitT;
        float anchor, meter, meterFrom, meterTo, fishFrom;
        readonly List<string> moves = new List<string>();
        readonly List<float> track = new List<float>();
        int reads;
        public bool WaitingForPlay => waitingPlay;
        int phase;          // 0 walk, 1 cast, 2 charge, 3 wait for bite, 4 minigame, 5 collect
        double t, total;
        GotoJob walk;
        Point? water;           // asked-for water tile (optional)
        Point? spot; int spotDir = -1;
        readonly HashSet<Point> badSpots = new HashSet<Point>();
        int landMisses, castTries, failedCasts, logTick;
        string lastFail;
        double powerNow;
        int startTime;
        readonly int casts;
        int cast;
        readonly double power;
        readonly JArray catches = new JArray();
        Dictionary<string, int> before;
        bool sawBar;
        float meterEnd = -1;   // the catch meter when the fight ended: full = landed, empty = it got away
        int barTicksIn, barTicks;

        public FishJob(Req r) : base(r)
        {
            casts = Math.Clamp(r.Int("casts") ?? 1, 1, 20);
            power = Math.Clamp(r.Num("power") ?? 0.9, 0.1, 1.0);
            water = Util.ParsePoint(r.Args["tile"]);
            powerNow = power;
            startTime = Game1.timeOfDay;
        }

        /// <summary>A walkable shore tile with open water straight ahead for a few tiles (so a cast lands in water), nearest first.</summary>
        public static (Point spot, int dir)? FindSpot(GameLocation loc, Point from, Point? near, HashSet<Point> bad, int radius = 70)
        {
            if (!loc.canFishHere()) return null;
            var c = near ?? from;
            int w = loc.Map.Layers[0].LayerWidth, h = loc.Map.Layers[0].LayerHeight;
            var cands = new List<(Point p, int d, int score)>();
            for (int y = Math.Max(0, c.Y - radius); y < Math.Min(h, c.Y + radius); y++)
                for (int x = Math.Max(0, c.X - radius); x < Math.Min(w, c.X + radius); x++)
                {
                    var p = new Point(x, y);
                    if (bad.Contains(p) || loc.isWaterTile(x, y) || !World.IsPassable(loc, x, y)) continue;
                    for (int d = 0; d < 4; d++)
                    {
                        // Water from the shore out, and fishable where a cast lands (about 3-4 tiles out at power 0.9;
                        // water right at the shore is often marked no-fishing).
                        bool ok = true;
                        for (int k = 1; k <= 4 && ok; k++)
                        {
                            int tx = x + Util.DirOffsets[d].X * k, ty = y + Util.DirOffsets[d].Y * k;
                            ok = loc.isWaterTile(tx, ty) && (k < 3 || (loc.isOpenWater(tx, ty) && loc.isTileFishable(tx, ty)));
                        }
                        if (ok) cands.Add((p, d, Util.Dist(p, c) + Util.Dist(p, from) / 4));
                    }
                }
            // Nearest reachable first. Spots behind water (the beach past the broken bridge) can't be walked to, so skip
            // a whole area once one spot in it proved unreachable.
            var dead = new List<Point>();
            int tries = 0;
            foreach (var cand in cands.OrderBy(x => x.score))
            {
                if (dead.Any(d => Util.Dist(d, cand.p) <= 6)) continue;
                if (++tries > 30) break;
                if (Nav.FindPath(loc, from, new List<Point> { cand.p }, 40000) != null) return (cand.p, cand.d);
                dead.Add(cand.p);
            }
            return null;
        }

        public override string Describe() => $"fishing (cast {cast + 1}/{casts})";

        FishingRod Rod => Game1.player.CurrentTool as FishingRod;

        static Dictionary<string, int> Counts(Farmer me)
        {
            var d = new Dictionary<string, int>();
            foreach (var it in me.Items) if (it != null) d[it.QualifiedItemId] = (d.TryGetValue(it.QualifiedItemId, out int n) ? n : 0) + it.Stack;
            return d;
        }

        public override bool Tick(double dt)
        {
            var me = Game1.player;
            t += dt;
            if (!waitingPlay) total += dt; // time spent thinking about a read doesn't count
            if (phase != 4) ReleaseBar();
            if (total > 60 * casts + 90) return End("took too long");
            if (failedCasts >= 3) return End($"3 casts in a row went wrong (last: {lastFail}); stopping so energy isn't wasted");
            if (phase >= 2 && ++logTick % 12 == 0 && Rod is FishingRod lr)
                ModEntry.Log($"fish p{phase} t={t:0.0} timing={lr.isTimingCast} pow={lr.castingPower:0.00} casting={lr.isCasting} air={lr.castedButBobberStillInAir} fishing={lr.isFishing} nibble={lr.isNibbling} using={me.UsingTool} bobber={lr.bobber.Value} st={(int)me.Stamina} face={me.FacingDirection}", StardewModdingAPI.LogLevel.Trace);
            switch (phase)
            {
                case 0:
                {
                    int slot = Util.FindSlot(me, "rod");
                    if (slot < 0) return Fail("no fishing rod (Willy gives you one: visit the fish shop on the beach)");
                    if (spot == null)
                    {
                        var found = FindSpot(me.currentLocation, me.TilePoint, water, badSpots);
                        if (found == null) return End(water != null ? $"no shore spot near {Util.PS(water.Value)} with open water in front" : "no reachable fishable water nearby: go to the beach, a river (town, forest) or the mountain lake");
                        spot = found.Value.spot; spotDir = found.Value.dir;
                        walk = null;
                    }
                    if (me.TilePoint != spot.Value)
                    {
                        walk ??= new GotoJob(null, new Dest { Label = "fishing spot", Loc = me.currentLocation.NameOrUniqueName, Tile = spot, Facing = spotDir }, 60) { Silent = true, ClearDebris = false };
                        walk.Tick(dt);
                        if (walk.Result == null) return false;
                        if ((string)walk.Result["result"] != "arrived") { badSpots.Add(spot.Value); spot = null; if (badSpots.Count > 4) return Done(new JObject { ["result"] = "could_not_reach_water", ["detail"] = walk.Result }); return false; }
                    }
                    Util.Select(me, slot);
                    me.faceDirection(spotDir);
                    phase = 1; t = 0;
                    return false;
                }
                case 1:
                {
                    var r0 = Rod;
                    if (r0 != null && me.UsingTool && (r0.isFishing || r0.castedButBobberStillInAir || r0.isCasting))
                    {
                        // Already cast (from before): just wait for the bite.
                        before ??= Counts(me);
                        phase = 3; t = 0;
                        return false;
                    }
                    if (Act.Busy(me)) { if (t > 5) return End("couldn't start casting (" + (r0 != null && me.UsingTool ? State.RodState(r0) : "busy") + ")"); return false; }
                    if (me.Stamina < 4) return End("too tired to fish");
                    if (me.freeSpotsInInventory() == 0) return End("inventory is full: a catch would be lost (sell, ship, store or drop something first)");
                    before = Counts(me);
                    sawBar = false; barTicks = barTicksIn = 0; meterEnd = -1;
                    me.faceDirection(spotDir);
                    Game1.wasMouseVisibleThisFrame = false;
                    me.lastClick = new Vector2((me.TilePoint.X + Util.DirOffsets[spotDir].X * 3) * 64 + 32, (me.TilePoint.Y + Util.DirOffsets[spotDir].Y * 3) * 64 + 32);
                    InputSim.HoldUseTool(); // press and hold the use-tool key, like a player charging a cast
                    castTries++;
                    phase = 2; t = 0;
                    return false;
                }
                case 2:
                {
                    var rod = Rod;
                    if (rod == null) return End("the rod was put away");
                    // Keep holding while the power bar charges, then let go near the asked power: the game casts on release.
                    if (!rod.isTimingCast && t < 1.5) { InputSim.HoldUseTool(); return false; }
                    if (!rod.isTimingCast)
                    {
                        if (castTries >= 3) return End($"the rod would not start a cast ({State.RodState(rod)}, energy {(int)me.Stamina})");
                        phase = 1; t = 0;
                        return false;
                    }
                    // Whatever turned us on the way in, cast toward the water.
                    if (me.FacingDirection != spotDir) me.FacingDirection = spotDir;
                    if (rod.CastDirection != spotDir) rod.CastDirection = spotDir;
                    if (rod.castingPower < powerNow && t < 3) { InputSim.HoldUseTool(); return false; }
                    castTries = 0;
                    phase = 3; t = 0; // not holding any more: released
                    return false;
                }
                case 3:
                {
                    var rod = Rod;
                    if (rod == null) return End("the rod was put away");
                    if (Game1.activeClickableMenu is BobberBar) { phase = 4; t = 0; return false; }
                    if (t > 3 && !me.UsingTool && !rod.isFishing && !rod.fishCaught && !rod.isReeling && Game1.activeClickableMenu == null)
                    {
                        // Landed on land: try a shorter cast, then another spot. Never repeat the same miss.
                        failedCasts++; lastFail = "the bobber didn't land in water";
                        landMisses++;
                        if (landMisses == 1) { powerNow = Math.Max(0.3, powerNow - 0.4); phase = 1; t = 0; return false; }
                        badSpots.Add(spot.Value); spot = null; landMisses = 0; powerNow = power;
                        phase = 0; t = 0;
                        return false;
                    }
                    if (rod.isNibbling && !rod.isReeling && !rod.hit)
                    {
                        Game1.wasMouseVisibleThisFrame = false;
                        Game1.pressUseToolButton(); // hook it
                        phase = 4; t = 0;
                        return false;
                    }
                    if ((int)(t * 60) % 300 == 0) ModEntry.Log($"fishing: {State.RodState(rod)} usingTool={me.UsingTool}");
                    if (t > 45)
                    {
                        Game1.pressUseToolButton(); // reel in, nothing bit
                        catches.Add(new JObject { ["cast"] = cast + 1, ["result"] = "nothing bit in 45 s" });
                        failedCasts++; lastFail = "nothing bit in 45 s";
                        phase = 5; t = 0;
                    }
                    return false;
                }
                case 4:
                {
                    if (Game1.activeClickableMenu is BobberBar bar)
                    {
                        if (!sawBar)
                        {
                            sawBar = true; mode = "auto"; stretchT = 0; track.Clear(); moves.Clear(); reads = 0;
                            meter = 0.3f; Meter = meter; DriveFish = null;
                        }
                        // Opening and closing animations (the catch or the escape) must run.
                        if (bar.fadeOut && sawBar) meterEnd = bar.distanceFromCatching;
                        if (bar.fadeIn || bar.fadeOut) { Freeze = false; return false; }
                        if (waitingPlay)
                        {
                            Freeze = true;
                            waitT += dt;
                            // Nobody answered for 2 minutes: keep the line steady rather than hold the game up forever.
                            if (waitT > 120) StartStretch(bar, "hold");
                            return false;
                        }
                        track.Add(bar.bobberPosition);
                        barTicks++;
                        if (bar.bobberInBar) barTicksIn++;
                        stretchT += dt;
                        if (mode != "auto")
                        {
                            // The meter slides to where the call took it; at the end of the stretch a full or empty meter ends the fight.
                            float k = (float)Math.Min(1, stretchT / Stretch);
                            meter = meterFrom + (meterTo - meterFrom) * k;
                            Meter = k >= 1 && meterTo >= 1 ? 1.01f : k >= 1 && meterTo <= 0 ? -0.01f : Math.Clamp(meter, 0.01f, 0.99f);
                        }
                        if (stretchT >= (mode == "auto" ? FirstLook : Stretch) && meterTo > 0 && meterTo < 1) { Checkpoint(bar); return false; }
                        if (mode == "auto" && stretchT >= FirstLook) { Checkpoint(bar); return false; }
                        Steer(bar);
                        return false;
                    }
                    ReleaseBar();
                    var rh = Rod;
                    if (!sawBar && rh != null && rh.isFishing && !rh.isNibbling && !rh.hit && !rh.isReeling && !rh.fishCaught && t > 0.5)
                    {
                        phase = 3; t = 0; // the hook missed (the nibble ended first): keep waiting for the next bite
                        return false;
                    }
                    if (!sawBar && t < 4) return false; // junk and some catches skip the minigame
                    phase = 5; t = 0;
                    return false;
                }
                case 5:
                {
                    var rod = Rod;
                    if (Game1.activeClickableMenu is ItemGrabMenu ig)
                    {
                        // Treasure chest: take everything that fits.
                        var inv = ig.ItemsToGrabMenu.actualInventory;
                        for (int i = 0; i < inv.Count && i < ig.ItemsToGrabMenu.inventory.Count; i++)
                            if (inv[i] != null && me.couldInventoryAcceptThisItem(inv[i])) Menus.Click(ig, ig.ItemsToGrabMenu.inventory[i]);
                        if (ig.readyToClose()) ig.exitThisMenu();
                        return false;
                    }
                    if (rod != null && (rod.fishCaught || rod.showingTreasure)) { if (t > 0.6) InputSim.HoldUseTool(); return false; }
                    if (me.UsingTool && t < 6) return false;
                    var after = Counts(me);
                    var got = new JArray();
                    foreach (var kv in after)
                    {
                        int n = kv.Value - (before.TryGetValue(kv.Key, out int b) ? b : 0);
                        if (n > 0) got.Add($"{n} x {ItemRegistry.GetDataOrErrorItem(kv.Key).DisplayName}");
                    }
                    if (catches.Count <= cast)
                    {
                        bool landed = meterEnd > 0.9f;
                        var c = new JObject { ["cast"] = cast + 1, ["result"] = got.Count > 0 ? "caught" : landed ? "landed it, but nothing came up" : (sawBar ? "hooked, but it got away" : "the hook missed") };
                        if (sawBar && meterEnd >= 0) c["meter_at_end"] = (int)Math.Round(meterEnd * 100);
                        if (got.Count > 0) { c["got"] = got; failedCasts = 0; }
                        if (reads > 0) c["reads"] = reads;
                        if (sawBar && barTicks > 0) c["fish_in_bar"] = $"{100 * barTicksIn / barTicks}% of the time (the catch meter fills while the fish is in the bar)";
                        catches.Add(c);
                    }
                    return NextCast();
                }
            }
            return false;
        }

        /// <summary>Move the bar: right on the fish when the call was right, late when half right, not at all when wrong.</summary>
        void Steer(BobberBar bar)
        {
            float barMid = bar.bobberBarPos + bar.bobberBarHeight / 2f;
            float fish = bar.bobberPosition + 16f;
            bool tight = mode == "auto" || verdict == "right";
            if (tight || (verdict == "half" && Math.Abs(fish - anchor) > bar.bobberBarHeight * 0.45f)) anchor = fish;
            // Aim the bar's middle at the anchor, leading by the bar's speed. Holding the key lifts the bar; y grows downward.
            if (barMid + bar.bobberBarSpeed * 8f > anchor) InputSim.HoldUseTool();
        }

        static string Move(float dy) => Math.Abs(dy) < 12 ? "still" : dy < 0 ? "up" : "down";

        /// <summary>What the fish does next, by its habits: P(up, down, still). Harder fish are more erratic.</summary>
        static Dictionary<string, double> Habits(int motionType, float difficulty, string cur, float pos)
        {
            string opp = cur == "up" ? "down" : cur == "down" ? "up" : null;
            var p = new Dictionary<string, double> { ["up"] = 0, ["down"] = 0, ["still"] = 0 };
            switch (motionType)
            {
                case BobberBar.smooth: p[cur] = .80; break;
                case BobberBar.dart: if (opp != null) { p[opp] = .60; p[cur] = .20; } else { p["up"] = .45; p["down"] = .45; } break;
                case BobberBar.sink: p["down"] = .65; p["up"] = .15; break;
                case BobberBar.floater: p["up"] = .65; p["down"] = .15; break;
                default: if (opp != null) { p[cur] = .60; p[opp] = .20; } else { p["up"] = .40; p["down"] = .40; } break;
            }
            var unset = p.Where(kv => kv.Value == 0).Select(kv => kv.Key).ToList();
            double rest = 1 - p.Values.Sum();
            foreach (var k in unset) p[k] = rest / unset.Count;
            double e = Math.Clamp((difficulty - 20) / 130.0, 0, 0.85);
            foreach (var k in p.Keys.ToList()) p[k] = (1 - e) * p[k] + e / 3;
            // It can't swim out of the water.
            if (pos < 110) p["up"] = 0;
            if (pos > 420) p["down"] = 0;
            double sum = p.Values.Sum();
            foreach (var k in p.Keys.ToList()) p[k] /= sum;
            return p;
        }

        void StartStretch(BobberBar bar, string how)
        {
            mode = how;
            waitingPlay = false; Freeze = false;
            stretchT = 0; waitT = 0;
            anchor = bar.bobberBarPos + bar.bobberBarHeight / 2f;
            // The fish makes its move, by its habits; the call was right if it matched.
            var p = Habits(bar.motionType, bar.difficulty, cur, bar.bobberPosition);
            double roll = Game1.random.NextDouble(), acc = 0;
            string next = "still";
            foreach (var kv in p) { acc += kv.Value; if (roll < acc) { next = kv.Key; break; } }
            string called = how == "reel" ? "up" : how == "slack" ? "down" : "still";
            verdict = called == next ? "right" : (called == "still" || next == "still") ? "half" : "wrong";
            int level = Game1.player.FishingLevel;
            float gain = 0.30f + 0.01f * level;
            float loss = Math.Max(0.05f, 0.02f + bar.difficulty / 280f - 0.008f * level) * (bar.bossFish ? 1.5f : 1f);
            meterFrom = meter;
            meterTo = verdict == "right" ? meter + gain : verdict == "half" ? meter - loss / 2 : meter - loss;
            fishFrom = bar.bobberPosition;
            DriveFish = Math.Clamp(bar.bobberPosition + (next == "up" ? -Step : next == "down" ? Step : 0), 0, 532);
            moves.Add(next);
            cur = next;
        }

        /// <summary>The AI's call for the next stretch. Null when accepted, else why not.</summary>
        public string Play(Req r)
        {
            string how = (r.Str("play") ?? "").Trim().ToLowerInvariant();
            if (!Plays.Contains(how)) return "play must be reel, hold or slack";
            if (!waitingPlay || !(Game1.activeClickableMenu is BobberBar bar)) return "no read is waiting: the fish is still pulling, or it's over";
            Req = r;
            StartStretch(bar, how);
            return null;
        }

        /// <summary>Start on a fish that's already on the line (hooked before this job, or by hand).</summary>
        public void AdoptBar()
        {
            before = Counts(Game1.player);
            phase = 4; t = 0;
        }

        /// <summary>Freeze the bar and tell the AI what the fish is doing.</summary>
        void Checkpoint(BobberBar bar)
        {
            Freeze = true;
            DriveFish = null;
            waitingPlay = true; waitT = 0;
            reads++;
            if (mode == "auto")
            {
                // The first read is what the fish really did after the hook.
                int n = track.Count;
                cur = Move(n > 1 ? track[n - 1] - track[Math.Max(0, n - 20)] : 0);
                moves.Add(cur);
            }
            float barTop = bar.bobberBarPos, barBottom = bar.bobberBarPos + bar.bobberBarHeight;
            float fish = bar.bobberPosition + 16f;
            string where = fish < barTop ? "above your bar" : fish > barBottom ? "below your bar" : "inside your bar";
            string moving = cur == "up" ? "rising" : cur == "down" ? "diving" : "holding still";
            string depth = bar.bobberPosition < 110 ? "near the surface (it can't go higher)" : bar.bobberPosition > 420 ? "near the bottom (it can't go deeper)" : "in mid-water";
            int pct = (int)Math.Round(meter * 100);
            var o = new JObject
            {
                ["result"] = "fish_on",
                ["read"] = $"The fish is {moving}, {depth}. Catch meter {pct}%.",
                ["fish"] = new JObject { ["moving"] = moving, ["depth"] = bar.bobberPosition < 110 ? "surface" : bar.bobberPosition > 420 ? "bottom" : "mid-water", ["where"] = where.Replace(" your bar", "") },
                ["catch_meter"] = pct,
                ["pull"] = bar.bossFish ? "this one feels legendary" : bar.difficulty < 35 ? "a light fish" : bar.difficulty < 60 ? "it fights" : bar.difficulty < 85 ? "it fights hard" : "a monster of a fish",
                ["read_number"] = reads,
            };
            if (mode != "auto")
            {
                string did = cur == "up" ? "it rose" : cur == "down" ? "it dived" : "it held still";
                o["last_call"] = $"you called {mode}, {did}: " + (verdict == "right" ? "right" : verdict == "half" ? "half right" : "wrong") + $" (meter {(int)Math.Round(meterFrom * 100)}% -> {pct}%)";
            }
            if (Style() is string style) o["so_far"] = style;
            o["your_call"] = "sdv_fish play=reel (it will rise) | hold (it will hold still) | slack (it will dive). Guess its next move: right fills the meter, wrong drains it. The bar waits for you.";
            Reply(o);
        }

        /// <summary>How it has swum over the fight, once there's enough to tell (a player would notice the same).</summary>
        string Style()
        {
            if (moves.Count < 3) return null;
            int n = moves.Count, ups = moves.Count(m => m == "up"), downs = moves.Count(m => m == "down");
            int same = 0, flips = 0;
            for (int i = 1; i < n; i++)
            {
                if (moves[i] == moves[i - 1]) same++;
                else if (moves[i] != "still" && moves[i - 1] != "still") flips++;
            }
            if (flips * 2 >= n - 1) return "it keeps switching direction";
            if (downs * 2 > n) return "it keeps diving";
            if (ups * 2 > n) return "it keeps rising";
            if (same * 2 > n - 1) return "it keeps doing whatever it was doing";
            return "hard to read so far";
        }

        bool NextCast()
        {
            cast++;
            if (cast >= casts || Game1.player.Stamina < 4) return End(Game1.player.Stamina < 4 ? "too tired" : null);
            phase = 1; t = 0;
            return false;
        }

        bool End(string why)
        {
            var o = new JObject { ["result"] = "done", ["casts"] = catches, ["game_minutes"] = Utility.CalculateMinutesBetweenTimes(startTime, Game1.timeOfDay) };
            if (spot != null) o["spot"] = Util.P(spot.Value);
            if (why != null) o["stopped_because"] = why;
            return Done(o);
        }

        public override void Cancel(string why)
        {
            // Let go of the bar: with nobody reeling, the fish gets away by itself.
            ReleaseBar(); waitingPlay = false;
            walk?.Cancel(why);
            base.Cancel(why);
        }
    }
}
