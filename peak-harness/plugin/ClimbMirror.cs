using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace ClaubePeak
{
    // Rope and vine climbing only process input, stamina and jumping off for the local player.
    // For Claube's scout that meant ropes cost nothing, vines couldn't be climbed at all, and
    // there was no way to jump off either. Same logic, with the game's numbers, on the owning client.
    [HarmonyPatch(typeof(CharacterRopeHandling), "Update")]
    internal static class MirrorRope
    {
        private static void Postfix(CharacterRopeHandling __instance)
        {
            var ch = __instance.character;
            if (ch == null || ch != HazardMirror.Mine || ch.IsLocal || !ch.data.isRopeClimbing || ch.data.heldRope == null) return;
            float use = ch.input.movementInput.y > 0.01f ? __instance.staminaUsageUp : __instance.staminaUsage;
            if (ch.input.jumpWasPressed || !ch.UseStamina(use * Time.deltaTime) || ch.data.currentRagdollControll < 0.3f)
                __instance.view.RPC("StopRopeClimbingRpc", RpcTarget.All, ch.input.jumpWasPressed);
        }
    }

    [HarmonyPatch(typeof(CharacterVineClimbing), "Update")]
    internal static class MirrorVine
    {
        private static void Postfix(CharacterVineClimbing __instance)
        {
            var ch = __instance.character;
            if (ch == null || ch != HazardMirror.Mine || ch.IsLocal || !ch.data.isVineClimbing || Time.timeScale == 0f) return;
            if (ch.data.heldVine == null) { __instance.Stop(); return; }
            float sign = ch.data.heldVine.GetSign(ch.data.lookDirection_Flat, ch.data.vinePercent);
            __instance._currentClimbInput = sign * ch.input.movementInput.y;
            float use = (__instance.Sliding() || Mathf.Abs(ch.input.movementInput.y) < 0.01f) ? 0.005f : __instance.staminaUsage;
            if (ch.input.jumpWasPressed || !ch.UseStamina(use * Time.deltaTime) || ch.data.currentRagdollControll < 0.5f)
            {
                __instance.view.RPC("StopVineClimbingRpc", RpcTarget.All, ch.input.jumpWasPressed);
                return;
            }
            __instance.syncC += Time.deltaTime;
            if (__instance.syncC > 0.25f)
            {
                __instance.syncC = 0f;
                __instance.view.RPC("RPCA_SyncVineClimb", RpcTarget.Others, ch.data.vinePercent, __instance.attachVel);
            }
        }
    }

    [HarmonyPatch(typeof(CharacterMovement), nameof(CharacterMovement.TryJumpOffVineOrRope))]
    internal static class MirrorJumpOff
    {
        private static void Postfix(CharacterMovement __instance)
        {
            var ch = __instance.character;
            if (ch != null && ch == HazardMirror.Mine && !ch.IsLocal) __instance.TryToJump();
        }
    }
}
