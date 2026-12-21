using CG.Game.Player;
using Gameplay.Utilities;
using HarmonyLib;
using System;
using UnityEngine;
using VoidMelee.Model;
using VoidMelee.Voidclaw;

namespace VoidMelee
{
    /// <summary>Your own Thunderbringer: slashes, Impale, Storm and the longer grapple.</summary>
    internal class SwordController : Weapon
    {
        private const float SlashLength = 0.62f, ImpaleHit = 0.36f, StormHit = 1.66f;

        private float nextSlash, nextImpale, nextStorm, busyUntil, impaleAt, stormAt;
        private bool backhand;
        private static float Speed => Marks.Speed(Arsenal.Mark);
        private static float GrappleReach => Plugin.GrappleRange.Value * Marks.Range(Arsenal.Mark);

        // The Scavenger's grapple, and how it was before
        private ChannelGrapplingHook hook;
        private float oldRange, oldSpeed, oldPull, oldAcceleration, oldTime;
        private float nextHookCheck;
        private int hookMark;
        private bool loggedHookError;

        internal override byte EquipAnimation => (byte)SwordMode.Equip;

        internal override void Tick(LocalPlayer player, Camera camera, Buttons buttons)
        {
            Transform eye = camera.transform;
            if (impaleAt > 0f && Time.time >= impaleAt)
            {
                impaleAt = 0f;
                ClawNet.ToHost(ClawOp.Impale, Arsenal.Mark, eye.position, eye.forward);
            }
            if (stormAt > 0f && Time.time >= stormAt)
            {
                stormAt = 0f;
                ClawNet.ToHost(ClawOp.Storm, Arsenal.Mark, eye.position + eye.up * 1.5f + eye.forward);
            }
            if (Time.time < busyUntil) return;

            if (buttons.Middle && Arsenal.Mark == 3 && Time.time >= nextStorm)
            {
                nextStorm = Time.time + Plugin.StormCooldown.Value;
                stormAt = Time.time + StormHit / Speed;
                Begin(player, SwordMode.Storm);
            }
            else if (buttons.Right && Time.time >= nextImpale)
            {
                nextImpale = Time.time + Plugin.ImpaleCooldown.Value * Marks.Cooldown(Arsenal.Mark) * (Relics.Has(Relic.StormConduit) ? 1.5f : 1f);
                impaleAt = Time.time + ImpaleHit / Speed;
                Begin(player, SwordMode.Impale);
            }
            else if (buttons.LeftHeld && Time.time >= nextSlash)
            {
                nextSlash = Time.time + SlashLength / Speed;
                backhand = !backhand;
                Arsenal.Animate((byte)(backhand ? SwordMode.Slash : SwordMode.SlashBack));
                Relics.PayInBlood(player);
                ClawNet.ToHost(ClawOp.SwordSlash, Arsenal.Mark, eye.position, eye.forward);
            }
        }

        private void Begin(LocalPlayer player, SwordMode mode)
        {
            busyUntil = Time.time + ThunderbringerPose.Duration(mode) / Speed;
            Arsenal.Animate((byte)mode);
            Relics.PayInBlood(player);
        }

        internal override void Cancel(LocalPlayer player) { impaleAt = stormAt = busyUntil = 0f; }

        // ---- Grapple

        internal override void Always(LocalPlayer player)
        {
            if (Time.time < nextHookCheck) return;
            nextHookCheck = Time.time + 0.5f;
            bool wanted = Arsenal.Kind == Kind.Thunderbringer;
            if (wanted == (hook != null) && (!wanted || hookMark == Arsenal.Mark)) return;
            try
            {
                if (hook != null) Restore(); // Also when you swap to another mark
                if (wanted) Lengthen(player);
            }
            catch (Exception e)
            {
                hook = null;
                if (!loggedHookError) Plugin.Log.LogError("Could not change the grapple: " + e);
                loggedHookError = true;
            }
        }

        private void Lengthen(LocalPlayer player)
        {
            ChannelGrapplingHook found = player.Locomotion.GetAbility<ChannelGrapplingHook>();
            if (found == null) return; // Not a Scavenger
            Traverse t = Traverse.Create(found);
            var range = t.Field("range").GetValue<ModifiableFloat>();
            var time = t.Field("FiniteTimeDuration").GetValue<ModifiableFloat>();
            oldRange = range.BaseValue;
            oldTime = time.BaseValue;
            oldSpeed = t.Field("projectileSpeed").GetValue<float>();
            oldPull = t.Field("characterGrappleMaxSpeed").GetValue<float>();
            oldAcceleration = t.Field("characterGrappleAcceleration").GetValue<float>();
            hook = found;
            hookMark = Arsenal.Mark;
            float reach = GrappleReach;
            range.SetBaseValue(Mathf.Max(oldRange, reach));
            // The hook has to get there, and so do you, before the ability runs out
            t.Field("projectileSpeed").SetValue(Mathf.Max(oldSpeed, reach / 1.5f));
            t.Field("characterGrappleMaxSpeed").SetValue(Mathf.Max(oldPull, reach / 8f));
            t.Field("characterGrappleAcceleration").SetValue(Mathf.Max(oldAcceleration, reach / 12f));
            time.SetBaseValue(Mathf.Max(oldTime, 14f));
        }

        private void Restore()
        {
            ChannelGrapplingHook old = hook;
            hook = null;
            if (old == null) return;
            Traverse t = Traverse.Create(old);
            t.Field("range").GetValue<ModifiableFloat>().SetBaseValue(oldRange);
            t.Field("FiniteTimeDuration").GetValue<ModifiableFloat>().SetBaseValue(oldTime);
            t.Field("projectileSpeed").SetValue(oldSpeed);
            t.Field("characterGrappleMaxSpeed").SetValue(oldPull);
            t.Field("characterGrappleAcceleration").SetValue(oldAcceleration);
        }

        internal override string Status() =>
            $"Thunderbringer Mk {Arsenal.Mark}     Impale: {Wait(nextImpale)}" + (Arsenal.Mark == 3 ? $"     Storm: {Wait(nextStorm)}" : "") + (hook != null ? $"\nGrapple: {GrappleReach / 1000f:0.#} km" : "");
    }
}
