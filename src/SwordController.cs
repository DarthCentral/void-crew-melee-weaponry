using CG.Game.Player;
using CG.Space;
using UnityEngine;
using VoidMelee.Model;
using VoidMelee.Voidclaw;

namespace VoidMelee
{
    /// <summary>Your own Thunderbringer: slashes, Impale (with a lightning surge to far enemies) and Storm.</summary>
    internal class SwordController : Weapon
    {
        private const float SlashLength = 0.62f, ImpaleHit = 0.36f, StormHit = 1.66f, SurgeHit = 0.24f, StandOff = 4f;

        private float nextSlash, nextImpale, nextStorm, busyUntil, impaleAt, stormAt, chargeUntil, nextSpark, surgeAt, letGoAt;
        private OrbitObject aimed, surgeTarget;
        private Vector3 spot, spotNormal;
        private bool toSpot; // Surging onto an object, not an enemy
        private bool backhand, surging;
        private static float Speed => Marks.Speed(Arsenal.Mark);
        private static float SurgeReach => Plugin.SurgeRange.Value * Marks.Range(Arsenal.Mark);
        /// <summary>How far the host's Impale reaches: closer than this, there is no need to surge.</summary>
        private static float ImpaleReach => 22f * Marks.Range(Arsenal.Mark);

        internal override byte EquipAnimation => (byte)SwordMode.Equip;
        internal override bool Moving => surging;

        internal override void Tick(LocalPlayer player, Camera camera, Buttons buttons)
        {
            Transform eye = camera.transform;
            aimed = Time.time >= nextImpale && chargeUntil == 0f ? Targets.MostAligned(player, eye.position, eye.forward, SurgeReach, Plugin.SurgeAngle.Value) : null;

            if (chargeUntil > 0f)
            {
                if (Time.time < chargeUntil) { Crackle(eye); return; }
                // Charged: raise the sword, then go
                chargeUntil = 0f;
                Begin(player, SwordMode.Impale);
                surgeAt = Time.time + SurgeHit / Speed;
                if (!toSpot) impaleAt = Time.time + ImpaleHit / Speed;
            }
            if (surgeAt > 0f && Time.time >= surgeAt)
            {
                surgeAt = 0f;
                Surge(player);
            }
            if (impaleAt > 0f && Time.time >= impaleAt)
            {
                impaleAt = 0f;
                ClawNet.ToHost(ClawOp.Impale, Arsenal.Mark, eye.position, eye.forward);
            }
            if (surging && Time.time >= letGoAt) { surging = false; Body.LetGo(player); }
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
                float cooldown = Plugin.ImpaleCooldown.Value * Marks.Cooldown(Arsenal.Mark) * (Relics.Has(Relic.StormConduit) ? 1.5f : 1f);
                nextImpale = Time.time + cooldown;
                bool close = aimed != null && Vector3.Distance(eye.position, Targets.Surface(aimed, eye.position, out _)) <= ImpaleReach;
                toSpot = !close && Arsenal.LookPoint(player, eye, SurgeReach, aimed, out spot, out spotNormal) && Vector3.Distance(eye.position, spot) > ImpaleReach;
                if (toSpot)
                {
                    // Something nearer than any enemy in your sights: surge onto it, without an impale
                    nextImpale = Time.time + cooldown * Arsenal.TravelShare;
                    surgeTarget = null;
                    chargeUntil = Time.time + Plugin.SurgeCharge.Value / Speed;
                    busyUntil = chargeUntil + ThunderbringerPose.Duration(SwordMode.Impale) / Speed;
                    nextSpark = 0f;
                    Arsenal.Animate((byte)SwordMode.Fidget);
                }
                else if (aimed != null && !close)
                {
                    // Far away: charge up first, then surge there as lightning and impale
                    surgeTarget = aimed;
                    chargeUntil = Time.time + Plugin.SurgeCharge.Value / Speed;
                    busyUntil = chargeUntil + ThunderbringerPose.Duration(SwordMode.Impale) / Speed;
                    nextSpark = 0f;
                    Arsenal.Animate((byte)SwordMode.Fidget);
                }
                else
                {
                    // Close enough, or nothing in your crosshair: impale right here
                    impaleAt = Time.time + ImpaleHit / Speed;
                    Begin(player, SwordMode.Impale);
                }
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

        /// <summary>Red sparks jump around the blade while it charges.</summary>
        private void Crackle(Transform eye)
        {
            if (Time.time < nextSpark) return;
            nextSpark = Time.time + 0.07f;
            Vector3 blade = eye.position + eye.forward * 0.9f - eye.right * 0.25f - eye.up * 0.15f;
            var path = new Vector3[4];
            for (int i = 0; i < path.Length; i++) path[i] = blade + Random.insideUnitSphere * 0.45f;
            ClawNet.ToAll(ClawOp.ChainEffect, (object)path);
        }

        private void Surge(LocalPlayer player)
        {
            OrbitObject target = surgeTarget;
            surgeTarget = null;
            Vector3 from = player.transform.position, stand, look;
            if (toSpot)
            {
                toSpot = false;
                stand = spot + spotNormal * StandOff;
                look = -spotNormal;
            }
            else
            {
                if (!Targets.Alive(target)) return; // Gone: the impale lands where you are
                Vector3 centre = target.CentralPosition;
                Vector3 surface = Targets.Surface(target, from, out Vector3 normal);
                stand = surface + normal * StandOff;
                look = centre - stand;
                if (look.sqrMagnitude < 0.01f) look = -normal;
            }
            if (look.sqrMagnitude < 0.01f) look = player.transform.forward;
            Body.Hold(player); // Still for the stab, then free again
            surging = true;
            letGoAt = Time.time + (ImpaleHit - SurgeHit) / Speed + 0.35f;
            player.Locomotion.SetPositionAndRotation(stand, Quaternion.LookRotation(look), true, false, true);

            // A jagged bolt along the way you went
            var path = new Vector3[12];
            Vector3 side = Vector3.Cross(stand - from, Vector3.up).normalized;
            if (side == Vector3.zero) side = Vector3.right;
            float jag = Mathf.Min(25f, Vector3.Distance(from, stand) * 0.03f);
            for (int i = 0; i < path.Length; i++)
            {
                float t = i / (path.Length - 1f);
                Vector3 off = i == 0 || i == path.Length - 1 ? Vector3.zero : (side * Random.Range(-1f, 1f) + Vector3.up * Random.Range(-1f, 1f)) * jag;
                path[i] = Vector3.Lerp(from, stand, t) + off;
            }
            ClawNet.ToAll(ClawOp.ChainEffect, (object)path);
        }

        private void Begin(LocalPlayer player, SwordMode mode)
        {
            busyUntil = Mathf.Max(busyUntil, Time.time + ThunderbringerPose.Duration(mode) / Speed);
            Arsenal.Animate((byte)mode);
            Relics.PayInBlood(player);
        }

        internal override void Cancel(LocalPlayer player)
        {
            impaleAt = stormAt = busyUntil = chargeUntil = surgeAt = 0f;
            surgeTarget = aimed = null;
            toSpot = false;
            if (surging) { surging = false; Body.LetGo(player); }
        }

        internal override void Draw(Camera camera, GUIStyle style, float s)
        {
            if (aimed == null) return;
            Vector3 p = camera.WorldToScreenPoint(aimed.CentralPosition);
            if (p.z <= 0f) return;
            float metres = Vector3.Distance(camera.transform.position, aimed.CentralPosition);
            style.normal.textColor = new Color(1f, 0.45f, 0.40f);
            GUI.Label(new Rect(p.x - 150 * s, Screen.height - p.y - 26 * s, 300 * s, 52 * s), metres > ImpaleReach ? $"[ >> ]\n{metres:0} m" : "[   ]", style);
        }

        internal override string Status() =>
            $"Thunderbringer Mk {Arsenal.Mark}     Impale: {Wait(nextImpale)}" + (Arsenal.Mark == 3 ? $"     Storm: {Wait(nextStorm)}" : "") + $"\nSurge: {SurgeReach / 1000f:0.#} km";
    }
}
