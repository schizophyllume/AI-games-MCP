using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using Newtonsoft.Json.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Network;

namespace SdvHarness
{
    /// <summary>Title screen: list saves, load or host a farm, start a new one, join someone else's, create a farmhand.</summary>
    public static class Title
    {
        public static void Handle(Req r, Action<Job> start)
        {
            string action = (r.Str("action") ?? "status").ToLowerInvariant();
            switch (action)
            {
                case "status":
                    r.Reply(Status());
                    return;
                case "load":
                case "host":
                case "join":
                case "new":
                case "customize":
                case "exit":
                    start(new TitleJob(r, action));
                    return;
            }
            r.Fail("title action must be status, load, host, join, new, customize or exit");
        }

        public static JObject Status()
        {
            var o = new JObject { ["screen"] = State.Screen() };
            if (Context.IsWorldReady)
            {
                o["in_game"] = true;
                o["mode"] = !Context.IsMultiplayer ? "single player" : Context.IsMainPlayer ? "host" : "farmhand";
                return o;
            }
            var saves = new JArray();
            try
            {
                foreach (var dir in Directory.GetDirectories(Constants.SavesPath).OrderByDescending(Directory.GetLastWriteTime))
                {
                    var info = Path.Combine(dir, "SaveGameInfo");
                    if (!File.Exists(info)) continue;
                    var s = new JObject { ["save"] = Path.GetFileName(dir) };
                    try
                    {
                        var x = new XmlDocument();
                        x.Load(info);
                        s["farmer"] = x.SelectSingleNode("/Farmer/name")?.InnerText;
                        s["farm"] = x.SelectSingleNode("/Farmer/farmName")?.InnerText;
                        s["date"] = $"{x.SelectSingleNode("/Farmer/seasonForSaveGame")?.InnerText switch { "0" => "spring", "1" => "summer", "2" => "fall", "3" => "winter", var z => z }} {x.SelectSingleNode("/Farmer/dayOfMonthForSaveGame")?.InnerText}, year {x.SelectSingleNode("/Farmer/yearForSaveGame")?.InnerText}";
                    }
                    catch { }
                    saves.Add(s);
                }
            }
            catch (Exception e) { o["saves_error"] = e.Message; }
            o["saves"] = saves;
            o["menu"] = Menus.Summary();
            if (Game1.activeClickableMenu is TitleMenu && TitleMenu.subMenu is FarmhandMenu fm) o["joining"] = JoinStatus(fm);
            o["how"] = "load save=<name> (single player) | host save=<name> (co-op) | join address=<ip> or invite=<code> [farmer=<existing farmhand name>] | new name=.. farm=.. [host=true cabins=N] | customize name=.. (new farmhand) | exit (back to title)";
            return o;
        }

        static JObject JoinStatus(FarmhandMenu fm)
        {
            var o = new JObject();
            var client = fm.client;
            if (client != null)
            {
                o["connected"] = client.connectionStarted && !client.timedOut;
                if (client.timedOut) o["failed"] = true;
                if (client.connectionMessage != null) o["message"] = client.connectionMessage;
            }
            var slots = new JArray();
            foreach (var s in fm.MenuSlots.OfType<FarmhandMenu.FarmhandSlot>())
                slots.Add(new JObject { ["farmer"] = s.Farmer.isCustomized.Value ? s.Farmer.Name : "(new farmhand: empty cabin)", ["taken_by_someone_else"] = s.BelongsToAnotherPlayer() });
            o["farmhand_slots"] = slots;
            return o;
        }

        /// <summary>The Steam/Galaxy layer (internal in the game, so read by reflection).</summary>
        public static StardewValley.SDKs.SDKHelper Sdk()
        {
            var p = typeof(Program).GetProperty("sdk", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            return p?.GetValue(null) as StardewValley.SDKs.SDKHelper;
        }

        public static TitleMenu TitleScreen()
        {
            if (Game1.activeClickableMenu is TitleMenu tm)
            {
                if (TitleMenu.subMenu == null) tm.skipToTitleButtons();
                return tm;
            }
            return null;
        }

        public static void SetPrivate(object o, string field, object value)
        {
            var f = o.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            f?.SetValue(o, value);
        }

        static readonly System.Collections.Generic.Dictionary<string, string> ColorNames = new System.Collections.Generic.Dictionary<string, string>
        {
            ["orange"] = "ff5000", ["brightorange"] = "ff4000", ["ginger"] = "ff8a1f", // hair art shades colours darker: these look right in game ["red"] = "c8322a", ["auburn"] = "8c3a1e",
            ["blonde"] = "f2d27a", ["blond"] = "f2d27a", ["yellow"] = "f5d23c", ["brown"] = "6b4226", ["darkbrown"] = "3e2615",
            ["black"] = "1e1a1a", ["white"] = "f2f2f2", ["grey"] = "8a8a8a", ["gray"] = "8a8a8a", ["silver"] = "c8c8d2",
            ["pink"] = "f08cb4", ["purple"] = "7a4ab8", ["blue"] = "3c64c8", ["teal"] = "2a9a96", ["green"] = "3c9a3c",
        };

        static Microsoft.Xna.Framework.Color? Hex(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            if (ColorNames.TryGetValue(Util.Norm(s), out var named)) s = named;
            s = s.TrimStart('#');
            if (s.Length != 6 || !int.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out int v)) return null;
            return new Microsoft.Xna.Framework.Color((v >> 16) & 255, (v >> 8) & 255, v & 255);
        }

        /// <summary>Appearance choices from the character screen, set with the game's own Farmer methods.</summary>
        public static void ApplyLooks(Farmer f, Req r, CharacterCustomization cc = null)
        {
            // The character screen keeps colour sliders and copies them onto the farmer, so set the sliders too.
            if (Hex(r.Str("hair_color")) is Microsoft.Xna.Framework.Color hc0) cc?.hairColorPicker?.setColor(hc0);
            if (Hex(r.Str("eye_color")) is Microsoft.Xna.Framework.Color ec0) cc?.eyeColorPicker?.setColor(ec0);
            if (Hex(r.Str("pants_color")) is Microsoft.Xna.Framework.Color pc0) cc?.pantsColorPicker?.setColor(pc0);
            if (r.Int("hair") is int hair) f.changeHairStyle(hair);
            if (r.Int("skin") is int skin) f.changeSkinColor(skin);
            if (r.Int("accessory") is int acc) f.changeAccessory(acc - 1); // 0 = none, like the screen's numbering
            if (r.Str("shirt") is string shirt) f.changeShirt(shirt);
            if (r.Str("pants") is string pants) f.changePantStyle(pants);
            if (Hex(r.Str("hair_color")) is Microsoft.Xna.Framework.Color hc) f.changeHairColor(hc);
            if (Hex(r.Str("eye_color")) is Microsoft.Xna.Framework.Color ec) f.changeEyeColor(ec);
            if (Hex(r.Str("pants_color")) is Microsoft.Xna.Framework.Color pc) f.changePantsColor(pc);
        }

        /// <summary>Fill in a character creation screen and press OK, like a player would.</summary>
        public static string Customize(CharacterCustomization cc, Req r)
        {
            string name = r.Str("name");
            if (string.IsNullOrWhiteSpace(name)) return "customize needs name";
            var nameBox = Menus.Get<TextBox>(cc, "nameBox");
            var farmBox = Menus.Get<TextBox>(cc, "farmnameBox");
            var favBox = Menus.Get<TextBox>(cc, "favThingBox");
            string farm = r.Str("farm") ?? (name + " Farm"), fav = r.Str("favorite") ?? "friends";
            if (nameBox != null) nameBox.Text = name;
            if (farmBox != null) farmBox.Text = farm;
            if (favBox != null) favBox.Text = fav;
            // The boxes only copy their text to the player on typing events; OK checks the player.
            Game1.player.Name = name;
            Game1.player.displayName = name;
            if (cc.source == CharacterCustomization.Source.NewGame || cc.source == CharacterCustomization.Source.HostNewFarm) Game1.player.farmName.Value = farm;
            Game1.player.favoriteThing.Value = fav;
            var m = typeof(CharacterCustomization).GetMethod("optionButtonClick", BindingFlags.Instance | BindingFlags.NonPublic);
            if (r.Str("gender") is string g) m.Invoke(cc, new object[] { g.ToLowerInvariant().StartsWith("f") ? "Female" : "Male" });
            ApplyLooks(Game1.player, r, cc);
            if (cc.source == CharacterCustomization.Source.NewGame || cc.source == CharacterCustomization.Source.HostNewFarm)
            {
                SetPrivate(cc, "skipIntro", true);
                if (r.Int("cabins") is int cabins) Game1.startingCabins = Math.Clamp(cabins, 0, 7);
                if (r.Str("farm_type") is string ft)
                {
                    int which = Util.Norm(ft) switch { "standard" => 0, "riverland" => 1, "forest" => 2, "hilltop" => 3, "wilderness" => 4, "fourcorners" => 5, "beach" => 6, "meadowlands" => -1, _ => 0 };
                    if (which >= 0) Game1.whichFarm = which;
                }
            }
            if (r.Bool("confirm") == false) return null; // preview: look with sdv_screenshot, then customize again
            m.Invoke(cc, new object[] { "OK" });
            return null;
        }
    }

    public class TitleJob : Job
    {
        /// <summary>Did the AI pick an appearance? Without one, a new farmhand's character screen stays open for sdv_title customize.</summary>
        static bool HasLooks(Req r) => new[] { "hair", "skin", "accessory", "shirt", "pants", "hair_color", "eye_color", "pants_color", "gender" }.Any(k => r.Args[k] != null) || (r.Bool("confirm") ?? false);

        readonly string action;
        double t;
        int phase;
        int joinTries;
        public TitleJob(Req r, string action) : base(r) { this.action = action; }
        public override string Describe() => "title " + action;

        public override bool Tick(double dt)
        {
            t += dt;
            switch (action)
            {
                case "exit":
                    if (phase == 0)
                    {
                        if (!Context.IsWorldReady)
                        {
                            // On the title screen: close whatever sub-screen is open (e.g. a character screen used to try looks).
                            if (TitleMenu.subMenu != null) { TitleMenu.subMenu = null; return Done(new JObject { ["result"] = "closed it; back on the title screen" }); }
                            return Done(new JObject { ["result"] = "already on the title screen" });
                        }
                        Game1.ExitToTitle();
                        phase = 1;
                    }
                    if (Game1.activeClickableMenu is TitleMenu) return Done(new JObject { ["result"] = "title" });
                    return t > 30 && Fail("did not reach the title screen");
                case "customize":
                {
                    var cc = Game1.activeClickableMenu as CharacterCustomization ?? TitleMenu.subMenu as CharacterCustomization;
                    if (cc == null) return t > 2 && Fail("no character creation screen is open");
                    var err = Title.Customize(cc, Req);
                    if (err != null) return Fail(err);
                    if (Req.Bool("confirm") == false) return Done(new JObject { ["result"] = "preview", ["detail"] = "looks set, not confirmed yet: sdv_screenshot to see, customize again to change, confirm=true to finish" });
                    return Done(new JObject { ["result"] = "customized", ["name"] = Req.Str("name") });
                }
                case "load":
                case "host":
                {
                    if (phase == 0)
                    {
                        if (Context.IsWorldReady) return Fail("already in a game; use action=exit first");
                        if (Title.TitleScreen() == null) return t > 10 && Fail("not on the title screen");
                        string save = Req.Str("save");
                        if (string.IsNullOrEmpty(save)) return Fail("which save? (sdv_title status lists them)");
                        if (!Directory.Exists(Path.Combine(Constants.SavesPath, save))) return Fail($"no save folder '{save}'");
                        Game1.multiplayerMode = (byte)(action == "host" ? 2 : 0);
                        SaveGame.Load(save);
                        Game1.exitActiveMenu();
                        phase = 1;
                        return false;
                    }
                    if (Context.IsWorldReady && Game1.activeClickableMenu == null || (Context.IsWorldReady && t > 5))
                        return Done(new JObject { ["result"] = "loaded", ["mode"] = Context.IsMultiplayer ? "host" : "single player", ["state"] = State.Brief() });
                    return t > 120 && Fail("loading took too long");
                }
                case "new":
                {
                    if (phase == 0)
                    {
                        if (Context.IsWorldReady) return Fail("already in a game; use action=exit first");
                        if (Title.TitleScreen() == null) return t > 10 && Fail("not on the title screen");
                        bool host = Req.Bool("host") ?? false;
                        Game1.resetPlayer();
                        TitleMenu.subMenu = new CharacterCustomization(host ? CharacterCustomization.Source.HostNewFarm : CharacterCustomization.Source.NewGame, host);
                        phase = 1; t = 0;
                        return false;
                    }
                    if (phase == 1)
                    {
                        if (t < 0.5) return false;
                        if (!(TitleMenu.subMenu is CharacterCustomization cc)) return Fail("character creation did not open");
                        var err = Title.Customize(cc, Req);
                        if (err != null) return Fail(err);
                        phase = 2; t = 0;
                        return false;
                    }
                    if (Context.IsWorldReady && t > 2) return Done(new JObject { ["result"] = "new farm started", ["state"] = State.Brief() });
                    return t > 180 && Fail("new game did not start");
                }
                case "join":
                    return Join(dt);
            }
            return Fail("?");
        }

        bool Join(double dt)
        {
            if (phase == 0)
            {
                if (Context.IsWorldReady) return Fail("already in a game; use action=exit first");
                if (Title.TitleScreen() == null) return t > 10 && Fail("not on the title screen");
                string addr = Req.Str("address"), invite = Req.Str("invite");
                StardewValley.Network.Client client = null;
                if (!string.IsNullOrEmpty(invite))
                {
                    if (Title.Sdk()?.Networking == null || !Title.Sdk().Networking.SupportsInviteCodes()) return Fail("invite codes need Steam or GOG Galaxy running; use address=<ip> instead");
                    var lobby = Title.Sdk()?.Networking.GetLobbyFromInviteCode(invite);
                    if (lobby == null) return Fail("that invite code didn't resolve to a lobby");
                    client = Title.Sdk()?.Networking.CreateClient(lobby);
                }
                else
                {
                    if (string.IsNullOrEmpty(addr)) addr = "localhost";
                    client = Game1.Multiplayer.InitClient(new LidgrenClient(addr));
                }
                TitleMenu.subMenu = new FarmhandMenu(client);
                phase = 1; t = 0;
                return false;
            }
            if (phase == 1)
            {
                if (!(TitleMenu.subMenu is FarmhandMenu fm)) return Fail("the join screen closed: " + Menus.Summary());
                if (fm.client != null && fm.client.timedOut) return Fail("could not connect: " + (fm.client.connectionMessage ?? "timed out"));
                var slots = fm.MenuSlots.OfType<FarmhandMenu.FarmhandSlot>().ToList();
                if (slots.Count == 0)
                {
                    if (t < 20) return false;
                    // The host sometimes answers with an empty list (busy loading, mid-cutscene, a stale connection):
                    // leaving and joining again fixed it by hand, so do that once before giving up.
                    string why = fm.client?.connectionMessage ?? (fm.gettingFarmhands || fm.approvingFarmhand ? "still waiting for the host's list of cabins" : "the host sent an empty list");
                    if (joinTries++ < 1)
                    {
                        ModEntry.Log("join: no farmhand slots yet (" + why + "), reconnecting");
                        try { fm.client?.disconnect(); } catch { }
                        TitleMenu.subMenu = null;
                        phase = 0; t = 0;
                        return false;
                    }
                    return Fail($"connected twice, but the host offered no farmhand slots ({why}). The host may be in a cutscene, a menu or the end of the day; try again in a minute.");
                }
                string want = Req.Str("farmer");
                FarmhandMenu.FarmhandSlot pick = null;
                if (want != null)
                {
                    var mine = slots.FirstOrDefault(s => s.Farmer.isCustomized.Value && Util.Norm(s.Farmer.Name) == Util.Norm(want));
                    // Never fall back to an empty cabin: that would make a second farmer. The host leaves out farmhands it
                    // still counts as online, so a copy that just quit or crashed is missing for a minute.
                    if (mine == null) return Fail($"{want} isn't free to join right now. If {want} just left or crashed, the host takes a minute to let go: try again in a minute. Free now: "
                        + string.Join(", ", slots.Select(s => s.Farmer.isCustomized.Value ? s.Farmer.Name : "an empty cabin (name=.. makes a new farmhand)").Distinct()));
                    if (mine.BelongsToAnotherPlayer()) return Fail($"{want} belongs to another player's account");
                    pick = mine;
                }
                if (pick == null) pick = slots.FirstOrDefault(s => !s.Farmer.isCustomized.Value);
                if (pick == null) return Fail("no free cabin. Farmhands: " + string.Join(", ", slots.Select(s => s.Farmer.Name)) + ". Join as one of them with farmer=.., or the host builds a cabin at Robin's.");
                pick.Activate();
                phase = 2; t = 0;
                return false;
            }
            if (phase == 2)
            {
                if (!Context.IsWorldReady) return t > 120 && Fail("joined, but the world never loaded");
                if (Game1.activeClickableMenu is CharacterCustomization cc && Req.Str("name") != null && (Req.Bool("confirm") ?? true) && HasLooks(Req))
                {
                    var err = Title.Customize(cc, Req);
                    if (err != null) return Fail(err);
                    phase = 3; t = 0;
                    return false;
                }
                if (t < 2) return false;
                return Done(new JObject { ["result"] = "joined", ["new_farmhand"] = Game1.activeClickableMenu is CharacterCustomization ? "the character screen is open and waits for you: sdv_title customize name=.. with looks (gender, hair 0-..., hair_color #rrggbb, skin, eye_color, shirt, pants, pants_color, accessory). sdv_screenshot shows the result before you confirm." : null, ["state"] = State.Brief() });
            }
            if (t < 2) return false;
            return Done(new JObject { ["result"] = "joined", ["state"] = State.Brief() });
        }
    }
}
