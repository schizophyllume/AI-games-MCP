using System.Collections.Generic;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace ClaubePeak
{
    // Many of PEAK's hazards only ever check Character.localCharacter (heat and spore emitters,
    // poison triggers, injury zones, jellyfish, spike traps), so Claube's own scout walked through
    // fire unharmed. These postfixes apply the same effect, with the game's own numbers, to Claube's
    // scout on the client that owns it.
    internal static class HazardMirror
    {
        internal static Character Mine => ClaubeNpc.IsMine ? ClaubeNpc.Char : null;
        internal static readonly Dictionary<Object, float> Timers = new Dictionary<Object, float>();
    }

    [HarmonyPatch(typeof(StatusEmitter), nameof(StatusEmitter.Update))]
    internal static class MirrorStatusEmitter
    {
        private static void Postfix(StatusEmitter __instance)
        {
            var me = HazardMirror.Mine;
            if (me == null || me.data.dead || __instance.emitterDisabledByWind) return;
            if (__instance.preventOverlap && !__instance.isOverlapPriority) return;
            float dist = Vector3.Distance(me.Center, __instance.transform.position);
            if (dist >= __instance.radius + __instance.outerFade) { HazardMirror.Timers[__instance] = 0f; return; }
            HazardMirror.Timers.TryGetValue(__instance, out float t);
            t += Time.deltaTime;
            if (t < __instance.tickTime) { HazardMirror.Timers[__instance] = t; return; }
            HazardMirror.Timers[__instance] = 0f;
            // Same falloff as StatusEmitter.Update.
            float inner = 0f;
            if (__instance.innerFade > 0.01f) inner = (dist - (__instance.radius - __instance.innerFade)) / __instance.innerFade;
            float scale = Mathf.Clamp(1f - inner, __instance.minAmount, 1f);
            if (__instance.amount > 0f) me.refs.afflictions.AddStatus(__instance.statusType, __instance.amount * __instance.tickTime * scale);
            else if (__instance.amount < 0f) me.refs.afflictions.SubtractStatus(__instance.statusType, Mathf.Abs(__instance.amount * __instance.tickTime));
        }
    }

    [HarmonyPatch(typeof(StatusTrigger), "OnTriggerEnter")]
    internal static class MirrorStatusTrigger
    {
        private static void Postfix(StatusTrigger __instance, Collider other)
        {
            var me = HazardMirror.Mine;
            if (me == null || !CharacterRagdoll.TryGetCharacterFromCollider(other, out var ch) || ch != me) return;
            HazardMirror.Timers.TryGetValue(__instance, out float last);
            if (Time.time - last < __instance.cooldown) return;
            HazardMirror.Timers[__instance] = Time.time;
            if (__instance.addStatus) me.refs.afflictions.AddStatus(__instance.statusType, __instance.statusAmount);
            if (__instance.poisonOverTime)
                me.refs.afflictions.AddAffliction(new Peak.Afflictions.Affliction_PoisonOverTime(__instance.poisonOverTimeDuration, __instance.poisonOverTimeDelay, __instance.poisonOverTimeAmountPerSecond));
        }
    }

    [HarmonyPatch(typeof(InjurySphere), "Update")]
    internal static class MirrorInjurySphere
    {
        private static void Postfix(InjurySphere __instance)
        {
            var me = HazardMirror.Mine;
            if (me == null || Vector3.Distance(me.data.groundPos, __instance.transform.position) >= __instance.transform.localScale.x / 2f) return;
            if (__instance.isHealing) me.refs.afflictions.SubtractStatus(CharacterAfflictions.STATUSTYPE.Injury, Time.deltaTime * 0.2f);
            else me.refs.afflictions.AddStatus(CharacterAfflictions.STATUSTYPE.Injury, Time.deltaTime * 0.2f);
        }
    }

    [HarmonyPatch(typeof(SlipperyJellyfish), nameof(SlipperyJellyfish.OnTriggerEnter))]
    internal static class MirrorJellyfish
    {
        private static void Postfix(SlipperyJellyfish __instance, Collider other)
        {
            var me = HazardMirror.Mine;
            if (me == null || __instance.timeSinceLastSlipped < 3f) return;
            if (!CharacterRagdoll.TryGetCharacterFromCollider(other, out var ch) || ch != me) return;
            __instance.lastSlipped = Time.time;
            __instance.relay.view.RPC("RPCA_TriggerWithTarget", RpcTarget.All, __instance.transform.GetSiblingIndex(), me.refs.view.ViewID);
        }
    }

    [HarmonyPatch(typeof(Peak.SpikeTrap), "OnTriggerEnter")]
    internal static class MirrorSpikeTrap
    {
        private static void Postfix(Peak.SpikeTrap __instance, Collider other)
        {
            var me = HazardMirror.Mine;
            if (me == null || __instance._isAttacking) return;
            if (!CharacterRagdoll.TryGetCharacterFromCollider(other, out var ch) || ch != me) return;
            if (Physics.SphereCast(__instance.transform.position + Vector3.up, 0.5f, Vector3.down, out var hit, 5f, HelperFunctions.terrainMapMask) && hit.collider == __instance.selfCollider)
                __instance.view.RPC("SpikeTrapRPC", RpcTarget.All);
        }
    }
}
