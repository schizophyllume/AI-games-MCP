using System;
using System.Linq;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zorro.Core;

namespace ClaubePeak
{
    // Claube's own scout. The host instantiates a normal "Character" (and its own "Player" for
    // inventory) tagged with instantiation data; every modded client sees the tag before the
    // character wakes up and marks it a bot, so it never takes over localCharacter or a
    // PlayerHandler slot. The host owns it, so movement, climbing and afflictions simulate there,
    // and AiControl drives its CharacterInput the way the game's own bots do.
    // Everyone in the lobby needs the mod: an unmodded client would see a second "host" character.
    public static class ClaubeNpc
    {
        public const string CharMarker = "claube-npc", PlayerMarker = "claube-player";
        public static string Name = "Marigold";   // stream persona, from the Chat.AiName config

        public static Character Char;
        public static Player Player;
        public static bool Wanted;
        internal static Newtonsoft.Json.Linq.JObject LastReach;
        internal static float LastPullAt = -10f;
        internal static Vector3 LastHelperPos;   // host: keep Claube around, respawning in each new level
        private static float nextAutoSpawn;

        public static bool Exists => Char != null;
        public static bool IsMine => Char != null && Char.photonView.IsMine;

        public static bool Marked(PhotonView v, string marker) =>
            v != null && v.InstantiationData is object[] d && d.Length > 0 && d[0] as string == marker;

        public static string Spawn()
        {
            if (!PhotonNetwork.InRoom) throw new InvalidOperationException("not in a lobby");
            if (!PhotonNetwork.IsMasterClient) throw new InvalidOperationException("only the host can spawn " + Name);
            var me = Character.localCharacter;
            if (me == null) throw new InvalidOperationException("no local character yet");
            Wanted = true;
            if (Exists) return "already here";

            // A free spot beside the host: try right, left, behind, in front, further out; the spot
            // must be reachable from the host (no wall between) and have room to stand. The first
            // build just used "2 m to the right", which once landed inside the airport elevator.
            var fwd = me.data.lookDirection_Flat.normalized;
            var right = Vector3.Cross(Vector3.up, fwd);
            var mask = HelperFunctions.AllPhysicalExceptCharacter;
            var pos = me.Center + Vector3.up * 0.5f;
            foreach (var off in new[] { right * 2f, -right * 2f, -fwd * 2f, fwd * 2f, right * 3.5f, -right * 3.5f, -fwd * 3.5f, Vector3.zero })
            {
                var probe = me.Center + off + Vector3.up * 0.5f;
                if (off != Vector3.zero && Physics.Linecast(me.Center + Vector3.up * 0.5f, probe, mask, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Raycast(probe, Vector3.down, out var ground, 4f, mask, QueryTriggerInteraction.Ignore)) continue;
                var feet = ground.point;
                if (Physics.CheckCapsule(feet + Vector3.up * 0.6f, feet + Vector3.up * 1.7f, 0.35f, mask, QueryTriggerInteraction.Ignore)) continue;
                pos = feet + Vector3.up * 0.3f;
                break;
            }
            var rot = Quaternion.LookRotation(me.data.lookDirection_Flat.normalized);
            // Player first, so the character finds its inventory as soon as it wakes up.
            if (Player == null) PhotonNetwork.Instantiate("Player", Vector3.zero, Quaternion.identity, 0, new object[] { PlayerMarker });
            PhotonNetwork.Instantiate("Character", pos, rot, 0, new object[] { CharMarker });
            Overlay.Post("action", Name + " hopped into the world 🌼");
            return "spawned";
        }

        public static string Despawn()
        {
            Wanted = false;
            if (!Exists && Player == null) return "not here";
            if (Char != null && Char.photonView.IsMine) PhotonNetwork.Destroy(Char.photonView);
            if (Player != null && Player.photonView.IsMine) PhotonNetwork.Destroy(Player.photonView);
            return "despawned";
        }

        // Level changes destroy every scene object, Claube included; bring Claube back in the new one.
        public static void Update()
        {
            if (!Wanted || Exists || Time.unscaledTime < nextAutoSpawn) return;
            nextAutoSpawn = Time.unscaledTime + 3f;
            if (!PhotonNetwork.InRoom || !PhotonNetwork.IsMasterClient || Character.localCharacter == null) return;
            if (Character.localCharacter.data.dead) return;
            try { Spawn(); } catch (Exception e) { Plugin.Log.LogWarning("auto spawn: " + e.Message); }
        }

        // The game's name tags are fixed per-player UI slots; draw our own over Claube's head.
        private static GUIStyle tagStyle, shadowStyle, bubbleStyle;
        private static string lastLine;
        private static float lastLineUntil;

        public static void ShowLine(string text)
        {
            lastLine = Chat.NoEmoji(text);
            lastLineUntil = Time.unscaledTime + Mathf.Clamp(2f + text.Length * 0.06f, 3f, 9f);
        }

        public static void OnGUI()
        {
            if (Char == null || MainCamera.instance == null || Char.data.dead) return;
            var cam = MainCamera.instance.cam;
            var world = Char.Head + Vector3.up * 0.55f;
            var sp = cam.WorldToScreenPoint(world);
            float dist = Vector3.Distance(cam.transform.position, world);
            if (sp.z < 0.3f || dist > 80f) return;
            if (Physics.Linecast(cam.transform.position, world, HelperFunctions.terrainMapMask, QueryTriggerInteraction.Ignore)) return;

            float ui = Chat.UiScale * Mathf.Clamp(8f / Mathf.Max(dist, 1f), 0.55f, 1f);
            if (tagStyle == null)
            {
                tagStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, richText = false };
                tagStyle.normal.textColor = new Color(1f, 0.6f, 0.15f);
                shadowStyle = new GUIStyle(tagStyle);
                shadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.75f);
                bubbleStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, wordWrap = true, fontStyle = FontStyle.Bold };
                bubbleStyle.normal.textColor = new Color(0.17f, 0.08f, 0.02f);
                var bg = new Texture2D(1, 1);
                bg.SetPixel(0, 0, new Color(1f, 0.62f, 0.25f, 0.92f));
                bg.Apply();
                bubbleStyle.normal.background = bg;
            }
            tagStyle.fontSize = shadowStyle.fontSize = Mathf.RoundToInt(17 * ui);
            float x = sp.x, y = Screen.height - sp.y;
            var r = new Rect(x - 150 * ui, y - 14 * ui, 300 * ui, 28 * ui);
            GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), Name, shadowStyle);
            GUI.Label(r, Name, tagStyle);

            if (lastLine != null && Time.unscaledTime < lastLineUntil)
            {
                bubbleStyle.fontSize = Mathf.RoundToInt(15 * ui);
                float w = 320 * ui;
                float h = bubbleStyle.CalcHeight(new GUIContent(lastLine), w) + 10 * ui;
                GUI.Box(new Rect(x - w / 2, r.y - h - 6 * ui, w, h), lastLine, bubbleStyle);
            }
        }

        // ---- look ----

        public static int SkinOverride = -1, HatOverride = -1, AccessoryOverride = -1, OutfitOverride = -1, EyesOverride = -1, MouthOverride = -1;

        // skizy's design: orange skin, round glasses, almond eyes, cat mouth; hat and outfit are
        // Claube's pick (something flowery). Options are matched by asset name at runtime (the
        // same on every client); config indices override. "cosmetics" lists every option.
        public static PersistentPlayerData Look(PersistentPlayerData basedOn)
        {
            var c = Singleton<Customization>.Instance;
            var data = new PersistentPlayerData();
            var d = data.customizationData;
            if (basedOn != null)
            {
                d.currentSash = basedOn.customizationData.currentSash;
                d.currentMedal = basedOn.customizationData.currentMedal;
            }
            d.currentSkin = SkinOverride >= 0 ? SkinOverride : ClosestSkin(c, new Color(1f, 0.55f, 0.12f));
            d.currentAccessory = AccessoryOverride >= 0 ? AccessoryOverride : Find(c.accessories, 0, "round glass", "roundglass", "glasses");
            d.currentEyes = EyesOverride >= 0 ? EyesOverride : Find(c.eyes, 0, "almond");
            d.currentMouth = MouthOverride >= 0 ? MouthOverride : Find(c.mouths, 0, "cat");
            d.currentHat = HatOverride >= 0 ? HatOverride : Find(c.hats, 0, "midsummer", "flower", "daisy", "fairy", "sprout");
            d.currentOutfit = OutfitOverride >= 0 ? OutfitOverride : Find(c.fits, 0, "tropical", "flower");
            if (!logged)
            {
                logged = true;
                string N(CustomizationOption[] o, int i) => i >= 0 && i < o.Length && o[i] != null ? o[i].name : "?";
                Plugin.Log.LogInfo($"{Name} look: skin {N(c.skins, d.currentSkin)}, accessory {N(c.accessories, d.currentAccessory)}, eyes {N(c.eyes, d.currentEyes)}, " +
                                   $"mouth {N(c.mouths, d.currentMouth)}, hat {N(c.hats, d.currentHat)}, outfit {N(c.fits, d.currentOutfit)}");
            }
            return data;
        }

        private static bool logged;

        // First pattern that matches wins; a pattern's words must all appear in the name (spaces split words).
        private static int Find(CustomizationOption[] options, int fallback, params string[] patterns)
        {
            foreach (var p in patterns)
            {
                var words = p.Split(' ');
                for (int i = 0; i < options.Length; i++)
                {
                    var n = options[i] != null ? options[i].name : null;
                    if (n != null && words.All(w => n.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0)) return i;
                }
            }
            return fallback;
        }

        private static int ClosestSkin(Customization c, Color want)
        {
            int best = 0;
            float bestD = float.PositiveInfinity;
            for (int i = 0; i < c.skins.Length; i++)
            {
                if (c.skins[i] == null) continue;
                var col = c.skins[i].color;
                float dd = (col.r - want.r) * (col.r - want.r) + (col.g - want.g) * (col.g - want.g) + (col.b - want.b) * (col.b - want.b);
                if (dd < bestD) { bestD = dd; best = i; }
            }
            return best;
        }

        public static Newtonsoft.Json.Linq.JObject Cosmetics()
        {
            var c = Singleton<Customization>.Instance;
            Newtonsoft.Json.Linq.JArray Names(CustomizationOption[] o) => new Newtonsoft.Json.Linq.JArray(o.Select((x, i) => $"{i}: {(x != null ? x.name : "-")}"));
            return new Newtonsoft.Json.Linq.JObject
            {
                ["skins"] = new Newtonsoft.Json.Linq.JArray(c.skins.Select((x, i) => x == null ? $"{i}: -" : $"{i}: {x.name} #{ColorUtility.ToHtmlStringRGB(x.color)}")),
                ["hats"] = Names(c.hats), ["accessories"] = Names(c.accessories), ["fits"] = Names(c.fits),
                ["eyes"] = Names(c.eyes), ["mouths"] = Names(c.mouths), ["sashes"] = Names(c.sashes),
            };
        }

        // Every component that could open a voice stream; Claube must never carry someone's mic.
        internal static void SilenceVoice(Character ch)
        {
            foreach (var b in ch.GetComponentsInChildren<Behaviour>(true))
            {
                if (b == null) continue;
                var n = b.GetType().Name;
                if (n == "Recorder" || n == "PhotonVoiceView" || n == "CharacterVoiceHandler" || n == "Speaker")
                {
                    var tx = b.GetType().GetProperty("TransmitEnabled");
                    if (tx != null && tx.CanWrite) { try { tx.SetValue(b, false); } catch { } }
                    b.enabled = false;
                }
            }
        }
    }

    [HarmonyPatch(typeof(Character), "Awake")]
    internal static class NpcCharacterAwake
    {
        private static void Prefix(Character __instance)
        {
            if (!ClaubeNpc.Marked(__instance.GetComponent<PhotonView>(), ClaubeNpc.CharMarker)) return;
            __instance.isBot = true;
            ClaubeNpc.Char = __instance;
            ClaubeNpc.SilenceVoice(__instance);
        }

        private static void Postfix(Character __instance)
        {
            if (__instance != ClaubeNpc.Char) return;
            __instance.characterName = ClaubeNpc.Name;
            __instance.gameObject.name = ClaubeNpc.Name + " (bot)";
        }
    }

    [HarmonyPatch(typeof(Character), "Start")]
    internal static class NpcCharacterStart
    {
        private static void Postfix(Character __instance)
        {
            if (__instance == ClaubeNpc.Char) __instance.gameObject.name = ClaubeNpc.Name + " (bot)";
        }
    }

    [HarmonyPatch(typeof(Player), "Awake")]
    internal static class NpcPlayerAwake
    {
        // Claube's Player skips the real Awake: that would register it as the host's Player and
        // make it Player.localPlayer. Only the inventory setup is kept.
        private static bool Prefix(Player __instance)
        {
            var view = __instance.GetComponent<PhotonView>();
            if (!ClaubeNpc.Marked(view, ClaubeNpc.PlayerMarker)) return true;
            __instance.view = view;
            for (byte b = 0; b < __instance.itemSlots.Length; b++) __instance.itemSlots[b] = new ItemSlot(b, __instance);
            __instance.tempFullSlot = new TemporaryItemSlot(250, __instance);
            __instance.backpackSlot = new BackpackSlot(3);
            __instance.gameObject.name = "Player: " + ClaubeNpc.Name;
            ClaubeNpc.Player = __instance;
            return false;
        }
    }

    [HarmonyPatch(typeof(Character), nameof(Character.player), MethodType.Getter)]
    internal static class NpcCharacterPlayer
    {
        private static bool Prefix(Character __instance, ref Player __result)
        {
            if (__instance != ClaubeNpc.Char || ClaubeNpc.Char == null || ClaubeNpc.Player == null) return true;
            __result = ClaubeNpc.Player;
            return false;
        }
    }

    [HarmonyPatch(typeof(Player), nameof(Player.character), MethodType.Getter)]
    internal static class NpcPlayerCharacter
    {
        private static bool Prefix(Player __instance, ref Character __result)
        {
            if (__instance != ClaubeNpc.Player || ClaubeNpc.Player == null) return true;
            __result = ClaubeNpc.Char;
            return false;
        }
    }

    [HarmonyPatch(typeof(CharacterCustomization), nameof(CharacterCustomization.OnPlayerDataChange))]
    internal static class NpcLook
    {
        // Claube's character is owned by the host, so it would wear the host's cosmetics.
        private static void Prefix(CharacterCustomization __instance, ref PersistentPlayerData playerData)
        {
            if (ClaubeNpc.Char == null || __instance.GetComponent<Character>() != ClaubeNpc.Char) return;
            try { playerData = ClaubeNpc.Look(playerData); }
            catch (Exception e) { Plugin.Log.LogWarning(ClaubeNpc.Name + " look: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(CharacterMovement), "Update")]
    internal static class NpcInput
    {
        // Bots never sample input; write Claube's before movement reads it this frame.
        private static void Prefix(CharacterMovement __instance)
        {
            var ch = __instance.character;
            if (ch != null && ch == ClaubeNpc.Char && ch.photonView.IsMine) Plugin.Ai.Apply(ch.input);
        }
    }
}

namespace ClaubePeak
{
    [HarmonyPatch(typeof(CharacterGrabbing), "Reach")]
    internal static class NpcCanBeHelped
    {
        // Reaching only looks at Character.AllCharacters, which leaves bots out, so a friend's hand
        // never caught Claube. Same pull as the game gives players, on the client that owns Claube.
        private static void Postfix(CharacterGrabbing __instance)
        {
            var me = ClaubeNpc.Char;
            var helper = __instance.character;
            if (me == null || helper == null || helper == me || !me.photonView.IsMine) return;
            float dist = Vector3.Distance(helper.Center, me.Center);
            float angle = Vector3.Angle(helper.data.lookDirection, me.Center - helper.Center);
            bool helpable = CharacterGrabbing.TargetCanBeHelped(me, helper);
            // Recorded for peak_state (last_reach_check) while we work out why grabs fail.
            ClaubeNpc.LastReach = new Newtonsoft.Json.Linq.JObject
            {
                ["helper"] = helper.characterName, ["dist"] = System.Math.Round(dist, 1), ["angle"] = System.Math.Round(angle),
                ["i_am_climbing"] = me.data.isClimbing, ["helpable"] = helpable,
                ["my_y_minus_their_y"] = System.Math.Round(me.Center.y - helper.Center.y, 1), ["at"] = System.Math.Round(Time.time, 1),
            };
            if (dist > 4f || angle > 60f || !helpable) return;
            ClaubeNpc.LastReach["pulled"] = true;
            ClaubeNpc.LastPullAt = Time.time;
            ClaubeNpc.LastHelperPos = helper.Center;
            var target = helper.Center + Util.ZeroY(helper.data.lookDirection * __instance.extendReachDistance);
            me.DragTowards(target, 70f);
            me.LimitFalling();
            me.data.sinceGrabFriend = 0f;
        }
    }

    [HarmonyPatch(typeof(CharacterInteractible))]
    internal static class NpcInteractible
    {
        // Bots can't be fed, healed or carried (IsInteractible/CanBeCarried bail on isBot).
        // Claube should be, so those checks see Claube as a scout for the duration of the call.
        [HarmonyPatch(nameof(CharacterInteractible.IsInteractible))]
        [HarmonyPrefix]
        private static void Before(CharacterInteractible __instance, out bool __state)
        {
            __state = __instance.character != null && __instance.character == ClaubeNpc.Char && __instance.character.isBot;
            if (__state) __instance.character.isBot = false;
        }

        [HarmonyPatch(nameof(CharacterInteractible.IsInteractible))]
        [HarmonyPostfix]
        private static void After(CharacterInteractible __instance, bool __state)
        {
            if (__state) __instance.character.isBot = true;
        }

        [HarmonyPatch("CanBeCarried")]
        [HarmonyPrefix]
        private static void BeforeCarry(CharacterInteractible __instance, out bool __state) => Before(__instance, out __state);

        [HarmonyPatch("CanBeCarried")]
        [HarmonyPostfix]
        private static void AfterCarry(CharacterInteractible __instance, bool __state) => After(__instance, __state);
    }

    [HarmonyPatch(typeof(CharacterAfflictions), "UpdateNormalStatuses")]
    internal static class NpcStatuses
    {
        // Hunger, night cold and poison/heat/spore recovery only tick for the local player.
        // Claube plays by the same rules, ticked by the client that owns Claube.
        private static void Postfix(CharacterAfflictions __instance)
        {
            var ch = __instance.character;
            if (ch == null || ch != ClaubeNpc.Char || !ch.photonView.IsMine || ch.IsLocal) return;
            float dt = Time.deltaTime;
            if (Ascents.isNightCold && (bool)Singleton<MountainProgressHandler>.Instance && Singleton<MountainProgressHandler>.Instance.maxProgressPointReached < 3 && DayNightManager.instance != null && DayNightManager.instance.isDay < 0.5f)
                __instance.AddStatus(CharacterAfflictions.STATUSTYPE.Cold, dt * (1f - DayNightManager.instance.isDay) * Ascents.nightColdRate);
            if (ch.data.fullyConscious)
                __instance.AddStatus(CharacterAfflictions.STATUSTYPE.Hunger, dt * __instance.hungerPerSecond * Ascents.hungerRateMultiplier);
            if (__instance.GetCurrentStatus(CharacterAfflictions.STATUSTYPE.Poison) > 0f && Time.time - __instance.LastAddedStatus(CharacterAfflictions.STATUSTYPE.Poison) > __instance.poisonReductionCooldown)
                __instance.SubtractStatus(CharacterAfflictions.STATUSTYPE.Poison, __instance.poisonReductionPerSecond * dt, fromRPC: false, decreasedNaturally: true);
            if (__instance.GetCurrentStatus(CharacterAfflictions.STATUSTYPE.Hot) > 0f && Time.time - __instance.LastAddedStatus(CharacterAfflictions.STATUSTYPE.Hot) > __instance.hotReductionCooldown)
                __instance.SubtractStatus(CharacterAfflictions.STATUSTYPE.Hot, __instance.hotReductionPerSecond * dt, fromRPC: false, decreasedNaturally: true);
            if ((ch.data.fullyConscious || !__instance.willZombify) && __instance.GetCurrentStatus(CharacterAfflictions.STATUSTYPE.Spores) > 0f && Time.time - __instance.LastAddedStatus(CharacterAfflictions.STATUSTYPE.Spores) > __instance.sporesReductionCooldown)
                __instance.SubtractStatus(CharacterAfflictions.STATUSTYPE.Spores, __instance.sporesReductionPerSecond * dt, fromRPC: false, decreasedNaturally: true);
        }
    }
}

namespace ClaubePeak
{
    [HarmonyPatch(typeof(Bonkable), "Bonk")]
    internal static class NpcBonkedBy
    {
        // Every bonk in the game (coconut, frisbee, snowball, basketball...) goes through here,
        // on the client that owns the thrown item. Remember what hit my scout so the "bonked"
        // event can name it instead of guessing from nearby fast items.
        private static void Prefix(Bonkable __instance, Collision coll)
        {
            var hit = coll.gameObject.GetComponentInParent<Character>();
            var me = Plugin.Ai.Body;
            if (hit == null || me == null || hit != me) return;
            string name;
            var item = __instance.GetComponent<Item>();
            try { name = item != null ? item.GetItemName() : __instance.name; } catch { name = __instance.name; }
            AiControl.LastBonkBy = name;
            AiControl.LastBonkAt = Time.time;
        }
    }
}

namespace ClaubePeak
{
    [HarmonyPatch(typeof(CharacterClimbing), "Update")]
    internal static class NpcNoShake
    {
        // The out-of-stamina camera shake only checks view.IsMine, and the host owns Claube's
        // scout, so the host's screen shook whenever Claube ran dry on a wall. Keep its timer
        // from ever reaching the shake threshold.
        private static void Prefix(CharacterClimbing __instance)
        {
            if (ClaubeNpc.Char != null && __instance.character == ClaubeNpc.Char) __instance.sinceShake = -10f;
        }
    }
}

namespace ClaubePeak
{
    [HarmonyPatch(typeof(Item), nameof(Item.Consume))]
    internal static class NpcConsume
    {
        // Item.Consume only clears the eater's slot when the holder IsLocal. Two cases break with
        // Claube's scout (owned by the host's client): Claube eating its own food (not local, so
        // the slot kept a ghost item), and the host feeding Claube (holderCharacter is overridden
        // to Claube while feeding, so the host's own slot was never cleared: an endless coconut).
        private static void Prefix(Item __instance, out (Character who, Optionable<byte> slot) __state)
        {
            __state = default;
            var npc = ClaubeNpc.Char;
            if (npc == null) return;
            var holder = __instance.holderCharacter;
            if (holder == npc && npc.photonView.IsMine && !npc.IsLocal && npc.data.currentItem == __instance)
                __state = (npc, npc.refs.items.currentSelectedSlot);
            var feeder = __instance.trueHolderCharacter;
            if (holder == npc && feeder != null && feeder != npc && feeder.IsLocal && feeder.data.currentItem == __instance)
                __state = (feeder, feeder.refs.items.currentSelectedSlot);
        }

        private static void Postfix((Character who, Optionable<byte> slot) __state)
        {
            if (__state.who == null || !__state.slot.IsSome) return;
            __state.who.player.EmptySlot(__state.slot);
            __state.who.refs.items.EquipSlot(__state.slot);
        }
    }
}

namespace ClaubePeak
{
    [HarmonyPatch(typeof(Character), nameof(Character.GetFedItemRPC))]
    internal static class NpcFed
    {
        // Runs on the client that owns the eater; tell the AI (and the stream) who fed what.
        private static void Prefix(Character __instance, int itemPhotonID)
        {
            if (__instance != ClaubeNpc.Char || !__instance.photonView.IsMine) return;
            var view = PhotonView.Find(itemPhotonID);
            var item = view != null ? view.GetComponent<Item>() : null;
            if (item == null) return;
            string what, who = null;
            try { what = item.GetItemName(); } catch { what = item.name; }
            var feeder = item.trueHolderCharacter;
            if (feeder != null && feeder != __instance) who = feeder.characterName;
            var evt = new Newtonsoft.Json.Linq.JObject { ["event"] = "fed", ["item"] = what };
            if (who != null) evt["by"] = who;
            Plugin.Bridge.Broadcast(evt);
            Overlay.Post("action", who != null ? $"{who} fed me a {what.ToLowerInvariant()}" : $"got fed a {what.ToLowerInvariant()}");
        }
    }
}
