using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using StardewValley;
using StardewValley.Menus;
using StardewValley.TerrainFeatures;
using StardewValley.Tools;
using SObject = StardewValley.Object;

namespace SdvHarness
{
    public static class Act
    {
        /// <summary>Drop an item on the ground in front of you, or put it in the trash (the game's own refund applies).</summary>
        public static JObject Drop(string query, int? count, bool trash)
        {
            var me = Game1.player;
            int slot = Util.FindSlot(me, query);
            if (slot < 0) return new JObject { ["result"] = "failed", ["detail"] = $"no '{query}' in inventory" };
            var it = me.Items[slot];
            if (it is Tool) return new JObject { ["result"] = "failed", ["detail"] = "tools can't be dropped or trashed" };
            if (trash && !it.canBeTrashed()) return new JObject { ["result"] = "failed", ["detail"] = $"{it.DisplayName} can't be trashed" };
            int n = Math.Min(count ?? it.Stack, it.Stack);
            Item part = n >= it.Stack ? it : it.getOne();
            if (n < it.Stack) { part.Stack = n; it.Stack -= n; } else me.Items[slot] = null;
            int money0 = me.Money;
            if (trash) Utility.trashItem(part);
            else Game1.createItemDebris(part, me.getStandingPosition(), me.FacingDirection, me.currentLocation);
            var o = new JObject { ["result"] = trash ? "trashed" : "dropped", ["item"] = part.DisplayName, ["count"] = n, ["status"] = State.Brief() };
            if (me.Money > money0) o["refund"] = me.Money - money0;
            MoneyWatch.Own += me.Money - money0;
            return o;
        }

        /// <summary>
        /// Settle the farmer in the middle of their tile. The game's grab tile reaches only 5 px past the feet, so a farmer
        /// standing at the edge of a tile (where walking stops) would "grab" their own tile instead of the one they face.
        /// </summary>
        public static void Center(Farmer me)
        {
            var bb = me.GetBoundingBox();
            var tp = me.TilePoint;
            var delta = new Vector2(tp.X * 64 + 32 - bb.Center.X, tp.Y * 64 + 32 - bb.Center.Y);
            if (delta == Vector2.Zero || delta.Length() > 48) return;
            var moved = new Rectangle(bb.X + (int)delta.X, bb.Y + (int)delta.Y, bb.Width, bb.Height);
            if (me.currentLocation.isCollidingPosition(moved, Game1.viewport, true, 0, false, me)) return;
            me.Position += delta;
        }

        /// <summary>The action button (right click / X / A) on the tile the player faces, through the game's own handler.</summary>
        public static void PressAction(Point tile)
        {
            var me = Game1.player;
            Center(me);
            me.faceDirection(Util.DirTo(me.TilePoint, tile));
            Game1.wasMouseVisibleThisFrame = false;
            var grab = me.GetGrabTile();
            Pressing = true;
            try
            {
                if ((int)grab.X == tile.X && (int)grab.Y == tile.Y)
                    Game1.pressActionButton(Game1.GetKeyboardState(), Game1.input.GetMouseState(), Game1.input.GetGamePadState());
                else
                    Game1.tryToCheckAt(new Vector2(tile.X, tile.Y), me); // the core of the action button, aimed at the exact tile
            }
            finally { Pressing = false; }
        }

        /// <summary>True while PressAction runs. Player chests only open on a real right click / action key this frame (Game1.didPlayerJustRightClick).</summary>
        static bool Pressing;

        public static void JustRightClickPostfix(ref bool __result) { if (Pressing) __result = true; }

        /// <summary>A player chest at the tile that is opening (lid animating, or waiting on the host for its lock) but not shown yet.</summary>
        public static bool ChestOpening(GameLocation loc, Point tile)
        {
            if (!loc.objects.TryGetValue(new Vector2(tile.X, tile.Y), out var o) || !(o is StardewValley.Objects.Chest c) || !c.playerChest.Value || c.giftbox.Value) return false;
            return c.frameCounter.Value > -1 || !c.GetMutex().IsLocked() || c.GetMutex().IsLockHeld();
        }

        /// <summary>The use-tool button (left click / C) aimed at the faced tile, through the game's own handler.</summary>
        public static void PressUseTool(Point tile)
        {
            var me = Game1.player;
            Center(me);
            int dir = Util.DirTo(me.TilePoint, tile);
            me.faceDirection(dir);
            me.lastClick = new Vector2(tile.X * 64 + 32, tile.Y * 64 + 32);
            Game1.wasMouseVisibleThisFrame = false;
            if (me.CurrentTool is MeleeWeapon)
            {
                // Weapons (and the scythe) only swing on a real mouse/button press in pressUseToolButton; this is the swing itself.
                if (!me.UsingTool && me.CanMove) me.BeginUsingTool();
                return;
            }
            Game1.pressUseToolButton();
        }

        public static bool Busy(Farmer me) => me.UsingTool || me.isEating || !me.CanMove || me.FarmerSprite.PauseForSingleAnimation || Game1.fadeToBlack;

        /// <summary>Parse the target of use/interact: tile, dir (relative), npc, or the tile in front.</summary>
        public static Point? Target(Req r, out string npcName, out string err)
        {
            err = null; npcName = null;
            var me = Game1.player;
            if (Util.ParsePoint(r.Args["tile"]) is Point p) return p;
            if (r.Str("npc") != null)
            {
                var n = Sightings.Visible(r.Str("npc"));
                if (n == null) { err = Sightings.NotInSight(r.Str("npc")); return null; }
                npcName = n.Name;
                return n.TilePoint;
            }
            int d = Util.ParseDir(r.Str("dir"));
            if (d < 0) d = me.FacingDirection;
            var o = Util.DirOffsets[d];
            return new Point(me.TilePoint.X + o.X, me.TilePoint.Y + o.Y);
        }

        public static Job Make(Req r, bool use, out string err)
        {
            var me = Game1.player;
            var tile = Target(r, out string npcName, out err);
            if (err != null) return null;
            if (r.Str("item") != null)
            {
                int slot = Util.FindSlot(me, r.Str("item"));
                if (slot < 0) { err = $"no '{r.Str("item")}' in inventory"; return null; }
                Util.Select(me, slot);
            }
            Dest placeDest = null;
            if (r.Str("place") != null && r.Args["tile"] == null && r.Str("npc") == null)
            {
                placeDest = Places.ResolvePlace(r.Str("place"), out err);
                if (placeDest == null) return null;
                tile = null;
            }
            int times = Math.Clamp(r.Int("times") ?? 1, 1, 60);
            bool untilDone = r.Bool("until_done") ?? false;
            return new ActJob(r, use, tile, npcName, times, untilDone) { talk = r.Bool("talk") ?? false, placeDest = placeDest, autoRead = !use && (r.Bool("read") ?? true), giftAsked = r.Str("item") != null };
        }
    }

    /// <summary>Walk next to a tile if needed, face it, then use the held tool/item or press action — possibly several times.</summary>
    public class ActJob : Job
    {
        readonly bool use;
        Point? tile;
        readonly string npcName;
        int times;
        readonly bool untilDone;
        GotoJob walk;
        int phase;          // 0 walk, 1 press, 2 wait for animation, 3 settle
        double t, total;
        int presses;
        JObject before;
        float energyBefore;
        readonly List<string> notes = new List<string>();
        Places.Counter counter;
        public bool talk, autoRead, giftAsked;
        public Dest placeDest;
        MenuJob reading;
        string readDetail;
        int friendship0 = -1;

        public ActJob(Req r, bool use, Point? tile, string npcName, int times, bool untilDone) : base(r)
        {
            this.use = use; this.tile = tile; this.npcName = npcName; this.times = untilDone ? 40 : times; this.untilDone = untilDone;
        }

        public override string Describe() => use ? "using tool" : "interacting";

        /// <summary>Still walking to the tile (nothing pressed yet), so cancelling changes nothing in the world.</summary>
        public bool Walking => phase == 0;

        public override bool Tick(double dt)
        {
            var me = Game1.player;
            total += dt;
            if (total > 120) return Fail("took too long");
            if (phase == 0)
            {
                if (walk == null && placeDest != null)
                {
                    walk = new GotoJob(null, placeDest, 120) { Silent = true };
                    return false;
                }
                if (walk == null)
                {
                    if (npcName != null && !use && !talk)
                    {
                        // Shopkeepers behind their counter are served across it.
                        var sk = me.currentLocation.characters.FirstOrDefault(c => c.Name == npcName);
                        if (sk != null && Places.CounterOf(sk, me.currentLocation) is Places.Counter kc) { tile = kc.Tile; counter = kc; }
                    }
                    if (counter == null && tile.HasValue && !use && !talk) counter = Places.CounterAt(me.currentLocation, tile.Value);
                    if (counter != null && me.TilePoint != counter.Stand && World.IsPassable(me.currentLocation, counter.Stand.X, counter.Stand.Y))
                    {
                        walk = new GotoJob(null, new Dest { Label = "counter", Loc = me.currentLocation.NameOrUniqueName, Tile = counter.Stand, Facing = counter.FaceDir }, 60) { Silent = true };
                        return false;
                    }
                    if (counter != null) { phase = 1; return false; }
                    if (npcName != null)
                    {
                        var n = me.currentLocation.characters.FirstOrDefault(c => c.Name == npcName);
                        if (n == null) return Fail("they walked out of sight");
                        tile = n.TilePoint;
                        if (Util.Dist(me.TilePoint, n.TilePoint) != 1)
                        {
                            walk = new GotoJob(null, new Dest { Label = n.displayName, NpcName = n.Name }, 90) { Silent = true, NoCounter = use || talk };
                            return false;
                        }
                    }
                    else if (tile.HasValue && Util.Dist(me.TilePoint, tile.Value) != 1)
                    {
                        walk = new GotoJob(null, new Dest { Label = $"{tile.Value.X},{tile.Value.Y}", Loc = me.currentLocation.NameOrUniqueName, Tile = tile, Adjacent = true }, 60) { Silent = true };
                        return false;
                    }
                    phase = 1;
                    return false;
                }
                if (walk.Result == null) { walk.Tick(dt); if (walk.Result == null) return false; }
                if ((string)walk.Result["result"] != "arrived") return Done(new JObject { ["result"] = "could_not_reach", ["detail"] = walk.Result });
                if (placeDest != null && tile == null)
                {
                    var off = Util.DirOffsets[Math.Clamp(me.FacingDirection, 0, 3)];
                    tile = placeDest.Adjacent && placeDest.Tile.HasValue ? placeDest.Tile : new Point(me.TilePoint.X + off.X, me.TilePoint.Y + off.Y);
                    if (!use && counter == null) counter = Places.CounterAt(me.currentLocation, tile.Value);
                }
                if (npcName != null && counter == null && walk.AtCounter != null && !use && !talk) { counter = walk.AtCounter; tile = counter.Tile; }
                else if (npcName != null && counter == null)
                {
                    var n = me.currentLocation.characters.FirstOrDefault(c => c.Name == npcName);
                    if (n != null) tile = n.TilePoint;
                }
                phase = 1;
                return false;
            }
            if (phase == 1)
            {
                if (Act.Busy(me)) return false;
                if (Game1.activeClickableMenu != null) return Finish("a menu opened");
                if (before == null)
                {
                    before = World.DescribeTile(me.currentLocation, tile.Value); energyBefore = me.Stamina;
                    if (npcName != null && me.friendshipData.TryGetValue(npcName, out var f0)) friendship0 = f0.Points;
                }
                if (use)
                {
                    if (me.CurrentItem == null) return Fail("hands are empty: select a tool or item first (item=...)");
                    if (me.CurrentTool != null && !(me.CurrentTool is MeleeWeapon) && me.Stamina <= 2 && !(me.CurrentTool is FishingRod))
                        return Finish("too tired to use tools: eat something or sleep");
                    Act.PressUseTool(tile.Value);
                }
                else
                {
                    if (presses == 0 && !giftAsked) PutAwayGift(me);
                    Act.PressAction(tile.Value);
                }
                presses++;
                phase = 2; t = 0;
                return false;
            }
            if (phase == 2)
            {
                t += dt;
                if (t < 0.1) return false;
                if (Act.Busy(me) && t < 4) return false;
                if (Game1.activeClickableMenu != null || Game1.dialogueUp || Game1.eventUp) return Finish(null);
                phase = 3; t = 0;
                return false;
            }
            if (phase == 5)
            {
                reading.Tick(dt);
                if (reading.Result == null) return false;
                return Finish(readDetail);
            }
            if (phase == 3)
            {
                t += dt;
                if (t < 0.15) return false;
                // Villagers turn to face you before their dialogue box opens.
                if (!use && t < 0.8 && Game1.activeClickableMenu == null && !Game1.dialogueUp) return false;
                // A chest lifts its lid before its menu opens (a farmhand also waits on the host for the lock).
                if (!use && t < 3 && Game1.activeClickableMenu == null && Act.ChestOpening(me.currentLocation, tile.Value)) return false;
                if (Game1.activeClickableMenu != null || Game1.dialogueUp || Game1.eventUp) return Finish(null);
                var now = World.DescribeTile(me.currentLocation, tile.Value);
                bool changed = !JToken.DeepEquals(now, before);
                if (presses < times && (!untilDone || !Cleared(now)))
                {
                    if (untilDone && !changed && presses > 2 && !StillHitting()) return Finish("nothing changed: this tool may be too weak, or the target can't be used this way");
                    phase = 1; before = before ?? now;
                    return false;
                }
                return Finish(null);
            }
            return false;
        }

        /// <summary>
        /// Talking to a villager while holding something giftable gives it to them. Unless a gift was asked for (item=),
        /// hold an empty hand (or a tool) instead, and say so.
        /// </summary>
        void PutAwayGift(Farmer me)
        {
            if (!(me.ActiveObject is SObject held) || !held.canBeGivenAsGift()) return;
            var who = me.currentLocation.isCharacterAtTile(new Vector2(tile.Value.X, tile.Value.Y));
            if (who == null || !who.IsVillager) return;
            int slot = -1;
            for (int i = 0; i < 12 && i < me.Items.Count; i++) if (me.Items[i] == null) { slot = i; break; }
            if (slot < 0) for (int i = 0; i < 12 && i < me.Items.Count; i++) if (me.Items[i] is Tool) { slot = i; break; }
            if (slot < 0) return;
            Util.Select(me, slot);
            notes.Add($"put the {held.DisplayName} away first: talking while holding it would have given it to {who.displayName} (item={held.DisplayName} gives it)");
        }

        bool StillHitting()
        {
            // Trees, stumps and rocks take several hits before anything visible changes.
            var loc = Game1.player.currentLocation;
            var v = new Vector2(tile.Value.X, tile.Value.Y);
            if (loc.terrainFeatures.TryGetValue(v, out var tf) && (tf is Tree || tf is FruitTree)) return true;
            if (loc.objects.TryGetValue(v, out var o) && o.IsBreakableStone()) return true;
            return loc.resourceClumps.Any(rc => rc.occupiesTile(tile.Value.X, tile.Value.Y));
        }

        static bool Cleared(JObject now) => now["object"] == null && (now["ground"] == null || (string)now["ground"] == "open ground" || ((string)now["ground"]).StartsWith("tilled soil") && now["object"] == null);

        bool Finish(string detail)
        {
            var me = Game1.player;
            // A villager's lines usually span a page or two: read them all now (questions stay open for sdv_menu choose).
            if (autoRead && reading == null && Game1.activeClickableMenu is DialogueBox db && !db.isQuestion && !Game1.eventUp)
            {
                reading = new MenuJob(null, "continue") { Silent = true };
                readDetail = detail;
                phase = 5;
                return false;
            }
            var o = new JObject { ["result"] = "done", ["presses"] = presses };
            if (reading?.Result != null) { o["said"] = reading.Result["pages"]; detail = readDetail; }
            if (tile.HasValue)
            {
                o["tile_before"] = before;
                o["tile_after"] = World.DescribeTile(me.currentLocation, tile.Value);
            }
            if (npcName != null && me.friendshipData.TryGetValue(npcName, out var f1))
            {
                int d = f1.Points - Math.Max(0, friendship0);
                if (d != 0) o["friendship"] = $"{(d > 0 ? "+" : "")}{d} points ({f1.Points / 250} hearts, {f1.Points % 250}/250 to the next)";
            }
            float used = energyBefore - me.Stamina;
            if (used > 0.5f) o["energy_used"] = Math.Round(used, 1);
            bool menu = Game1.activeClickableMenu != null || Game1.dialogueUp || Game1.eventUp;
            if (detail == null && !menu && tile.HasValue && (string)o["tile_after"]?["interactable"] == "mailbox" && Game1.player.mailbox.Count == 0)
                detail = "the mailbox is empty";
            if (detail == null && !menu && counter != null)
                detail = $"the {counter.Shop} counter didn't open: " + (counter.WhyClosed() ?? "unknown reason");
            if (detail == null && !menu && tile.HasValue && JToken.DeepEquals(o["tile_before"], o["tile_after"]) && used <= 0.5f)
                detail = use ? "nothing changed (wrong tool for this, or nothing there to use it on?)" : "nothing happened (nothing to interact with there, or they're busy: shopkeepers behind a counter only open their shop)";
            if (detail != null) o["detail"] = detail;
            if (notes.Count > 0) o["note"] = string.Join("; ", notes);
            if (menu) o["menu"] = Menus.Describe();
            return Done(o);
        }

        public override void Cancel(string why)
        {
            walk?.Cancel(why);
            base.Cancel(why);
        }
    }

    /// <summary>Walk to a shop, open it, buy, close it: one call.</summary>
    public class BuyJob : Job
    {
        int phase; double t;
        ActJob open; MenuJob buy, closing;
        string refusal;
        public BuyJob(Req r) : base(r) { }
        public override string Describe() => "shopping";
        public override bool Tick(double dt)
        {
            t += dt;
            if (t > 240) return Fail("took too long");
            if (phase == 0)
            {
                var dest = Places.ResolvePlace(Req.Str("at") ?? "pierre", out string err);
                if (dest == null) return Fail(err);
                open = new ActJob(null, false, null, null, 1, false) { Silent = true, placeDest = dest, autoRead = false };
                phase = 1;
                return false;
            }
            if (phase == 1)
            {
                open.Tick(dt);
                if (open.Result == null) return false;
                if (Game1.activeClickableMenu is DialogueBox q && q.isQuestion)
                {
                    // e.g. Marnie: "Supplies Shop / Purchase Animals / Leave"
                    var pick = q.responses.Select((r, i) => (r, i)).FirstOrDefault(x => Util.Norm(x.r.responseText).Contains("shop") || Util.Norm(x.r.responseText).Contains("suppl") || Util.Norm(x.r.responseText).Contains("buy"));
                    var res = Menus.TryAnswer(pick.r != null ? pick.i.ToString() : "0");
                    if (res == "wait") return false;
                }
                if (Game1.activeClickableMenu is DialogueBox said && !said.isQuestion)
                {
                    // The counter answered with a line instead of the shop ("Come back when Pierre's tending the shop."): close it and say so.
                    refusal = Menus.Summary();
                    closing = new MenuJob(null, "close") { Silent = true };
                    phase = 3;
                    return false;
                }
                if (!(Game1.activeClickableMenu is ShopMenu))
                {
                    if (t > 200 || open.Result["detail"] != null && Game1.activeClickableMenu == null) return Done(new JObject { ["result"] = "shop_not_open", ["detail"] = open.Result["detail"] ?? "the shop didn't open", ["menu"] = Menus.Summary() });
                    return false;
                }
                buy = new MenuJob(Req, "buy") { Silent = true };
                phase = 2;
                return false;
            }
            if (phase == 2)
            {
                buy.Tick(dt);
                if (buy.Result == null) return false;
                if (Game1.activeClickableMenu is ShopMenu shop && shop.readyToClose()) shop.exitThisMenu(false);
                var o = new JObject();
                foreach (var kv in buy.Result) if (kv.Key != "menu_now") o[kv.Key] = kv.Value;
                return Done(o);
            }
            if (phase == 3)
            {
                closing.Tick(dt);
                if (closing.Result == null) return false;
                return Done(new JObject { ["result"] = "shop_not_open", ["detail"] = "the shop didn't open: " + refusal });
            }
            return false;
        }
    }

    /// <summary>Eat or drink an item: select it, ask the game's own "Eat X?" question, answer yes.</summary>
    public class EatJob : Job
    {
        int phase; double t; float e0; int h0; string what;
        public EatJob(Req r) : base(r) { }
        public override bool Tick(double dt)
        {
            var me = Game1.player;
            t += dt;
            if (phase == 0)
            {
                int slot = Util.FindSlot(me, Req.Str("item"));
                if (slot < 0) return Fail($"no '{Req.Str("item")}' in inventory");
                Util.Select(me, slot);
                var obj = me.ActiveObject;
                if (obj == null || obj.Edibility == -300) return Fail($"{me.CurrentItem?.DisplayName} isn't edible");
                if (Act.Busy(me)) { if (t > 5) return Fail("busy"); return false; }
                what = obj.DisplayName; e0 = me.Stamina; h0 = me.health;
                me.faceDirection(2);
                me.itemToEat = obj;
                me.FarmerSprite.setCurrentSingleAnimation(304);
                bool drink = Game1.objectData.TryGetValue(obj.ItemId, out var data) && data.IsDrink;
                Game1.currentLocation.createQuestionDialogue(Game1.content.LoadString(drink ? "Strings\\StringsFromCSFiles:Game1.cs.3159" : "Strings\\StringsFromCSFiles:Game1.cs.3160", obj.DisplayName), Game1.currentLocation.createYesNoResponses(), "Eat");
                phase = 1; t = 0;
                return false;
            }
            if (phase == 1)
            {
                var r = Menus.TryAnswer("Yes");
                if (r == "wait") { if (t > 5) return Fail("the eat question never became clickable"); return false; }
                if (r != null) return Fail(r);
                phase = 2; t = 0;
                return false;
            }
            if (t < 0.5 || (me.isEating && t < 6)) return false;
            return Done(new JObject { ["result"] = "ate", ["item"] = what, ["energy_gained"] = (int)(me.Stamina - e0), ["health_gained"] = me.health - h0 });
        }
    }

    /// <summary>Walk to the shipping bin and ship items (all of the named ones, or a count) with the game's own Farm.shipItem.</summary>
    public class ShipJob : Job
    {
        GotoJob walk;
        public ShipJob(Req r) : base(r) { }
        public override string Describe() => "shipping";
        public override bool Tick(double dt)
        {
            var me = Game1.player;
            var farm = Game1.getFarm();
            var bin = Places.ShippingBinTile(me);
            if (bin == null) return Fail("no shipping bin");
            bool near = me.currentLocation == farm && me.TilePoint.X >= bin.Value.X - 1 && me.TilePoint.X <= bin.Value.X + 2 && Math.Abs(me.TilePoint.Y - bin.Value.Y) <= 1;
            if (!near)
            {
                if (walk == null) walk = new GotoJob(null, new Dest { Label = "shipping bin", Loc = farm.NameOrUniqueName, Tile = bin, Adjacent = true }, 180) { Silent = true };
                walk.Tick(dt);
                if (walk.Result == null) return false;
                if ((string)walk.Result["result"] != "arrived") return Done(new JObject { ["result"] = "could_not_reach", ["detail"] = walk.Result });
            }
            var names = (Req.Args["items"] as JArray)?.Select(x => (string)x).ToList() ?? new List<string>();
            if (Req.Str("item") != null) names.Add(Req.Str("item"));
            if (names.Count == 0) return Fail("say which items to ship (item or items)");
            int? count = Req.Int("count");
            var shipped = new JArray();
            int value = 0;
            foreach (var name in names)
            {
                int slot = Util.FindSlot(me, name);
                if (slot < 0) { shipped.Add(new JObject { ["item"] = name, ["error"] = "not in inventory" }); continue; }
                var it = me.Items[slot];
                if (!(it is SObject so) || !so.canBeShipped()) { shipped.Add(new JObject { ["item"] = it.DisplayName, ["error"] = "can't be shipped" }); continue; }
                int n = Math.Min(count ?? it.Stack, it.Stack);
                Item toShip = n >= it.Stack ? it : it.getOne();
                if (n < it.Stack) { toShip.Stack = n; it.Stack -= n; } else me.Items[slot] = null;
                farm.getShippingBin(me).Add(toShip);
                farm.lastItemShipped = toShip;
                value += (toShip as SObject).sellToStorePrice() * n;
                shipped.Add(new JObject { ["item"] = toShip.DisplayName, ["count"] = n });
            }
            if (shipped.Count > 0) Game1.playSound("Ship");
            return Done(new JObject { ["result"] = "shipped", ["items"] = shipped, ["about"] = $"~{value}g, paid overnight" });
        }
    }

    /// <summary>Go to bed and answer "go to sleep" with yes. In multiplayer the day ends when everyone is in bed.</summary>
    public class SleepJob : Job
    {
        GotoJob walk;
        int phase; double t;
        readonly string date0 = State.Date();
        public SleepJob(Req r, JObject unused) : base(r) { }
        public override string Describe() => "going to bed";
        public override bool Tick(double dt)
        {
            var me = Game1.player;
            t += dt;
            if (phase == 0)
            {
                var home = Utility.getHomeOfFarmer(me);
                var bed = home.GetPlayerBedSpot();
                if (walk == null) walk = new GotoJob(null, new Dest { Label = "bed", Loc = home.NameOrUniqueName, Tile = bed }, 300) { Silent = true };
                if (walk.Result == null) { walk.Tick(dt); if (walk.Result == null) return false; }
                string res = (string)walk.Result["result"];
                if (res != "arrived" && !(res == "interrupted" && IsSleepQuestion())) return Done(new JObject { ["result"] = "could_not_reach_bed", ["detail"] = walk.Result });
                phase = 1; t = 0;
                return false;
            }
            if (phase == 1)
            {
                if (!IsSleepQuestion())
                {
                    if (t < 1.0) return false;
                    // Standing in bed without having moved there does not ask; ask the same question the bed would.
                    if (Game1.activeClickableMenu == null)
                        Game1.currentLocation.createQuestionDialogue(Game1.content.LoadString("Strings\\Locations:FarmHouse_Bed_GoToSleep"), Game1.currentLocation.createYesNoResponses(), "Sleep");
                    else return Done(new JObject { ["result"] = "menu_in_the_way", ["menu"] = Menus.Describe() });
                }
                phase = 2; t = 0;
                return false;
            }
            if (phase == 2)
            {
                var r = Menus.TryAnswer("Yes");
                if (r == "wait") { if (t > 5) return Fail("sleep question never became clickable"); return false; }
                if (r != null) return Fail(r);
                phase = 3; t = 0;
                return false;
            }
            // Wait for the night: the shipping summary (or straight to morning), unless others are still up.
            if (Game1.activeClickableMenu is ShippingMenu sm)
            {
                if (t < 1.5) return false;
                return Done(new JObject { ["result"] = "night_over", ["shipped"] = Menus.Shipped(sm), ["detail"] = "the end-of-day summary is open: sdv_menu ok to start the new day" });
            }
            if (Game1.activeClickableMenu is ReadyCheckDialog && t > 3)
                return Done(new JObject { ["result"] = "waiting_for_others", ["detail"] = "in bed; the night starts when every player is in bed (or passes out at 2am)" });
            if (State.Date() != date0 && Game1.activeClickableMenu == null && t > 2)
                return Done(new JObject { ["result"] = "new_day", ["date"] = State.Date(), ["detail"] = "slept; nothing was shipped" });
            if (t > 40) return Done(new JObject { ["result"] = "sleeping", ["detail"] = "in bed; the night hasn't finished yet (sdv_state to check)" });
            return false;
        }

        static bool Context_IsMultiplayer() => StardewModdingAPI.Context.IsMultiplayer;

        static bool IsSleepQuestion()
        {
            return Game1.activeClickableMenu is DialogueBox db && db.isQuestion && Game1.currentLocation.lastQuestionKey == "Sleep";
        }
    }
}
