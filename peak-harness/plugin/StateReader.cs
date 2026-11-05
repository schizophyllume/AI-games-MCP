using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ClaubePeak
{
    public static class StateReader
    {
        private static readonly string[] StatusNames = Enum.GetNames(typeof(CharacterAfflictions.STATUSTYPE));

        // The scout I play: my own when it exists (host side), else the local one.
        public static Character Me() => ClaubeNpc.IsMine ? ClaubeNpc.Char : Character.localCharacter;

        public static float Yaw(Character ch)
        {
            var f = ch.data.lookDirection_Flat;
            float yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            return yaw < 0 ? yaw + 360f : yaw;
        }

        private static float Pitch(Character ch) =>
            Mathf.Asin(Mathf.Clamp(ch.data.lookDirection.y, -1f, 1f)) * Mathf.Rad2Deg;

        private static JArray V(Vector3 v) => new JArray(R(v.x), R(v.y), R(v.z));
        private static double R(float f, int digits = 1) => Math.Round(f, digits);

        private static string ItemName(Item item)
        {
            if (item == null) return null;
            try { return item.GetItemName(); } catch { return item.name; }
        }

        private static string SlotName(ItemSlot slot)
        {
            if (slot == null || slot.IsEmpty()) return null;
            try { return slot.prefab.GetItemName(slot.data); } catch { return slot.GetPrefabName(); }
        }

        // Small enough to return after every action.
        public static JObject Brief(Character ch)
        {
            if (ch == null) return new JObject { ["in_game"] = false };
            float max = ch.GetMaxStamina();
            return new JObject
            {
                ["pos"] = V(ch.Center),
                ["yaw"] = R(Yaw(ch), 0),
                ["pitch"] = R(Pitch(ch), 0),
                ["grounded"] = ch.data.isGrounded,
                ["climbing"] = ch.data.isClimbing,
                ["rope"] = ch.data.isRopeClimbing,
                ["vine"] = ch.data.isVineClimbing,
                ["stamina"] = R(ch.GetTotalStamina(), 2),
                ["max_stamina"] = R(max, 2),
                ["out_of_stamina"] = ch.OutOfStamina(),
                ["passed_out"] = ch.data.passedOut,
                ["dead"] = ch.data.dead,
                ["holding"] = ItemName(ch.data.currentItem),
            };
        }

        public static JObject State()
        {
            var ch = Me();
            var j = new JObject
            {
                ["scene"] = SceneManager.GetActiveScene().name,
                ["in_game"] = ch != null,
                ["ai_control"] = Plugin.Ai.Enabled,
                ["chat_open"] = Plugin.Chat.IsOpen,
            };
            if (ch == null) return j;

            var me = Brief(ch);
            me["name"] = ch == ClaubeNpc.Char ? ClaubeNpc.Name : Chat.LocalName();
            me["own_scout"] = ch == ClaubeNpc.Char;
            me["extra_stamina"] = R(ch.data.extraStamina, 2);
            me["carried"] = ch.data.isCarried;
            me["carrying"] = ch.data.carriedPlayer != null ? ch.data.carriedPlayer.characterName : null;
            var aff = new JObject();
            var statuses = ch.refs.afflictions.currentStatuses;
            for (int i = 0; i < statuses.Length && i < StatusNames.Length; i++)
                if (statuses[i] > 0.005f) aff[StatusNames[i]] = R(statuses[i], 2);
            me["afflictions"] = aff;
            var held = ch.data.currentItem;
            if (held != null)
            {
                bool can;
                try { can = held.CanUsePrimary(); } catch { can = false; }
                me["held_item"] = new JObject
                {
                    ["using"] = held.isUsingPrimary,
                    ["progress"] = R(held.castProgress, 2),
                    ["can_use"] = can,
                    ["use_time"] = R(held.usingTimePrimary, 1),
                    ["holder_is_me"] = held.holderCharacter == ch,
                };
            }
            if (ch.player != null)
            {
                me["slots"] = new JArray(ch.player.itemSlots.Select(s => (JToken)SlotName(s)));
                me["backpack"] = ch.player.backpackSlot != null && !ch.player.backpackSlot.IsEmpty();
            }
            j["me"] = me;

            var players = new JArray();
            var creatures = new JArray();
            foreach (var c in Character.AllCharacters)
            {
                if (c == null || c == ch) continue;
                float dist = Vector3.Distance(c.Center, ch.Center);
                if (c.isBot || c.isZombie)
                {
                    if (dist < 80f)
                        creatures.Add(new JObject { ["name"] = c.name, ["pos"] = V(c.Center), ["dist"] = R(dist) });
                    continue;
                }
                players.Add(new JObject
                {
                    ["name"] = c.characterName,
                    ["pos"] = V(c.Center),
                    ["dist"] = R(dist),
                    ["climbing"] = c.data.isClimbing,
                    ["passed_out"] = c.data.passedOut,
                    ["dead"] = c.data.dead,
                    ["holding"] = ItemName(c.data.currentItem),
                });
            }
            j["players"] = players;
            if (creatures.Count > 0) j["creatures"] = creatures;

            if (MapHandler.ExistsAndInitialized)
            {
                var map = new JObject { ["segment"] = MapHandler.CurrentSegmentNumber.ToString() };
                try
                {
                    var fire = MapHandler.CurrentCampfire;
                    if (fire != null)
                    {
                        map["campfire"] = V(fire.transform.position);
                        map["campfire_dist"] = R(Vector3.Distance(fire.transform.position, ch.Center));
                    }
                }
                catch { }
                j["map"] = map;
            }

            var inter = Interaction.instance;
            if (inter != null && inter.bestInteractable != null)
            {
                j["looking_at"] = new JObject
                {
                    ["name"] = SafeName(inter.bestInteractable),
                    ["prompt"] = SafeText(inter.bestInteractable),
                };
            }
            j["nearby"] = Nearby(ch, 12f);
            var hz = new JArray();
            foreach (var h in Hazards(ch).OrderBy(h => Vector3.Distance(h.Pos, ch.Center)).Take(12))
                hz.Add(new JObject { ["name"] = h.Name, ["effect"] = h.Effect, ["pos"] = V(h.Pos), ["dist"] = R(Vector3.Distance(h.Pos, ch.Center)) });
            if (hz.Count > 0) j["hazards"] = hz;
            var auto = Plugin.Ai.Autopilot();
            if (auto != null) j["autopilot"] = auto;
            if (ClaubeNpc.LastReach != null) j["last_reach_check"] = ClaubeNpc.LastReach;
            return j;
        }

        // What the stream overlay shows next to the video.
        public static JObject OverlayStatus()
        {
            var ch = Me();
            var j = new JObject { ["in_game"] = ch != null, ["ai_control"] = Plugin.Ai.Enabled, ["own_scout"] = ClaubeNpc.IsMine, ["persona"] = ClaubeNpc.Name };
            if (ch == null) return j;
            j["stamina"] = R(ch.data.currentStamina, 2);
            j["max_stamina"] = R(ch.GetMaxStamina(), 2);
            j["extra_stamina"] = R(ch.data.extraStamina, 2);
            var aff = new JObject();
            var statuses = ch.refs.afflictions.currentStatuses;
            for (int i = 0; i < statuses.Length && i < StatusNames.Length; i++)
                if (statuses[i] > 0.01f) aff[StatusNames[i]] = R(statuses[i], 2);
            j["afflictions"] = aff;
            j["climbing"] = ch.data.isClimbing;
            j["dead"] = ch.data.dead;
            j["passed_out"] = ch.data.passedOut;
            j["height"] = R(ch.Center.y, 0);
            if (MapHandler.ExistsAndInitialized)
            {
                j["segment"] = MapHandler.CurrentSegmentNumber.ToString();
                try
                {
                    var fire = MapHandler.CurrentCampfire;
                    if (fire != null) j["campfire_dist"] = R(Vector3.Distance(fire.transform.position, ch.Center), 0);
                }
                catch { }
            }
            var auto = Plugin.Ai.Autopilot();
            if (auto != null) j["autopilot"] = auto;
            return j;
        }

        private static string SafeName(IInteractible i) { try { return i.GetName(); } catch { return null; } }
        private static string SafeText(IInteractible i) { try { return i.GetInteractionText(); } catch { return null; } }

        private static readonly Collider[] overlap = new Collider[256];

        private static JArray Nearby(Character ch, float radius)
        {
            int n = Physics.OverlapSphereNonAlloc(ch.Center, radius, overlap, ~0, QueryTriggerInteraction.Collide);
            var seen = new HashSet<MonoBehaviour>();
            var found = new List<(float dist, JObject o)>();
            for (int i = 0; i < n; i++)
            {
                var col = overlap[i];
                if (col == null) continue;
                if (!(col.GetComponentInParent<IInteractible>() is MonoBehaviour mb) || !seen.Add(mb)) continue;
                if (mb.GetComponentInParent<Character>() != null) continue;
                if (mb is Item item && item.itemState != ItemState.Ground) continue;
                float dist = Vector3.Distance(mb.transform.position, ch.Center);
                found.Add((dist, new JObject
                {
                    ["name"] = SafeName((IInteractible)mb) ?? mb.name,
                    ["pos"] = V(mb.transform.position),
                    ["dist"] = R(dist),
                }));
            }
            return new JArray(found.OrderBy(f => f.dist).Take(15).Select(f => f.o));
        }

        public struct Hazard { public Vector3 Pos; public string Name, Effect; }

        private static readonly List<Hazard> hazards = new List<Hazard>();
        private static float hazardsAt = -1f;
        private static StatusEmitter[] emitters = new StatusEmitter[0];
        private static float emittersAt = -10f;

        // Things that hurt on touch (urchins, thorns...) are CollisionModifiers; poison clouds and
        // similar volumes are StatusTriggers. Neither shows up in ray scans, so list them explicitly.
        public static List<Hazard> Hazards(Character ch, float radius = 15f)
        {
            if (Time.time - hazardsAt < 0.25f) return hazards;
            hazardsAt = Time.time;
            if (Time.time - emittersAt > 5f)
            {
                emittersAt = Time.time;
                emitters = UnityEngine.Object.FindObjectsByType<StatusEmitter>(FindObjectsSortMode.None);
            }
            hazards.Clear();
            int n = Physics.OverlapSphereNonAlloc(ch.Center, radius, overlap, ~0, QueryTriggerInteraction.Collide);
            var seen = new HashSet<MonoBehaviour>();
            for (int i = 0; i < n; i++)
            {
                var col = overlap[i];
                if (col == null || col.GetComponentInParent<Character>() != null) continue;
                var mod = col.GetComponentInParent<CollisionModifier>();
                if (mod != null && mod.applyEffects && mod.damage > 0f && seen.Add(mod))
                {
                    hazards.Add(new Hazard { Pos = col.bounds.center, Name = mod.name, Effect = mod.statusType.ToString() });
                    continue;
                }
                var trig = col.GetComponentInParent<StatusTrigger>();
                if (trig != null && trig.addStatus && seen.Add(trig))
                {
                    hazards.Add(new Hazard { Pos = col.bounds.center, Name = trig.name, Effect = trig.statusType.ToString() });
                    continue;
                }
                var jelly = col.GetComponentInParent<SlipperyJellyfish>();
                if (jelly != null && seen.Add(jelly))
                    hazards.Add(new Hazard { Pos = col.bounds.center, Name = "jellyfish", Effect = "Slip" });
            }
            // Emitters (fire heat, spore clouds) work by distance and have no collider to overlap.
            foreach (var e in emitters)
            {
                if (e == null || e.amount <= 0f || !e.isActiveAndEnabled) continue;
                if (Vector3.Distance(e.transform.position, ch.Center) > radius + e.radius) continue;
                hazards.Add(new Hazard { Pos = e.transform.position, Name = e.name, Effect = e.statusType.ToString() });
            }
            return hazards;
        }

        private static readonly float[] ScanPitches = { 60f, 35f, 15f, 0f, -15f, -35f, -60f };
        private static readonly float[] ScanYaws = { -90f, -60f, -35f, -15f, 0f, 15f, 35f, 60f, 90f };

        // A coarse depth grid around where we're facing. Each cell is "distance m / surface slope deg"
        // (slope 0 = flat floor, 90 = sheer wall, >90 = overhang); "-" means nothing within range.
        public static JObject Scan()
        {
            var ch = Me();
            if (ch == null) return new JObject { ["in_game"] = false };
            var origin = ch.Head;
            float yaw0 = Yaw(ch);
            const float range = 60f;
            var mask = HelperFunctions.AllPhysicalExceptCharacter;

            var rows = new JObject();
            foreach (var p in ScanPitches)
            {
                var cells = new JArray();
                foreach (var y in ScanYaws)
                {
                    var dir = Quaternion.Euler(-p, yaw0 + y, 0f) * Vector3.forward;
                    if (Physics.Raycast(origin, dir, out var hit, range, mask, QueryTriggerInteraction.Ignore))
                        cells.Add($"{hit.distance:0.0}/{Vector3.Angle(hit.normal, Vector3.up):0}");
                    else
                        cells.Add("-");
                }
                rows[$"pitch {p:+0;-0;0}"] = cells;
            }

            var j = new JObject
            {
                ["yaw"] = R(yaw0, 0),
                ["columns_yaw_offset"] = new JArray(ScanYaws),
                ["rows"] = rows,
                ["cell"] = "distance_m/slope_deg (0 floor, 90 wall, >90 overhang), '-' = nothing within 60m",
            };
            if (Physics.Raycast(ch.Center, Vector3.down, out var below, 500f, mask, QueryTriggerInteraction.Ignore))
                j["height_above_ground"] = R(below.distance);
            else
                j["height_above_ground"] = ">500";
            // What the wall straight ahead would take: height to a standable top, overhangs, stamina.
            if (!ch.data.isClimbing)
            {
                var wall = PathPlanner.WallProbe(ch.Center + Vector3.down * 0.9f, ch.data.lookDirection_Flat, PathPlanner.ClimbCapacity(ch.GetMaxStamina()));
                j["wall_ahead"] = wall.Found ? AiControl.WallJson(wall) : (JToken)"none within 2 m";
            }
            return j;
        }

        public static IEnumerator Screenshot(Req r, int width)
        {
            yield return new WaitForEndOfFrame();
            Texture2D full = null, small = null;
            RenderTexture rt = null;
            try
            {
                full = ScreenCapture.CaptureScreenshotAsTexture();
                width = Mathf.Clamp(width, 160, full.width);
                int height = Mathf.RoundToInt(width * (float)full.height / full.width);
                rt = RenderTexture.GetTemporary(width, height, 0);
                Graphics.Blit(full, rt);
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                small = new Texture2D(width, height, TextureFormat.RGB24, false);
                small.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                small.Apply();
                RenderTexture.active = prev;
                var jpg = small.EncodeToJPG(75);
                r.Reply(new JObject { ["jpeg_b64"] = Convert.ToBase64String(jpg), ["width"] = width, ["height"] = height });
            }
            catch (Exception e)
            {
                r.Fail("screenshot failed: " + e.Message);
            }
            finally
            {
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (full != null) UnityEngine.Object.Destroy(full);
                if (small != null) UnityEngine.Object.Destroy(small);
            }
        }
    }
}
