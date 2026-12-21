using CG.Client.Player.Interactions;
using CG.Game.Player;
using CG.Space;
using Gameplay.Loot;
using ResourceAssets;
using Client.Player.Interactions;
using HarmonyLib;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace VoidMelee
{
    /// <summary>Ships that were shattered by a Siege Hammer or impaled by a Thunderbringer. They take more damage from everything.</summary>
    internal static class Weakened
    {
        private static readonly Dictionary<int, float> shattered = new Dictionary<int, float>(), impaled = new Dictionary<int, float>();

        internal static void Shatter(int viewId, float seconds) => shattered[viewId] = Time.time + seconds;
        internal static void Impale(int viewId, float seconds) => impaled[viewId] = Time.time + seconds;

        /// <summary>The two do not multiply. The stronger one counts.</summary>
        internal static float Factor(OrbitObject o)
        {
            if (o == null || shattered.Count + impaled.Count == 0) return 1f;
            int id = o.ViewID;
            float factor = Mathf.Max(Of(shattered, id, Plugin.ShatterBonus.Value), Of(impaled, id, Plugin.ImpaleBonus.Value));
            return factor > 1f && Relics.Has(Relic.Shatterpoint) ? factor + 0.5f : factor;
        }

        private static float Of(Dictionary<int, float> until, int id, float bonus)
        {
            if (!until.TryGetValue(id, out float end)) return 1f;
            if (Time.time < end) return bonus;
            until.Remove(id);
            return 1f;
        }
    }

    internal static class Patches
    {
        // ---- Keeping the items alive (see Items.Repair)

        [HarmonyPatch(typeof(ResourceAssets.RuntimeAssetsRegister), "GetAsset")]
        internal static class FindItem { private static void Prefix(GUIDUnion __0) => Items.Repair(__0); }

        [HarmonyPatch(typeof(ResourceAssets.RuntimeAssetsRegister), "TryGetAsset")]
        internal static class TryFindItem { private static void Prefix(GUIDUnion __0) => Items.Repair(__0); }

        /// <summary>The game remembers what it has spawned before, even after that was deleted.</summary>
        [HarmonyPatch(typeof(CustomObjectPool), "Instantiate")]
        internal static class SpawnItem
        {
            private static void Prefix(CustomObjectPool __instance, string __0)
            {
                if (__0 != null && __0.StartsWith("#") && __instance.ResourceCache.TryGetValue(__0, out GameObject old) && old == null) __instance.ResourceCache.Remove(__0);
            }
        }

        /// <summary>This only adds text to a tooltip. If it fails, the Astral Map must still work, or nobody can jump.</summary>
        [HarmonyPatch(typeof(ContextInfoModifier), "TryModify")]
        internal static class Tooltip
        {
            private static bool logged;

            private static Exception Finalizer(Exception __exception, ContextInfoViewModel __1, ref ContextInfoViewModel __result)
            {
                if (__exception == null) return null;
                __result = __1;
                if (!logged) Plugin.Log.LogWarning("An item tooltip failed and was skipped: " + __exception);
                logged = true;
                return null;
            }
        }

        /// <summary>The game can still tell an item about its carrier after the item was used up. That failed, and could cut short going in or out of a ship.</summary>
        [HarmonyPatch(typeof(CG.Objects.CarryableObject), "CarrierChangeIsInSpace")]
        internal static class UsedUpItem { private static bool Prefix(CG.Objects.CarryableObject __instance) => __instance != null; }

        // ---- Loot

        /// <summary>The host asks this for every enemy that can drop something. Our weapons are a small extra chance on top.</summary>
        [HarmonyPatch(typeof(LootManager), "AttemptSpawnLootOnDeath")]
        internal static class EnemyDrop
        {
            private static void Postfix(LootOnDeathDropper __0, ref List<CraftableItemRef> __result)
            {
                if (GameSessionManager.InHub || __0 == null || !(__0.GetComponent<OrbitObject>() is SpaceCraft)) return;
                if (UnityEngine.Random.value >= Plugin.DropChance.Value) return;
                if (__result == null) __result = new List<CraftableItemRef>();
                __result.Add(new CraftableItemRef(Items.RandomWeapon(out string name), name));
                Plugin.Log.LogInfo($"An enemy dropped {name}.");
            }
        }

        // ---- Stops the mouse buttons from throwing what you carry while a weapon is out

        [HarmonyPatch(typeof(CarryableInteract), "StartThrow")]
        internal static class ThrowStart { internal static bool Blocked; private static bool Prefix() => !(Blocked = Arsenal.Ready); }

        [HarmonyPatch(typeof(CarryableInteract), "EndThrow")]
        internal static class ThrowEnd { private static bool Prefix() => !ThrowStart.Blocked; } // Never ends a throw that did not start

        [HarmonyPatch(typeof(CarryableInteract), "StartCarryableInteraction", typeof(InputAction.CallbackContext))]
        internal static class Interact
        {
            private static bool Prefix()
            {
                LocalPlayer player = LocalPlayer.Instance;
                // Using a crate of heavy caliber with a hammer that is not full loads it instead of picking it up
                if (Arsenal.Instance != null && Arsenal.Instance.Hammer.Reload(player, false)) return false;
                // With a weapon out, clicks are attacks unless you look at something you can take
                return !Arsenal.Ready || (player != null && player.RaycastHandler != null && player.RaycastHandler.Current != null);
            }
        }

        /// <summary>These weapons take you beyond the distance at which the game starts hurting you.</summary>
        [HarmonyPatch(typeof(EvaHandler), "MaxDistanceFromPlayerShip", MethodType.Getter)]
        internal static class EvaDistance
        {
            private static void Postfix(ref float __result)
            {
                if (Arsenal.Active) __result = Mathf.Max(__result, Mathf.Max(Plugin.WarpRange.Value, Plugin.GrappleRange.Value) * Marks.Range(Arsenal.Mark) * 2f);
            }
        }

        [HarmonyPatch(typeof(OrbitObject), "CalculateRawDamage")]
        internal static class WeakenedDamage
        {
            private static void Postfix(OrbitObject __instance, ref float __result) => __result *= Weakened.Factor(__instance);
        }
    }
}
