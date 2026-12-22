using CG.Game.Player;
using CG.Space;
using UnityEngine;
using VoidMelee.Model;

namespace VoidMelee.Voidclaw
{
    /// <summary>Your own Voidclaw: warping, holding on and tearing. Damage is dealt by the host.</summary>
    internal class ClawController : Weapon
    {
        private const float TickLength = 0.2f, SlashLength = 0.6f, HoldDistance = 1.1f;

        private OrbitObject aimed, latched;
        private int latchedId;
        private Vector3 holdPoint, lastTargetPosition;
        private float latchStart, nextTick, nextSlash, nextWarp, nextSingularity;
        private bool backhand, tearing;

        private static float WarpReach => Plugin.WarpRange.Value * Marks.Range(Arsenal.Mark) * (Relics.Has(Relic.LeechHeart) ? 0.7f : 1f);

        internal override byte EquipAnimation => (byte)ClawMode.Equip;
        internal override bool Moving => latchedId != 0;

        internal override void Tick(LocalPlayer player, Camera camera, Buttons buttons)
        {
            if (latchedId != 0 && !Targets.Alive(latched)) { TargetDied(player); return; }
            aimed = latchedId == 0 ? Targets.MostAligned(player, camera.transform.position, camera.transform.forward, Plugin.WarpRange.Value * Marks.Range(Arsenal.Mark) * (Relics.Has(Relic.LeechHeart) ? 0.7f : 1f), Plugin.WarpAngle.Value) : null;

            if (buttons.Right)
            {
                if (latchedId != 0) Release(player, ClawMode.Release);
                else if (Time.time >= nextWarp)
                {
                    // Something nearer than the enemy in your sights, like a rock, a wreck or your ship: warp onto that instead
                    if (Arsenal.LookPoint(player, camera.transform, WarpReach, aimed, out Vector3 spot, out Vector3 normal)) Travel(player, spot, normal);
                    else if (aimed != null) Warp(player, aimed);
                }
            }
            if (latchedId == 0)
            {
                if (buttons.LeftHeld && Time.time >= nextSlash) Slash(player, camera.transform);
                return;
            }
            if (buttons.Middle && Arsenal.Mark == 3 && Time.time >= nextSingularity)
            {
                int id = latchedId;
                nextSingularity = Time.time + Plugin.SingularityCooldown.Value;
                Release(player, ClawMode.BanishFire);
                ClawNet.ToHost(ClawOp.Singularity, id);
                return;
            }
            float held = Time.time - latchStart;
            if (!tearing && held > ClawFrame.Duration(ClawMode.Warp) / Marks.Speed(Arsenal.Mark)) { tearing = true; Arsenal.Animate((byte)ClawMode.Tear); }
            if (Time.time >= nextTick)
            {
                nextTick = Time.time + TickLength;
                if (Relics.Has(Relic.LeechHeart)) player.Heal(3f * TickLength, player);
                ClawNet.ToHost(ClawOp.Tear, latchedId, Arsenal.Mark, held);
            }
        }

        internal override void Late(LocalPlayer player)
        {
            if (latchedId == 0 || latched == null) return;
            // Stay stuck to the same spot on the hull, wherever the ship goes.
            lastTargetPosition = latched.CentralPosition;
            player.Locomotion.SetPosition(latched.transform.TransformPoint(holdPoint));
        }

        internal override void Cancel(LocalPlayer player)
        {
            aimed = null;
            if (latchedId != 0) Release(player, ClawMode.Release);
        }

        private void Warp(LocalPlayer player, OrbitObject target)
        {
            Vector3 from = player.transform.position, centre = target.CentralPosition;
            Vector3 surface = Targets.Surface(target, from, out Vector3 normal);
            Vector3 stand = surface + normal * HoldDistance, look = centre - stand;
            if (look.sqrMagnitude < 0.01f) look = -normal;
            Body.Hold(player);
            player.Locomotion.SetPositionAndRotation(stand, Quaternion.LookRotation(look), true, false, true);

            latched = target;
            latchedId = target.ViewID;
            holdPoint = target.transform.InverseTransformPoint(stand);
            lastTargetPosition = centre;
            latchStart = Time.time;
            tearing = false;
            nextTick = Time.time + 0.45f / Marks.Speed(Arsenal.Mark);
            nextWarp = Time.time + Plugin.WarpCooldown.Value * Marks.Cooldown(Arsenal.Mark) * (Relics.Has(Relic.PhaseAnchor) ? 0.5f : 1f);
            Arsenal.Animate((byte)ClawMode.Warp);
            Relics.PayInBlood(player);
            ClawNet.ToHost(ClawOp.Latch, latchedId);
            ClawNet.ToAll(ClawOp.WarpEffect, from, stand);
        }

        /// <summary>A warp onto an object: no latching on, and only a third of the cooldown.</summary>
        private void Travel(LocalPlayer player, Vector3 spot, Vector3 normal)
        {
            Vector3 from = player.transform.position, stand = spot + normal * HoldDistance;
            player.Locomotion.SetPositionAndRotation(stand, Quaternion.LookRotation(-normal), true, false, true);
            nextWarp = Time.time + Plugin.WarpCooldown.Value * Marks.Cooldown(Arsenal.Mark) * (Relics.Has(Relic.PhaseAnchor) ? 0.5f : 1f) * Arsenal.TravelShare;
            Arsenal.Animate((byte)ClawMode.Warp);
            ClawNet.ToAll(ClawOp.WarpEffect, from, stand);
        }

        private void Release(LocalPlayer player, ClawMode ending)
        {
            ClawNet.ToHost(ClawOp.Unlatch, latchedId);
            latched = null;
            latchedId = 0;
            Arsenal.Animate((byte)ending);
            Body.LetGo(player);
        }

        private void TargetDied(LocalPlayer player)
        {
            Release(player, ClawMode.Kill);
            ClawNet.ToHost(ClawOp.Blast, Arsenal.Mark, lastTargetPosition);
            if (Relics.Has(Relic.VoidPact)) return; // The pact keeps the kill for itself
            float gain = Relics.Has(Relic.LeechHeart) ? 2f : 1f;
            Implants.Restore(player, Plugin.KillHealth.Value * gain, Plugin.KillOxygen.Value * gain);
        }

        private void Slash(LocalPlayer player, Transform camera)
        {
            nextSlash = Time.time + SlashLength / Marks.Speed(Arsenal.Mark);
            backhand = !backhand;
            Arsenal.Animate((byte)(backhand ? ClawMode.Slash : ClawMode.SlashBack));
            Relics.PayInBlood(player);
            ClawNet.ToHost(ClawOp.Slash, Arsenal.Mark, camera.position, camera.forward);
        }

        internal override void Draw(Camera camera, GUIStyle style, float s)
        {
            if (aimed == null) return;
            Vector3 p = camera.WorldToScreenPoint(aimed.CentralPosition);
            if (p.z <= 0f) return;
            style.normal.textColor = Time.time >= nextWarp ? new Color(0.45f, 0.70f, 1f) : Color.gray;
            float metres = Vector3.Distance(camera.transform.position, aimed.CentralPosition);
            GUI.Label(new Rect(p.x - 150 * s, Screen.height - p.y - 26 * s, 300 * s, 52 * s), $"[   ]\n{metres:0} m", style);
        }

        internal override string Status() =>
            $"Voidclaw Mk {Arsenal.Mark}     Warp: {Wait(nextWarp)}" + (Arsenal.Mark == 3 ? $"     Singularity: {Wait(nextSingularity)}" : "")
            + (latchedId == 0 ? "" : "\nTearing  (right click to let go" + (Arsenal.Mark == 3 && Time.time >= nextSingularity ? ", F for a singularity)" : ")"));
    }
}
