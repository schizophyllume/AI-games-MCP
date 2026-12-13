using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using StardewModdingAPI;
using StardewValley;

namespace SdvHarness
{
    /// <summary>
    /// A shared wallet changes under you when friends buy things. Anything that isn't one of my own buys or sells
    /// (those add to Own) is reported as an event, so I can see the money going before I spend it too.
    /// </summary>
    public static class MoneyWatch
    {
        public static int Own;
        static int last = -1, lastDay = -1;

        public static void Tick()
        {
            if (!Context.IsWorldReady) { last = -1; Own = 0; return; }
            int money = Game1.player.Money, day = Game1.Date.TotalDays;
            // Overnight shipping pay arrives with the new day, and the shipping summary already reports it.
            if (last >= 0 && day == lastDay && money != last && Context.IsMultiplayer && !Game1.player.team.useSeparateWallets.Value)
            {
                int other = money - last - Own;
                if (other != 0)
                    ModEntry.Instance.Emit(new JObject
                    {
                        ["event"] = "money",
                        ["change"] = other,
                        ["now"] = money,
                        ["note"] = $"the shared wallet {(other < 0 ? "went down" : "went up")} by {Math.Abs(other)}g, not from a buy or sell of yours (a friend {(other < 0 ? "spending" : "selling")}, or a reward or building)",
                    });
            }
            Own = 0; last = money; lastDay = day;
        }
    }

    public static class State
    {
        public static string Date()
        {
            return $"{Game1.shortDayNameFromDayOfSeason(Game1.dayOfMonth)} {Game1.currentSeason} {Game1.dayOfMonth}, year {Game1.year}";
        }

        static string Weather()
        {
            var loc = Game1.player?.currentLocation;
            if (loc == null) return null;
            if (loc.IsGreenRainingHere()) return "green rain";
            if (loc.IsLightningHere()) return "storm";
            if (loc.IsRainingHere()) return "rain";
            if (loc.IsSnowingHere()) return "snow";
            if (loc.IsDebrisWeatherHere()) return "windy";
            return "sunny";
        }

        /// <summary>One line of everything that changes all the time; added to every action result.</summary>
        public static JObject Brief()
        {
            if (!Context.IsWorldReady) return new JObject { ["screen"] = Screen() };
            var me = Game1.player;
            var o = new JObject
            {
                ["time"] = Util.Time(Game1.timeOfDay),
                ["location"] = Util.LocLabel(me.currentLocation),
                ["tile"] = Util.P(me.TilePoint),
                ["facing"] = Util.Dir(me.FacingDirection),
                ["energy"] = $"{(int)me.Stamina}/{me.MaxStamina}",
                ["health"] = $"{me.health}/{me.maxHealth}",
                ["money"] = me.Money,
                ["holding"] = me.CurrentItem?.DisplayName,
            };
            if (Game1.activeClickableMenu != null || Game1.dialogueUp || Game1.eventUp) o["menu"] = Menus.Summary();
            if (me.CurrentTool is StardewValley.Tools.FishingRod rod && me.UsingTool) o["fishing"] = RodState(rod);
            return o;
        }

        public static string RodState(StardewValley.Tools.FishingRod rod)
        {
            if (rod.isTimingCast) return $"charging cast ({rod.castingPower:0.00})";
            if (rod.isCasting || rod.castedButBobberStillInAir) return "casting";
            if (rod.isReeling) return "reeling a fish in";
            if (rod.fishCaught) return "holding up a catch";
            if (rod.isNibbling) return "a fish is nibbling: hook it now";
            if (rod.isFishing) return $"line in the water, waiting for a bite ({rod.fishingBiteAccumulator / 1000:0}s of ~{rod.timeUntilFishingBite / 1000:0}s)";
            return "rod out";
        }

        public static string Screen()
        {
            if (Game1.gameMode == Game1.titleScreenGameMode) return "title";
            if (Game1.gameMode == Game1.loadingMode || !Context.IsWorldReady) return "loading";
            return "game";
        }

        /// <summary>What the stream overlay's status strip shows.</summary>
        public static JObject Stream()
        {
            var o = new JObject { ["persona"] = ModEntry.Instance.Persona, ["in_game"] = Context.IsWorldReady };
            if (!Context.IsWorldReady) return o;
            var me = Game1.player;
            o["date"] = Date();
            o["time"] = Util.Time(Game1.timeOfDay);
            o["weather"] = Weather();
            o["money"] = me.Money;
            o["energy"] = (int)me.Stamina; o["max_energy"] = me.MaxStamina;
            o["health"] = me.health; o["max_health"] = me.maxHealth;
            var here = me.currentLocation;
            o["location"] = here is StardewValley.Locations.FarmHouse ? (here is StardewValley.Locations.Cabin c && c.owner != null ? c.owner.Name + "'s cabin" : "the farmhouse")
                : Util.LocDisplay(here) ?? Util.LocLabel(here);
            o["holding"] = me.CurrentItem?.DisplayName;
            o["doing"] = ModEntry.Instance.CurrentJob;
            o["players"] = new JArray(Game1.getOnlineFarmers().Where(f => f != me).Select(f => f.Name));
            return o;
        }

        static string Forecast(GameLocation loc)
        {
            string w;
            try { w = Game1.netWorldState.Value.GetWeatherForLocation(loc.GetLocationContextId()).WeatherForTomorrow; }
            catch { w = Game1.weatherForTomorrow; }
            return w switch { "Sun" => "sunny", "Rain" => "rain", "Storm" => "storm", "Snow" => "snow", "Wind" => "windy", "GreenRain" => "green rain", "Festival" => "festival day", _ => w };
        }

        public static JObject Full()
        {
            if (!Context.IsWorldReady)
                return new JObject { ["screen"] = Screen(), ["menu"] = Menus.Summary(), ["hint"] = "use sdv_title to host/load a farm or join one" };
            var me = Game1.player;
            var loc = me.currentLocation;
            var o = new JObject
            {
                ["date"] = Date(),
                ["time"] = Util.Time(Game1.timeOfDay),
                ["weather"] = Weather(),
                ["weather_tomorrow"] = Forecast(loc),
                ["luck"] = me.DailyLuck > 0.04 ? "very good" : me.DailyLuck > 0 ? "good" : me.DailyLuck > -0.04 ? "bad" : "very bad",
                ["me"] = new JObject
                {
                    ["name"] = me.Name,
                    ["farm"] = me.farmName.Value,
                    ["location"] = Util.LocLabel(loc),

                    ["tile"] = Util.P(me.TilePoint),
                    ["facing"] = Util.Dir(me.FacingDirection),
                    ["energy"] = $"{(int)me.Stamina}/{me.MaxStamina}",
                    ["health"] = $"{me.health}/{me.maxHealth}",
                    ["money"] = me.Money,
                    ["holding"] = Util.Item(me.CurrentItem),
                    ["home"] = Util.LocLabel(Utility.getHomeOfFarmer(me)),
                    ["skills"] = new JObject { ["farming"] = me.FarmingLevel, ["fishing"] = me.FishingLevel, ["foraging"] = me.ForagingLevel, ["mining"] = me.MiningLevel, ["combat"] = me.CombatLevel },
                },
                ["inventory"] = Util.Inventory(me),
                ["inventory_size"] = me.MaxItems,
                ["crafting"] = Crafting.Summary(me),
            };
            var mp = new JObject { ["mode"] = !Context.IsMultiplayer ? "single player" : Context.IsMainPlayer ? "host" : "farmhand" };
            if (Context.IsMultiplayer)
            {
                var players = new JArray();
                foreach (var f in Game1.getOnlineFarmers().Where(f => f != me))
                    players.Add(new JObject { ["name"] = f.Name, ["location"] = Util.LocLabel(f.currentLocation), ["tile"] = Util.P(f.TilePoint) });
                mp["others_online"] = players;
                if (Context.IsMainPlayer && Game1.server != null)
                {
                    try { var code = Game1.server.getInviteCode(); if (!string.IsNullOrEmpty(code)) mp["invite_code"] = code; } catch { }
                }
            }
            o["multiplayer"] = mp;
            var quests = new JArray();
            foreach (var q in me.questLog)
            {
                try { quests.Add(new JObject { ["title"] = q.GetName(), ["objective"] = q.currentObjective, ["days_left"] = q.GetDaysLeft() > 0 ? q.GetDaysLeft() : null }); } catch { }
            }
            if (quests.Count > 0) o["quests"] = quests;
            o["mail"] = me.mailbox.Count > 0 ? $"{me.mailbox.Count} unread letter(s) in the mailbox" : "none";
            if (Game1.activeClickableMenu != null || Game1.dialogueUp || Game1.eventUp) o["menu"] = Menus.Describe();
            var job = ModEntry.Instance;
            o["chat_recent"] = Chat.Recent(6);
            return o;
        }
    }
}
