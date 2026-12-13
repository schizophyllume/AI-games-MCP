using System.Linq;
using Newtonsoft.Json.Linq;

namespace SdvHarness
{
    /// <summary>Short "what I'm doing" lines for the stream overlay, written from jobs as they start and finish.</summary>
    public static class StreamLines
    {
        public static void Started(Job j)
        {
            switch (j)
            {
                case GotoJob g: Overlay.Post("action", "heading to " + g.Label); break;
                case FishJob: Overlay.Post("action", "going fishing 🎣"); break;
                case SleepJob: Overlay.Post("action", "off to bed 💤"); break;
            }
        }

        public static void Finished(Job j)
        {
            var r = j.Result;
            if (r == null) return;
            string res = (string)r["result"];
            switch (j)
            {
                case GotoJob g:
                    if (res == "arrived") Overlay.Post("action", "arrived: " + g.Label);
                    else if (res != "cancelled") Overlay.Post("action", $"couldn't get to {g.Label} ({res})");
                    break;
                case WorkJob:
                    if ((int?)r["succeeded"] > 0) Overlay.Post("action", $"{Verb((string)r["task"])} {r["succeeded"]} {((int)r["succeeded"] == 1 ? "tile" : "tiles")}");
                    break;
                case FightJob:
                    if ((int?)r["kills"] > 0) Overlay.Post("action", $"defeated {r["kills"]} monster(s) ⚔");
                    break;
                case FishJob:
                    foreach (var c in (r["casts"] as JArray) ?? new JArray())
                        if (c["got"] is JArray got && got.Count > 0) Overlay.Post("action", "caught " + string.Join(", ", got) + " 🐟");
                        else if ((string)c["result"] == "got away") Overlay.Post("action", "one got away…");
                    break;
                case EatJob:
                    if (res == "ate") Overlay.Post("action", $"ate {r["item"]} (+{r["energy_gained"]} energy)");
                    break;
                case ShipJob:
                    if (res == "shipped") Overlay.Post("action", "shipped " + string.Join(", ", ((JArray)r["items"]).Select(i => $"{i["count"]} {i["item"]}")));
                    break;
                case MenuJob:
                    if (res == "bought") Overlay.Post("action", $"bought {r["count"]} {r["item"]} for {r["spent"]}g");
                    else if (res == "sold") Overlay.Post("action", $"sold {r["item"]} for {r["earned"]}g");
                    break;
            }
        }

        static string Verb(string task) => task switch
        {
            "water" => "watered", "harvest" => "harvested", "forage" => "foraged", "clear" => "cleared", "mine" => "mined",
            "chop" => "chopped", "till" => "tilled", "plant" => "planted", "fertilize" => "fertilized", "collect" => "collected from",
            _ => task,
        };
    }
}
