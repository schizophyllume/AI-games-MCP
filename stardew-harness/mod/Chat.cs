using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using StardewValley;
using StardewValley.Menus;

namespace SdvHarness
{
    /// <summary>The game's own chat: everything said reaches the AI as events; the AI talks through the same chat players use.</summary>
    public static class Chat
    {
        static readonly List<JObject> log = new List<JObject>();
        public static int Count;

        public static void Patch(Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(ChatBox), nameof(ChatBox.receiveChatMessage)),
                postfix: new HarmonyMethod(typeof(Chat), nameof(AfterReceive)));
        }

        static void AfterReceive(long sourceFarmer, int chatKind, string message)
        {
            try
            {
                string from = null;
                bool mine = Game1.player != null && sourceFarmer == Game1.player.UniqueMultiplayerID;
                if (mine) from = Game1.player.Name;
                else if (Game1.otherFarmers.TryGetValue(sourceFarmer, out var f)) from = f.Name;
                string kind = chatKind switch { 0 => "chat", 3 => "private", 2 => "notice", _ => "error" };
                var o = new JObject { ["event"] = "chat", ["from"] = from ?? (kind == "notice" ? "game" : "?"), ["text"] = message, ["kind"] = kind, ["time"] = Util.Time(Game1.timeOfDay) };
                if (mine) o["me"] = true;
                log.Add(o);
                if (kind == "chat" || kind == "private") Overlay.Post(mine ? "say" : "chat", message, from);
                if (log.Count > 200) log.RemoveAt(0);
                if (!mine)
                {
                    Count++;
                    ModEntry.Instance?.Emit(o);
                }
            }
            catch (Exception e) { ModEntry.Log("chat hook: " + e.Message); }
        }

        public static JArray Recent(int n) => new JArray(log.Skip(Math.Max(0, log.Count - n)).Select(o => new JObject { ["from"] = o["from"], ["text"] = o["text"], ["kind"] = o["kind"] }));

        public static string Say(string text, string to)
        {
            if (string.IsNullOrWhiteSpace(text)) return "nothing to say";
            if (Game1.chatBox == null) return "chat isn't available right now";
            text = text.Replace("\n", " ").Trim();
            if (text.Length > 200) text = text.Substring(0, 200);
            var lang = LocalizedContentManager.CurrentLanguageCode;
            if (to != null)
            {
                var f = Util.FindFarmer(to);
                if (f == null || f == Game1.player) return $"no other player called {to}";
                Game1.Multiplayer.sendChatMessage(lang, text, f.UniqueMultiplayerID);
                Game1.chatBox.receiveChatMessage(Game1.player.UniqueMultiplayerID, 3, lang, text);
                return null;
            }
            Game1.Multiplayer.sendChatMessage(lang, text, Multiplayer.AllPlayers);
            Game1.chatBox.receiveChatMessage(Game1.player.UniqueMultiplayerID, 0, lang, text);
            return null;
        }
    }
}
