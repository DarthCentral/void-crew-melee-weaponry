using CG.Client.Player.Interactions;
using CG.Game.Player;
using CG.Space;
using HarmonyLib;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace VoidMelee
{
    /// <summary>Ships broken open by a Siege Hammer discharge. They take more damage from everything.</summary>
    internal static class Shattered
    {
        private static readonly Dictionary<int, float> until = new Dictionary<int, float>();

        internal static void Add(int viewId, float seconds) => until[viewId] = Time.time + seconds;

        internal static float Factor(OrbitObject o)
        {
            if (until.Count == 0 || o == null || !until.TryGetValue(o.ViewID, out float end)) return 1f;
            if (Time.time < end) return Plugin.ShatterBonus.Value;
            until.Remove(o.ViewID);
            return 1f;
        }
    }

    /// <summary>Stops the mouse buttons from throwing what you carry while a weapon is out.</summary>
    internal static class Patches
    {
        [HarmonyPatch(typeof(CarryableInteract), "StartThrow")]
        internal static class ThrowStart { private static bool Prefix() => !Arsenal.Active; }

        [HarmonyPatch(typeof(CarryableInteract), "EndThrow")]
        internal static class ThrowEnd { private static bool Prefix() => !Arsenal.Active; }

        [HarmonyPatch(typeof(CarryableInteract), "StartCarryableInteraction", typeof(InputAction.CallbackContext))]
        internal static class Interact
        {
            private static bool Prefix()
            {
                LocalPlayer player = LocalPlayer.Instance;
                // Using a crate of heavy caliber with a hammer that is not full loads it instead of picking it up
                if (Arsenal.Instance != null && Arsenal.Instance.Hammer.Reload(player, false)) return false;
                // With a weapon out, clicks are attacks unless you look at something you can take
                return !Arsenal.Active || (player != null && player.RaycastHandler != null && player.RaycastHandler.Current != null);
            }
        }

        /// <summary>These weapons take you beyond the distance at which the game starts hurting you.</summary>
        [HarmonyPatch(typeof(EvaHandler), "MaxDistanceFromPlayerShip", MethodType.Getter)]
        internal static class EvaDistance
        {
            private static void Postfix(ref float __result)
            {
                if (Arsenal.Active) __result = Mathf.Max(__result, Mathf.Max(Plugin.WarpRange.Value, Plugin.GrappleRange.Value) * 2f);
            }
        }

        [HarmonyPatch(typeof(OrbitObject), "CalculateRawDamage")]
        internal static class ShatteredDamage
        {
            private static void Postfix(OrbitObject __instance, ref float __result) => __result *= Shattered.Factor(__instance);
        }
    }
}
