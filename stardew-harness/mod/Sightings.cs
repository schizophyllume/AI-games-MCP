using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;

namespace SdvHarness
{
    /// <summary>
    /// Villagers are found, not looked up: they follow daily schedules, and learning those is part of the game. The AI
    /// sees a villager only while they're on its screen, and remembers where it last saw each one (kept per farm and farmer).
    /// </summary>
    public static class Sightings
    {
        public class Seen
        {
            public string Loc; public int X, Y; public int Day, Time;
        }

        static Dictionary<string, Seen> seen = new Dictionary<string, Seen>();
        static string file;
        static bool dirty;

        /// <summary>Is this villager in my location and on my screen (a tile of margin)?</summary>
        public static bool OnScreen(NPC c) => c != null && Context.IsWorldReady && Game1.currentLocation != null
            && Game1.currentLocation.characters.Contains(c) && Utility.isOnScreen(c.Position, 64);

        /// <summary>A villager I can see right now, by name; null if they're off screen or elsewhere.</summary>
        public static NPC Visible(string name)
        {
            if (string.IsNullOrEmpty(name) || Game1.currentLocation == null) return null;
            string q = Util.Norm(name);
            return Game1.currentLocation.characters.FirstOrDefault(c => (Util.Norm(c.Name) == q || Util.Norm(c.displayName) == q) && OnScreen(c));
        }

        /// <summary>The reply when the AI asks for someone it can't see.</summary>
        public static string NotInSight(string name)
        {
            var n = Util.FindNpc(name, out _);
            if (n == null) return $"nobody called {name}";
            string last = LastSeen(n);
            return $"{n.displayName} isn't in sight. Villagers have to be found: they move around on daily schedules. {char.ToUpper(last[0]) + last.Substring(1)}. sdv_goto takes places (shops, houses, town, beach...); once they're on your screen, sdv_look lists them and npc= works.";
        }

        static void Load()
        {
            string f = $"data/sightings/{Game1.uniqueIDForThisGame}-{Game1.player.UniqueMultiplayerID}.json";
            if (f == file) return;
            Save();
            file = f;
            try { seen = ModEntry.Instance.Helper.Data.ReadJsonFile<Dictionary<string, Seen>>(f) ?? new Dictionary<string, Seen>(); }
            catch { seen = new Dictionary<string, Seen>(); }
        }

        public static void Save()
        {
            if (!dirty || file == null) return;
            try { ModEntry.Instance.Helper.Data.WriteJsonFile(file, seen); dirty = false; }
            catch (Exception e) { ModEntry.Log("sightings: " + e.Message); }
        }

        // Who is in view now, and when each one was last in view (real seconds): a ping fires when someone comes into
        // view after being out of it for a while, so a villager pacing at the screen edge doesn't ping over and over.
        static readonly Dictionary<string, double> inView = new Dictionary<string, double>();
        const double Rearm = 20;
        const int PlayerNear = 10;
        static double clock;

        /// <summary>Note every villager on screen and ping when someone comes near. Called twice a second.</summary>
        public static void Tick()
        {
            if (!Context.IsWorldReady || Game1.currentLocation == null) { inView.Clear(); return; }
            Load();
            clock += 0.5;
            int day = Game1.Date.TotalDays;
            var me = Game1.player;
            string loc = Game1.currentLocation.NameOrUniqueName;
            foreach (var c in Game1.currentLocation.characters)
            {
                if (!c.IsVillager || !OnScreen(c)) continue;
                seen.TryGetValue(c.Name, out var s);
                // Saved to disk when they turn up somewhere new, not on every step.
                if (s == null || s.Loc != loc || s.Day != day) dirty = true;
                seen[c.Name] = new Seen { Loc = loc, X = c.TilePoint.X, Y = c.TilePoint.Y, Day = day, Time = Game1.timeOfDay };
                Ping("npc:" + c.Name, () => new Newtonsoft.Json.Linq.JObject
                {
                    ["event"] = "nearby", ["who"] = c.displayName, ["kind"] = "villager",
                    ["dist"] = Util.Dist(me.TilePoint, c.TilePoint), ["tile"] = Util.P(c.TilePoint), ["location"] = Util.LocLabel(Game1.currentLocation),
                });
            }
            foreach (var f in Game1.currentLocation.farmers)
            {
                if (f == me) continue;
                int d = Util.Dist(me.TilePoint, f.TilePoint);
                // Arriving in my location pings once; coming close pings once more.
                Ping("here:" + f.UniqueMultiplayerID, () => new Newtonsoft.Json.Linq.JObject
                {
                    ["event"] = "nearby", ["who"] = f.Name, ["kind"] = "player", ["what"] = $"{f.Name} is in {Util.LocLabel(Game1.currentLocation)} with you",
                    ["dist"] = d, ["tile"] = Util.P(f.TilePoint),
                });
                if (d <= PlayerNear)
                    Ping("near:" + f.UniqueMultiplayerID, () => new Newtonsoft.Json.Linq.JObject
                    {
                        ["event"] = "nearby", ["who"] = f.Name, ["kind"] = "player", ["what"] = $"{f.Name} is close, {d} tiles away", ["dist"] = d, ["tile"] = Util.P(f.TilePoint),
                    });
            }
            if (dirty) Save();
        }

        static void Ping(string key, Func<Newtonsoft.Json.Linq.JObject> evt)
        {
            bool fresh = !inView.TryGetValue(key, out double last) || clock - last > Rearm;
            inView[key] = clock;
            if (fresh) ModEntry.Instance.Emit(evt());
        }

        /// <summary>"Last seen in Town [52,70], yesterday at 3:10 pm", or that they're right here.</summary>
        public static string LastSeen(NPC n)
        {
            if (OnScreen(n)) return $"{n.displayName} is here, {Util.Dist(Game1.player.TilePoint, n.TilePoint)} tiles away at {Util.PS(n.TilePoint)}";
            if (Context.IsWorldReady) Load();
            if (!seen.TryGetValue(n.Name, out var s)) return $"you haven't seen {n.displayName} yet";
            int ago = Game1.Date.TotalDays - s.Day;
            string when = ago == 0 ? "today" : ago == 1 ? "yesterday" : $"{ago} days ago";
            return $"last seen in {Util.LocLabel(Game1.getLocationFromName(s.Loc)) ?? s.Loc} {Util.PS(new Point(s.X, s.Y))}, {when} at {Util.Time(s.Time)}";
        }
    }
}
