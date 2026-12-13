using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using StardewValley;
using StardewValley.Locations;

namespace SdvHarness
{
    /// <summary>Turns names like "pierre", "home", "bed", "Abigail" or "Town 52 70" into a destination.</summary>
    public static class Places
    {
        // alias -> (location, shop?) ; shop = walk up to that location's shop counter
        static readonly (string[] names, string loc, bool shop)[] Aliases =
        {
            (new[] { "pierre", "pierres", "pierresstore", "pierresgeneralstore", "generalstore", "seedshop", "seeds", "store" }, "SeedShop", true),
            (new[] { "saloon", "stardropsaloon", "gus", "bar" }, "Saloon", true),
            (new[] { "blacksmith", "clint", "smith", "toolupgrade", "geodes" }, "Blacksmith", true),
            (new[] { "fishshop", "willy", "willys", "fishingshop", "bait" }, "FishShop", true),
            (new[] { "carpenter", "carpenters", "robin", "robins", "sciencehouse", "carpentershop" }, "ScienceHouse", true),
            (new[] { "ranch", "marnie", "marnies", "marniesranch", "animalshop" }, "AnimalShop", true),
            (new[] { "joja", "jojamart", "morris" }, "JojaMart", true),
            (new[] { "guild", "adventurersguild", "adventureguild", "marlon" }, "AdventureGuild", true),
            (new[] { "clinic", "hospital", "harveysclinic", "doctor" }, "Hospital", true),
            (new[] { "oasis", "sandy", "sandyshop" }, "SandyHouse", true),
            (new[] { "museum", "library", "gunther", "archaeologyhouse" }, "ArchaeologyHouse", false),
            (new[] { "communitycenter", "cc", "bundles" }, "CommunityCenter", false),
            (new[] { "mine", "mines", "themines" }, "Mine", false),
            (new[] { "wizard", "wizardtower", "rasmodius", "wizardhouse" }, "WizardHouse", false),
            (new[] { "town", "pelicantown" }, "Town", false),
            (new[] { "beach" }, "Beach", false),
            (new[] { "forest", "cindersapforest" }, "Forest", false),
            (new[] { "mountain", "mountains", "lake" }, "Mountain", false),
            (new[] { "busstop", "bus" }, "BusStop", false),
            (new[] { "railroad", "trainstation", "spa", "bathhouse" }, "Railroad", false),
            (new[] { "secretwoods", "woods" }, "Woods", false),
            (new[] { "desert", "calicodesert" }, "Desert", false),
            (new[] { "backwoods" }, "Backwoods", false),
            (new[] { "tunnel" }, "Tunnel", false),
            (new[] { "sewer", "sewers" }, "Sewer", false),
            (new[] { "manor", "mayor", "lewishouse", "mayorsmanor" }, "ManorHouse", false),
            (new[] { "trailer", "pamshouse" }, "Trailer", false),
            (new[] { "haleyhouse", "emilyhouse", "2willowlane" }, "HaleyHouse", false),
            (new[] { "samhouse", "1willowlane" }, "SamHouse", false),
            (new[] { "joshhouse", "alexhouse", "1riverroad" }, "JoshHouse", false),
            (new[] { "leahhouse", "leahscottage" }, "LeahHouse", false),
            (new[] { "elliotthouse", "elliottscabin" }, "ElliottHouse", false),
            (new[] { "tent", "linus" }, "Tent", false),
            (new[] { "movietheater", "theater" }, "MovieTheater", false),
            (new[] { "greenhouse" }, "Greenhouse", false),
            (new[] { "farm" }, "Farm", false),
            (new[] { "quarry" }, "Mountain", false),
        };

        public static Dest Resolve(Req r, out string err)
        {
            err = null;
            var me = Game1.player;
            string npc = r.Str("npc"), player = r.Str("player"), place = r.Str("place"), locName = r.Str("location");
            var tile = Util.ParsePoint(r.Args["tile"]);
            bool adjacent = r.Bool("adjacent") ?? false;
            if (npc != null)
            {
                var n = Sightings.Visible(npc);
                if (n == null) { err = Sightings.NotInSight(npc); return null; }
                return new Dest { Label = n.displayName, NpcName = n.Name };
            }
            if (player != null)
            {
                var f = Util.FindFarmer(player);
                if (f == null) { err = $"no online player called {player}"; return null; }
                return new Dest { Label = f.Name, FarmerId = f.UniqueMultiplayerID };
            }
            if (locName != null || (place == null && tile.HasValue))
            {
                var loc = locName != null ? Util.FindLocation(locName) : me.currentLocation;
                if (loc == null) { err = $"no location called {locName}. Try sdv_places."; return null; }
                // Standing on something solid is impossible: go next to it instead.
                if (tile.HasValue && !adjacent && !World.IsPassable(loc, tile.Value.X, tile.Value.Y) && loc.isTileOnMap(new Vector2(tile.Value.X, tile.Value.Y)))
                    adjacent = true;
                return new Dest { Label = tile.HasValue ? $"{loc.NameOrUniqueName} {tile.Value.X},{tile.Value.Y}" : loc.NameOrUniqueName, Loc = loc.NameOrUniqueName, Tile = tile, Adjacent = adjacent };
            }
            if (place == null) { err = "say where: place (a name like pierre, home, bed, shipping bin, Town, Abigail), npc, player, or location+tile"; return null; }
            return ResolvePlace(place, out err);
        }

        public static Dest ResolvePlace(string place, out string err)
        {
            err = null;
            var me = Game1.player;
            string q = Util.Norm(place);
            var farm = Game1.getFarm();
            var home = Utility.getHomeOfFarmer(me);
            switch (q)
            {
                case "home": case "house": case "myhouse": case "farmhouse": case "cabin": case "mycabin":
                    return new Dest { Label = "home", Loc = home.NameOrUniqueName };
                case "bed": case "mybed":
                    return new Dest { Label = "bed", Loc = home.NameOrUniqueName, Tile = home.GetPlayerBedSpot() };
                case "shippingbin": case "bin": case "shipping":
                {
                    var bin = ShippingBinTile(me);
                    if (bin == null) { err = "no shipping bin found on the farm"; return null; }
                    return new Dest { Label = "shipping bin", Loc = farm.NameOrUniqueName, Tile = bin, Adjacent = true };
                }
                case "mailbox": case "mail":
                {
                    var mb = me.getMailboxPosition();
                    return new Dest { Label = "mailbox", Loc = farm.NameOrUniqueName, Tile = mb, Adjacent = true };
                }
                case "frontdoor": case "door":
                {
                    var b = farm.GetMainFarmHouse();
                    foreach (var bd in farm.buildings)
                        if (bd.GetIndoors() == home) b = bd;
                    if (b == null) break;
                    var d = b.getPointForHumanDoor();
                    return new Dest { Label = "front door (outside)", Loc = farm.NameOrUniqueName, Tile = new Point(d.X, d.Y + 1), Facing = 2 };
                }
            }
            foreach (var (names, loc, shop) in Aliases)
            {
                if (!names.Contains(q)) continue;
                var l = Game1.getLocationFromName(loc);
                if (l == null) { err = $"{loc} doesn't exist in this save yet"; return null; }
                if (shop)
                {
                    var counter = ShopCounter(l);
                    if (counter != null)
                    {
                        bool standOk = World.IsPassable(l, counter.Stand.X, counter.Stand.Y);
                        return standOk
                            ? new Dest { Label = $"{place} (shop counter {Util.PS(counter.Tile)} in {loc})", Loc = loc, Tile = counter.Stand, Facing = counter.FaceDir }
                            : new Dest { Label = $"{place} (shop counter in {loc})", Loc = loc, Tile = counter.Tile, Adjacent = true };
                    }
                }
                return new Dest { Label = loc, Loc = loc };
            }
            // Counter of a named shop location, e.g. "SeedShop counter"
            if (q.EndsWith("counter"))
            {
                var d = ResolvePlace(place.Substring(0, place.Length - "counter".Length).Trim(), out err);
                return d;
            }
            var named = Util.FindLocation(place);
            if (named != null) return new Dest { Label = named.NameOrUniqueName, Loc = named.NameOrUniqueName };
            var seenNpc = Sightings.Visible(place);
            if (seenNpc != null) return new Dest { Label = seenNpc.displayName, NpcName = seenNpc.Name };
            if (Util.FindNpc(place, out _) != null) { err = Sightings.NotInSight(place); return null; }
            var f = Util.FindFarmer(place);
            if (f != null && f != me) return new Dest { Label = f.Name, FarmerId = f.UniqueMultiplayerID };
            // Farm buildings by type: "barn", "coop", "silo", "shed"...
            Point myTile = me.TilePoint;
            var bld = farm.buildings.Where(b => Util.Norm(b.buildingType.Value).Contains(q) || (b.GetIndoors() != null && Util.Norm(b.GetIndoors().NameOrUniqueName).Contains(q)))
                .OrderBy(b => Util.Dist(myTile, new Point(b.tileX.Value, b.tileY.Value))).FirstOrDefault();
            if (bld != null)
            {
                if (bld.GetIndoors() != null) return new Dest { Label = bld.buildingType.Value, Loc = bld.GetIndoors().NameOrUniqueName };
                return new Dest { Label = bld.buildingType.Value, Loc = farm.NameOrUniqueName, Tile = new Point(bld.tileX.Value, bld.tileY.Value + bld.tilesHigh.Value - 1), Adjacent = true };
            }
            err = $"don't know a place called '{place}'. sdv_places lists names; you can also give a location name, a villager or player name, or location+tile.";
            return null;
        }

        public static Point? ShippingBinTile(Farmer me)
        {
            var farm = Game1.getFarm();
            Point from = me.currentLocation == farm ? me.TilePoint : farm.GetMainFarmHouseEntry();
            var bins = farm.buildings.Where(b => b.buildingType.Value == "Shipping Bin").ToList();
            if (bins.Count == 0) return null;
            var bin = bins.OrderBy(b => Util.Dist(from, new Point(b.tileX.Value, b.tileY.Value))).First();
            return new Point(bin.tileX.Value, bin.tileY.Value);
        }

        /// <summary>A shop counter: the tile with the shop action, who runs it, its hours and which side customers stand on.</summary>
        public class Counter
        {
            public Point Tile; public string Shop; public string Side = "down"; public int Open = -1, Close = -1;
            public Rectangle? OwnerArea; public List<string> Owners = new List<string>();
            public GameLocation Loc;

            public Point Stand => Side switch { "up" => new Point(Tile.X, Tile.Y - 1), "left" => new Point(Tile.X - 1, Tile.Y), "right" => new Point(Tile.X + 1, Tile.Y), _ => new Point(Tile.X, Tile.Y + 1) };
            public int FaceDir => Side switch { "up" => 2, "left" => 1, "right" => 3, _ => 0 };

            public string Hours => Open >= 0 && Close >= 0 ? $"{Util.Time(Open)} to {Util.Time(Close)}" : null;

            /// <summary>Is the owner at the counter? Null when nobody is needed.</summary>
            public bool? OwnerHere()
            {
                if (Owners.Count == 0) return null;
                foreach (var c in Loc.characters)
                {
                    if (!Owners.Contains(c.Name)) continue;
                    if (OwnerArea.HasValue ? OwnerArea.Value.Contains(c.TilePoint) : Util.Dist(c.TilePoint, Tile) <= 3) return true;
                }
                return false;
            }

            /// <summary>Why the counter won't serve right now, or null.</summary>
            public string WhyClosed()
            {
                if (Open >= 0 && Game1.timeOfDay < Open || Close >= 0 && Game1.timeOfDay >= Close) return $"closed now (open {Hours})";
                if (OwnerHere() == false)
                    return $"nobody is serving: {string.Join(" or ", Owners)} must be behind the counter (they're out somewhere; shopkeepers keep regular hours, so try later)";
                return null;
            }
        }

        static readonly Dictionary<string, string> LegacyOwners = new Dictionary<string, string>
        {
            ["Saloon"] = "Gus", ["Carpenter"] = "Robin", ["AnimalShop"] = "Marnie", ["Blacksmith"] = "Clint", ["AdventureShop"] = "Marlon",
            ["HospitalShop"] = "Harvey", ["JojaShop"] = "Morris",
        };

        public static Counter CounterAt(GameLocation loc, Point p)
        {
            string a = World.TileAction(loc, p.X, p.Y);
            if (a == null) return null;
            var parts = a.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string head = parts[0];
            var c = new Counter { Tile = p, Loc = loc };
            if (head == "OpenShop" && parts.Length > 1)
            {
                c.Shop = parts[1];
                if (parts.Length > 2 && parts[2].Length > 0) c.Side = parts[2];
                if (parts.Length > 4) { int.TryParse(parts[3], out c.Open); int.TryParse(parts[4], out c.Close); }
                if (parts.Length > 8 && int.TryParse(parts[5], out int ax) && int.TryParse(parts[6], out int ay) && int.TryParse(parts[7], out int aw) && int.TryParse(parts[8], out int ah))
                    c.OwnerArea = new Rectangle(ax, ay, aw, ah);
                try
                {
                    if (DataLoader.Shops(Game1.content).TryGetValue(c.Shop, out var data) && data.Owners != null && c.OwnerArea.HasValue)
                        foreach (var o in data.Owners)
                            if (!string.IsNullOrEmpty(o.Name) && o.Name != "AnyOrNone" && o.Name != "Any" && o.Name != "None" && !c.Owners.Contains(o.Name)) c.Owners.Add(o.Name);
                }
                catch { }
                return c;
            }
            if (LegacyOwners.TryGetValue(head, out var owner)) { c.Shop = head; c.Owners.Add(owner); DoorHours(c); return c; }
            if (head == "Buy")
            {
                string kind = parts.ElementAtOrDefault(1);
                c.Shop = kind switch { "General" => "Pierre's", "Fish" => "Willy's fish shop", _ => kind };
                var o = kind switch { "General" => "Pierre", "Fish" => "Willy", "Sandy" => "Sandy", _ => null };
                if (o != null) c.Owners.Add(o);
                DoorHours(c);
                return c;
            }
            return null;
        }

        /// <summary>Counters without their own hours keep the hours of the shop's front door.</summary>
        static void DoorHours(Counter c)
        {
            if (c.Open >= 0) return;
            foreach (var l in new[] { "Town", "Forest", "Beach", "Mountain", "Desert", "BusStop" })
            {
                var e = Nav.ExitsOf(Game1.getLocationFromName(l)).FirstOrDefault(x => x.To == c.Loc.NameOrUniqueName && x.Action != null && x.Action.StartsWith("LockedDoorWarp"));
                if (e == null) continue;
                var a = e.Action.Split(' ');
                if (a.Length > 5) { int.TryParse(a[4], out c.Open); int.TryParse(a[5], out c.Close); }
                return;
            }
        }

        public static List<Counter> Counters(GameLocation loc)
        {
            var list = new List<Counter>();
            int w = loc.Map.Layers[0].LayerWidth, h = loc.Map.Layers[0].LayerHeight;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var c = CounterAt(loc, new Point(x, y));
                    // A counter often spans several tiles with the same action: keep one.
                    if (c != null && !list.Any(o => o.Shop == c.Shop && Util.Dist(o.Tile, c.Tile) <= 2)) list.Add(c);
                }
            return list;
        }

        /// <summary>The main shop counter in a location.</summary>
        public static Counter ShopCounter(GameLocation loc)
        {
            var all = Counters(loc).Where(c => World.IsPassable(loc, c.Stand.X, c.Stand.Y)).ToList();
            return all.FirstOrDefault(c => c.OwnerHere() == true) ?? all.FirstOrDefault(c => c.WhyClosed() == null) ?? all.FirstOrDefault() ?? Counters(loc).FirstOrDefault();
        }

        /// <summary>The counter a shopkeeper is standing behind, if any.</summary>
        public static Counter CounterOf(NPC npc, GameLocation loc)
        {
            foreach (var c in Counters(loc))
                if (c.Owners.Contains(npc.Name) && (c.OwnerArea.HasValue ? c.OwnerArea.Value.Contains(npc.TilePoint) : Util.Dist(c.Tile, npc.TilePoint) <= 3)) return c;
            return null;
        }

        public static JObject List()
        {
            var o = new JObject
            {
                ["special"] = new JArray("home", "bed", "shipping bin", "mailbox", "front door", "farm", "greenhouse"),
                ["shops (goes to the counter)"] = new JArray("pierre", "saloon", "blacksmith", "fish shop", "carpenter", "ranch", "joja", "guild", "clinic", "oasis"),
                ["places"] = new JArray("museum", "community center", "mine", "wizard", "town", "beach", "forest", "mountain", "bus stop", "railroad", "secret woods", "desert", "manor", "quarry"),
                ["also"] = "another player's name, any location name from 'locations', a farm building type (barn, coop, shed, silo...), or location+tile. Villagers only while they're on your screen (sdv_look lists them): finding them is up to you.",
            };
            var shops = new JArray();
            foreach (var (names, loc, shop) in Aliases)
            {
                if (!shop) continue;
                var l = Game1.getLocationFromName(loc);
                if (l == null) continue;
                var door = Util.AllLocations().SelectMany(x => Nav.ExitsOf(x)).FirstOrDefault(e => e.To == loc && e.Action != null && e.Action.StartsWith("LockedDoorWarp"));
                var s = new JObject { ["go"] = names[0], ["location"] = loc };
                if (door != null) { var a = door.Action.Split(' '); if (a.Length > 5) s["hours"] = $"{Util.Time(int.Parse(a[4]))} to {Util.Time(int.Parse(a[5]))}"; s["now"] = door.ClosedReason() ?? "open"; }
                shops.Add(s);
            }
            o["shops_now"] = shops;
            o["note"] = "shops also need their owner at the counter; Pierre closes on Wednesdays";
            var locs = new JArray();
            foreach (var l in Util.AllLocations()) locs.Add(l.NameOrUniqueName);
            o["locations"] = locs;
            return o;
        }
    }
}
