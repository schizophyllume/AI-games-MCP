using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;

namespace SdvHarness
{
    public class ModConfig
    {
        /// <summary>Localhost port for the AI bridge. The SDV_HARNESS_PORT environment variable overrides it (one port per game copy).</summary>
        public int Port { get; set; } = 51790;

        /// <summary>Stream overlay web page (OBS browser source). 0 = bridge port + 100. SDV_OVERLAY_PORT overrides.</summary>
        public int OverlayPort { get; set; } = 0;

        /// <summary>A .vrm model shown as the streamer's face on the overlay. SDV_OVERLAY_AVATAR overrides.</summary>
        public string AvatarPath { get; set; } = "";

        /// <summary>The name shown on the overlay (default: the farmer's name). SDV_PERSONA overrides.</summary>
        public string Persona { get; set; } = "";
    }

    /// <summary>Something the player does over several ticks (walking, using tools, menus). One at a time.</summary>
    public abstract class Job
    {
        public Req Req;
        public JObject Result;
        public bool Silent;      // run inside another job: store the result instead of replying
        protected Job(Req req) { Req = req; }

        /// <summary>Advance one tick; return true when finished (after replying).</summary>
        public abstract bool Tick(double dt);
        public virtual string Describe() => GetType().Name;

        protected void Reply(JObject o)
        {
            Result = o;
            if (Silent) return;
            o["status"] = State.Brief();
            Req?.Reply(o);
        }

        protected bool Done(JObject o) { Reply(o); return true; }
        protected bool Fail(string why) { Reply(new JObject { ["result"] = "failed", ["detail"] = why }); return true; }

        public virtual void Cancel(string why)
        {
            if (Silent) { Result = new JObject { ["result"] = "cancelled", ["detail"] = why }; return; }
            Req?.Reply(new JObject { ["result"] = "cancelled", ["detail"] = why, ["status"] = State.Brief() });
        }
    }

    public class ModEntry : Mod
    {
        public static ModEntry Instance;
        static IMonitor monitor;
        public Bridge Bridge;
        Job current;
        readonly Queue<Job> after = new Queue<Job>();
        public readonly List<JObject> PendingEvents = new List<JObject>();
        string lastLocation;
        int lastTime;
        int drawEvery = 1, drawTick;
        readonly bool aiCopy = Environment.GetEnvironmentVariable("SDV_AI_COPY") == "1";
        string persona;
        int statusTick;
        public string Persona => !string.IsNullOrEmpty(persona) ? persona : Context.IsWorldReady ? Game1.player.Name : "farmer";
        public string CurrentJob => current?.Describe();

        public static void Log(string s, LogLevel level = LogLevel.Debug) => monitor?.Log(s, level);

        public override void Entry(IModHelper helper)
        {
            Instance = this;
            monitor = Monitor;
            var config = helper.ReadConfig<ModConfig>();
            int port = config.Port;
            var env = Environment.GetEnvironmentVariable("SDV_HARNESS_PORT");
            if (!string.IsNullOrEmpty(env) && int.TryParse(env, out int ep)) port = ep;
            Bridge = new Bridge(port);
            try { Bridge.Start(); Monitor.Log($"AI bridge listening on 127.0.0.1:{port}", LogLevel.Info); }
            catch (Exception e) { Monitor.Log($"AI bridge could not listen on {port}: {e.Message}", LogLevel.Error); }

            // Windowless AI copies don't need 60 drawn frames a second: SDV_HARNESS_FPS=10 draws 10 (screenshots still get a fresh frame).
            var fps = Environment.GetEnvironmentVariable("SDV_HARNESS_FPS");
            if (!string.IsNullOrEmpty(fps) && int.TryParse(fps, out int f) && f > 0 && f < 60) drawEvery = Math.Max(1, 60 / f);

            int overlayPort = config.OverlayPort > 0 ? config.OverlayPort : port + 100;
            var envOverlay = Environment.GetEnvironmentVariable("SDV_OVERLAY_PORT");
            if (!string.IsNullOrEmpty(envOverlay) && int.TryParse(envOverlay, out int op)) overlayPort = op;
            Overlay.AvatarPath = Environment.GetEnvironmentVariable("SDV_OVERLAY_AVATAR") is string av && av.Length > 0 ? av : config.AvatarPath;
            persona = Environment.GetEnvironmentVariable("SDV_PERSONA") is string pn && pn.Length > 0 ? pn : config.Persona;
            try
            {
                Overlay.Start(overlayPort, System.IO.Path.Combine(helper.DirectoryPath, "overlay"));
                StreamFrames.Start();
                Monitor.Log($"stream overlay on http://127.0.0.1:{overlayPort}/", LogLevel.Info);
            }
            catch (Exception e) { Monitor.Log($"stream overlay could not listen on {overlayPort}: {e.Message}", LogLevel.Warn); }

            var harmony = new Harmony(ModManifest.UniqueID);
            Chat.Patch(harmony);
            harmony.Patch(AccessTools.Method(typeof(Game1), "renderScreenBuffer"), postfix: new HarmonyMethod(typeof(ModEntry), nameof(AfterScreenBuffer)));
            harmony.Patch(AccessTools.Method(typeof(BobberBar), nameof(BobberBar.update)), prefix: new HarmonyMethod(typeof(FishJob), nameof(FishJob.BarUpdatePrefix)));
            harmony.Patch(AccessTools.Method(typeof(Game1), nameof(Game1.didPlayerJustRightClick)), postfix: new HarmonyMethod(typeof(Act), nameof(Act.JustRightClickPostfix)));

            helper.Events.GameLoop.UpdateTicked += OnUpdateTicked;
            helper.Events.GameLoop.DayStarted += (s, e) =>
            {
                Emit(new JObject { ["event"] = "day_started", ["date"] = State.Date() });
                Overlay.Post("action", "a new day: " + State.Date());
            };
            helper.Events.GameLoop.ReturnedToTitle += (s, e) => { CancelJob("returned to title"); Emit(new JObject { ["event"] = "title_screen" }); };
            helper.Events.Multiplayer.PeerConnected += (s, e) => Emit(new JObject { ["event"] = "player_joined", ["id"] = e.Peer.PlayerID.ToString() });
            helper.Events.Multiplayer.PeerDisconnected += (s, e) => Emit(new JObject { ["event"] = "player_left", ["id"] = e.Peer.PlayerID.ToString() });
            helper.Events.Display.MenuChanged += OnMenuChanged;
            helper.Events.Player.InventoryChanged += (s, e) =>
            {
                if (!e.IsLocalPlayer) return;
                foreach (var a in e.Added) Emit(new JObject { ["event"] = "got_item", ["item"] = a.DisplayName, ["stack"] = a.Stack });
                foreach (var q in e.QuantityChanged)
                    if (q.NewSize > q.OldSize) Emit(new JObject { ["event"] = "got_item", ["item"] = q.Item.DisplayName, ["stack"] = q.NewSize - q.OldSize });
            };
        }

        /// <summary>
        /// Capture after the game joins its world and UI layers onto the screen. SMAPI's Rendered event comes before
        /// that, so it would miss the HUD and menus like the character screen.
        /// </summary>
        static void AfterScreenBuffer()
        {
            try { Screenshot.OnRendered(); StreamFrames.OnRendered(); }
            catch (Exception e) { Log("capture: " + e.Message, LogLevel.Trace); }
        }

        public void Emit(JObject evt)
        {
            Bridge?.Broadcast(evt);
        }

        void OnMenuChanged(object sender, MenuChangedEventArgs e)
        {
            if (e.NewMenu == null) return;
            Emit(new JObject { ["event"] = "menu_opened", ["menu"] = Menus.Summary() });
        }

        public void QueueAfter(Job j) => after.Enqueue(j);

        void OnUpdateTicked(object sender, UpdateTickedEventArgs e)
        {
            Bridge?.Pump(Handle);
            if (++statusTick % 30 == 0) { Overlay.SetStatus(State.Stream()); MoneyWatch.Tick(); Sightings.Tick(); }
            if (aiCopy) InputSim.HideCursor(); // nobody's mouse: no arrow on stream, and tools aim where the farmer faces
            if (drawEvery > 1 && ++drawTick % drawEvery != 0 && !Screenshot.Pending && !Overlay.WantsFrames && Game1.gameMode == Game1.playingGameMode)
                GameRunner.instance?.SuppressDraw();
            double dt = 1.0 / 60.0;
            if (!(current is FishJob)) FishJob.ReleaseBar(); // never leave a bobber bar frozen without its job
            if (current != null)
            {
                bool done;
                try { done = current.Tick(dt); }
                catch (Exception ex)
                {
                    Monitor.Log($"job {current.Describe()} crashed: {ex}", LogLevel.Error);
                    current.Req?.Fail($"{current.Describe()} crashed: {ex.GetType().Name}: {ex.Message}");
                    done = true;
                }
                if (done)
                {
                    StreamLines.Finished(current);
                    current = after.Count > 0 ? after.Dequeue() : null;
                }
            }
            if (Context.IsWorldReady)
            {
                string loc = Game1.player.currentLocation?.NameOrUniqueName;
                if (loc != lastLocation && loc != null && lastLocation != null)
                    Emit(new JObject { ["event"] = "entered", ["location"] = Util.LocLabel(Game1.player.currentLocation) });
                lastLocation = loc;
                if (Game1.timeOfDay != lastTime)
                {
                    if (Game1.timeOfDay == 2400 || Game1.timeOfDay == 2500)
                        Emit(new JObject { ["event"] = "late", ["text"] = $"It's {Util.Time(Game1.timeOfDay)}. You pass out at 2:00 am (and lose money): go to bed (sdv_sleep)." });
                    lastTime = Game1.timeOfDay;
                }
            }
        }

        void StartJob(Job j)
        {
            CancelJob("replaced by a new command");
            current = j;
            StreamLines.Started(j);
        }

        public void CancelJob(string why)
        {
            after.Clear();
            if (current == null) return;
            var j = current;
            current = null;
            j.Cancel(why);
        }

        static byte[] Wav(Req r)
        {
            var b64 = r.Str("wav_b64");
            if (string.IsNullOrEmpty(b64)) return null;
            try { return Convert.FromBase64String(b64); } catch { return null; }
        }

        static readonly HashSet<string> BodyCommands = new HashSet<string> { "goto", "use", "interact", "work", "fish", "ship", "sleep", "eat", "buy", "drop" };

        /// <summary>A leftover shop, chest or letter would block walking and acting: close it. Dialogue and questions need the AI's attention instead.</summary>
        bool ClearMenuFor(Req r)
        {
            var m = Game1.activeClickableMenu;
            if (m == null && !Game1.eventUp) return true;
            if (Game1.eventUp && m == null) { r.Fail("a cutscene is playing: sdv_menu continue reads it (or skip, if skippable)"); return false; }
            if (m is ShopMenu || m is ItemGrabMenu || m is LetterViewerMenu || m is StardewValley.Menus.GameMenu)
            {
                if (m is ShopMenu shop && shop.heldItem is Item held && Game1.player.addItemToInventoryBool(held)) shop.heldItem = null;
                if (m.readyToClose()) { m.exitThisMenu(false); return true; }
            }
            r.Fail("a menu is open: " + Menus.Summary() + ". Answer or close it first with sdv_menu (continue / choose / close).");
            return false;
        }

        /// <summary>sdv_fish play=..: the AI's call on a fish that's on the line.</summary>
        void FishPlay(Req r)
        {
            if (current is FishJob fj && fj.WaitingForPlay)
            {
                if (r.Str("play") == null) { r.Fail("a fish is on the line: answer the read with play=reel, hold or slack"); return; }
                var err = fj.Play(r);
                if (err != null) r.Fail(err);
                return;
            }
            if (current is FishJob) { r.Fail("no read is waiting yet: the fish is still pulling (the next read comes by itself)"); return; }
            if (Game1.activeClickableMenu is BobberBar)
            {
                var j = new FishJob(r);
                j.AdoptBar();
                StartJob(j);
                return;
            }
            r.Fail("no fish on the line: sdv_fish without play casts first");
        }

        bool NeedWorld(Req r)
        {
            if (Context.IsWorldReady) return true;
            r.Fail("not in a game yet (on the title screen or loading). Use sdv_title to load/host a farm or join one.");
            return false;
        }

        void Handle(Req r)
        {
            switch (r.Cmd)
            {
                case "ping":
                    r.Reply(new JObject { ["pong"] = true, ["world_ready"] = Context.IsWorldReady });
                    return;
                case "state":
                    r.Reply(State.Full());
                    return;
                case "title":
                    Title.Handle(r, StartJob);
                    return;
                case "screenshot":
                    Screenshot.Request(r);
                    return;
                case "menu" when !Context.IsWorldReady && (r.Str("action") ?? "read") == "read":
                    r.Reply(Menus.Describe()); // the title screen's menus (e.g. a new farm's character screen) can be read too
                    return;
                case "debug":
                    // Test-only: the game's own debug commands, when SDV_HARNESS_DEBUG=1. Not offered to the AI.
                    if (Environment.GetEnvironmentVariable("SDV_HARNESS_DEBUG") != "1") { r.Fail("debug commands are off"); return; }
                    if (r.Str("probe") == "check" && Context.IsWorldReady)
                    {
                        var pt = Util.ParsePoint(r.Args["tile"]).Value;
                        var loc = Game1.currentLocation;
                        var o = new JObject
                        {
                            ["index_mine"] = loc.getTileIndexAt(pt.X, pt.Y, "Buildings", "mine"),
                            ["index_any"] = loc.getTileIndexAt(pt.X, pt.Y, "Buildings"),
                            ["grab"] = Util.P(Game1.player.GetGrabTile()),
                            ["same_loc"] = loc == Game1.player.currentLocation,
                            ["facing"] = Game1.player.FacingDirection,
                        };
                        if (r.Bool("press") == true) o["checkAction"] = loc.checkAction(new xTile.Dimensions.Location(pt.X, pt.Y), Game1.viewport, Game1.player);
                        r.Reply(o);
                        return;
                    }
                    r.Reply(new JObject { ["handled"] = DebugCommands.TryHandle((r.Str("command") ?? "").Split(' ')) });
                    return;
                case "think":
                {
                    string text = (r.Str("text") ?? "").Trim();
                    if (text.Length == 0) { r.Fail("nothing to think"); return; }
                    if (text.Length > 300) text = text.Substring(0, 300);
                    Overlay.Post("thought", text, null, Wav(r));
                    r.Reply(new JObject { ["shown"] = true });
                    return;
                }
                case "feed":
                    // Lines from outside the game for the overlay (e.g. the AI's Twitch replies).
                    Overlay.Post(r.Str("kind") ?? "action", r.Str("text") ?? "", r.Str("from"), Wav(r));
                    r.Reply(new JObject { ["shown"] = true });
                    return;
                case "stop":
                    CancelJob("stopped");
                    if (Context.IsWorldReady) { Game1.player.controller = null; Game1.player.Halt(); }
                    r.Reply(new JObject { ["stopped"] = true, ["status"] = State.Brief() });
                    return;
            }
            if (!NeedWorld(r)) return;
            if (r.Cmd == "fish" && (r.Str("play") != null || Game1.activeClickableMenu is BobberBar)) { FishPlay(r); return; }
            var me = Game1.player;
            if (BodyCommands.Contains(r.Cmd) && !ClearMenuFor(r)) return;
            switch (r.Cmd)
            {
                case "look":
                {
                    int radius = Math.Clamp(r.Int("radius") ?? 12, 3, 60);
                    var loc = r.Str("location") != null ? Util.FindLocation(r.Str("location")) : me.currentLocation;
                    if (loc == null) { r.Fail("no location named " + r.Str("location")); return; }
                    var center = loc == me.currentLocation ? me.TilePoint : new Point(loc.Map.Layers[0].LayerWidth / 2, loc.Map.Layers[0].LayerHeight / 2);
                    if (Util.ParsePoint(r.Args["center"]) is Point cp) center = cp;
                    var o = new JObject { ["map"] = World.Map(loc, center, radius), ["things"] = World.Things(loc, center, radius) };
                    if (loc != me.currentLocation) o["note"] = "another location: its people and objects may be out of date for a farmhand";
                    o["status"] = State.Brief();
                    r.Reply(o);
                    return;
                }
                case "tile":
                {
                    var p = Util.ParsePoint(r.Args["tile"]) ?? me.TilePoint;
                    r.Reply(World.DescribeTile(me.currentLocation, p));
                    return;
                }
                case "places":
                    r.Reply(Places.List());
                    return;
                case "farm":
                    r.Reply(FarmReport.Get());
                    return;
                case "goto":
                {
                    var dest = Places.Resolve(r, out string err);
                    if (dest == null) { r.Fail(err); return; }
                    StartJob(new GotoJob(r, dest, Math.Clamp(r.Num("timeout") ?? 120, 5, 600)) { ClearDebris = r.Bool("clear") ?? true });
                    return;
                }
                case "face":
                {
                    int d = Util.ParseDir(r.Str("dir"));
                    if (Util.ParsePoint(r.Args["tile"]) is Point fp) d = Util.DirTo(me.TilePoint, fp);
                    if (d < 0) { r.Fail("give dir (up/down/left/right) or tile [x,y]"); return; }
                    me.faceDirection(d);
                    r.Reply(new JObject { ["facing"] = Util.Dir(d), ["status"] = State.Brief() });
                    return;
                }
                case "select":
                {
                    int slot = Util.FindSlot(me, r.Str("item"));
                    if (slot < 0) { r.Fail($"no '{r.Str("item")}' in inventory. Inventory: " + string.Join(", ", me.Items.Where(i => i != null).Select(i => i.DisplayName))); return; }
                    var err = Util.Select(me, slot);
                    if (err != null) { r.Fail(err); return; }
                    r.Reply(new JObject { ["holding"] = Util.Item(me.CurrentItem), ["status"] = State.Brief() });
                    return;
                }
                case "use":
                case "interact":
                {
                    var job = Act.Make(r, r.Cmd == "use", out string err);
                    if (job == null) { r.Fail(err); return; }
                    StartJob(job);
                    return;
                }
                case "work":
                {
                    var job = Work.Make(r, out string err);
                    if (job == null) { if (err != null) r.Fail(err); return; }
                    StartJob(job);
                    return;
                }
                case "eat":
                    StartJob(new EatJob(r));
                    return;
                case "drop":
                    r.Reply(Act.Drop(r.Str("item"), r.Int("count"), r.Bool("trash") ?? false));
                    return;
                case "buy":
                    StartJob(new BuyJob(r));
                    return;
                case "ship":
                    StartJob(new ShipJob(r));
                    return;
                case "fish":
                    StartJob(new FishJob(r));
                    return;
                case "sleep":
                    StartJob(new SleepJob(r, null));
                    return;
                case "menu":
                    Menus.Handle(r, StartJob);
                    return;
                case "say":
                {
                    var err = Chat.Say(r.Str("text"), r.Str("to"));
                    if (err != null) r.Fail(err); else r.Reply(new JObject { ["said"] = r.Str("text") });
                    return;
                }
                case "wait":
                {
                    int minutes = Math.Clamp(r.Int("minutes") ?? 10, 1, 600);
                    StartJob(new WaitMinutesJob(r, minutes));
                    return;
                }
                case "info":
                    r.Reply(Info.Get(r.Str("query")));
                    return;
                case "craft":
                    r.Reply(Crafting.Craft(r.Str("item"), Math.Clamp(r.Int("count") ?? 1, 1, 99)));
                    return;
                case "recipes":
                    r.Reply(Crafting.List());
                    return;
            }
            r.Fail("unknown command " + r.Cmd);
        }
    }

    /// <summary>Wait real seconds (e.g. for an eating animation), then report.</summary>
    public class WaitJob : Job
    {
        double left; readonly string what;
        public WaitJob(Req r, double seconds, string what) : base(r) { left = seconds; this.what = what; }
        public override bool Tick(double dt)
        {
            left -= dt;
            if (left > 0) return false;
            return Done(new JObject { ["result"] = "done", ["what"] = what });
        }
    }

    /// <summary>Let game time pass (stops early if a menu opens or someone talks in chat).</summary>
    public class WaitMinutesJob : Job
    {
        readonly int target; int chatSeen; double elapsed;
        public WaitMinutesJob(Req r, int minutes) : base(r)
        {
            target = Utility.ModifyTime(Game1.timeOfDay, minutes);
            chatSeen = Chat.Count;
        }
        public override string Describe() => $"waiting until {Util.Time(target)}";
        public override bool Tick(double dt)
        {
            elapsed += dt;
            if (Chat.Count != chatSeen) return Done(new JObject { ["result"] = "chat", ["detail"] = "someone said something" });
            if (Game1.activeClickableMenu != null && !(Game1.activeClickableMenu is ChatBox)) return Done(new JObject { ["result"] = "menu", ["detail"] = Menus.Summary() });
            if (Game1.timeOfDay >= target || elapsed > 600) return Done(new JObject { ["result"] = "done" });
            return false;
        }
    }
}
