using CG.Game;
using CG.Game.Player;
using CG.Space;
using UnityEngine;
using VoidMelee.Model;
using VoidMelee.Voidclaw;

namespace VoidMelee
{
    /// <summary>
    /// Your own Lifeweaver. It never attacks. Left click sends out a pulse that slowly fixes defects and minor hull breaches
    /// around you. It charges by itself; a full charge mends the hull damage that welding breaches cannot fix. Near your
    /// ship, its shields recharge faster. A Mk 3 can refill every shield and fix all hull damage at once. Works inside the ship.
    /// </summary>
    internal class LifeweaverController : Weapon
    {
        private const float MendHit = 0.35f, BulwarkHit = 0.75f, PulseHit = 0.18f;

        private float charge, nextPulse, nextMend, nextBulwark, busyUntil, mendAt, bulwarkAt, pulseAt, nextBoost;
        private static float Speed => Marks.Speed(Arsenal.Mark);
        private static float MendReach => Plugin.MendRange.Value * Marks.Range(Arsenal.Mark);
        internal static float PulseRadius(int mark) => Plugin.PulseRadius.Value * Marks.Range(mark);

        internal override byte EquipAnimation => (byte)LifeMode.Equip;

        private void Gain(float amount)
        {
            bool wasFull = charge >= 1f;
            charge = Mathf.Min(1f, charge + amount);
            if (!wasFull && charge >= 1f && Arsenal.Kind == Kind.Lifeweaver) Arsenal.Notice("Lifeweaver charged: look at your ship and right click to mend it");
        }

        private static SpaceCraft Ship => ClientGame.Current != null ? ClientGame.Current.PlayerShip : null;

        internal override void Tick(LocalPlayer player, Camera camera, Buttons buttons)
        {
            Transform eye = camera.transform;
            if (pulseAt > 0f && Time.time >= pulseAt)
            {
                pulseAt = 0f;
                Vector3 at = player.transform.position;
                ClawNet.ToHost(ClawOp.MendPulse, Arsenal.Mark, at);
                ClawNet.ToAll(ClawOp.PulseEffect, eye.position + eye.forward * 0.7f - eye.up * 0.2f, PulseRadius(Arsenal.Mark));
            }
            if (mendAt > 0f && Time.time >= mendAt)
            {
                mendAt = 0f;
                SpaceCraft ship = Ship;
                if (ship != null)
                {
                    ClawNet.ToHost(ClawOp.Mend, Arsenal.Mark);
                    ClawNet.ToAll(ClawOp.MendEffect, eye.position + eye.forward * 0.8f - eye.up * 0.2f, ship.CentralPosition, Plugin.MendSeconds.Value);
                }
            }
            if (bulwarkAt > 0f && Time.time >= bulwarkAt)
            {
                bulwarkAt = 0f;
                SpaceCraft ship = Ship;
                if (ship != null)
                {
                    ClawNet.ToHost(ClawOp.Bulwark, Arsenal.Mark);
                    ClawNet.ToAll(ClawOp.BulwarkEffect, ship.CentralPosition, Mathf.Max(40f, ship.Radius * 1.4f));
                }
            }
            if (Time.time < busyUntil) return;

            if (buttons.Middle && Arsenal.Mark == 3)
            {
                if (Time.time < nextBulwark) Arsenal.Notice($"Bulwark is ready in {nextBulwark - Time.time:0} s");
                else if (Ship == null) Arsenal.Notice("No ship to protect");
                else
                {
                    nextBulwark = Time.time + Plugin.BulwarkCooldown.Value;
                    bulwarkAt = Time.time + BulwarkHit / Speed;
                    Begin(player, LifeMode.Bulwark);
                }
            }
            else if (buttons.Right)
            {
                SpaceCraft ship = Ship;
                if (charge < 1f) Arsenal.Notice($"Not charged yet ({charge:0%}). It charges by itself");
                else if (Time.time < nextMend) Arsenal.Notice($"Mend is ready in {nextMend - Time.time:0} s");
                else if (ship == null || !LookingAt(eye, ship)) Arsenal.Notice("Look at your ship to mend it");
                else
                {
                    charge = 0f;
                    nextMend = Time.time + Plugin.MendCooldown.Value * Marks.Cooldown(Arsenal.Mark);
                    mendAt = Time.time + MendHit / Speed;
                    Begin(player, LifeMode.Mend);
                }
            }
            else if (buttons.LeftHeld && Time.time >= nextPulse)
            {
                // Hold it down to keep pulsing
                nextPulse = Time.time + Plugin.PulseInterval.Value / Speed;
                pulseAt = Time.time + PulseHit / Speed;
                Arsenal.Animate((byte)LifeMode.Pulse);
                Relics.PayInBlood(player);
            }
        }

        /// <summary>The host tells you what your pulse reached.</summary>
        internal void Report(int near, int done)
        {
            if (Arsenal.Kind != Kind.Lifeweaver) return;
            if (done > 0) Arsenal.Notice(done == 1 ? "Repaired one" : $"Repaired {done}");
            else if (near > 0) Arsenal.Notice(near == 1 ? "Repairing 1 thing nearby. Keep pulsing" : $"Repairing {near} things nearby. Keep pulsing");
            else Arsenal.Notice("Nothing to repair nearby. The pulse fixes defects and minor hull breaches");
        }

        /// <summary>Every game fixes the same defect: the one nearest to where the host found it.</summary>
        internal static void FixDefectAt(Vector3 at)
        {
            SpaceCraft ship = Ship;
            if (ship == null) return;
            Gameplay.Defects.Defect best = null;
            float closest = 2f;
            foreach (Gameplay.Defects.Defect d in ship.GetComponentsInChildren<Gameplay.Defects.Defect>(true))
            {
                if (d == null || !d.IsActive) continue;
                float distance = Vector3.Distance(d.transform.position, at);
                if (distance < closest) { closest = distance; best = d; }
            }
            if (best != null) best.SetDefectStage(-1);
        }

        /// <summary>Your ship is close enough and near the middle of your view.</summary>
        private static bool LookingAt(Transform eye, SpaceCraft ship)
        {
            Vector3 to = ship.CentralPosition - eye.position;
            float distance = to.magnitude;
            if (distance > MendReach + ship.Radius) return false;
            if (distance < ship.Radius + 5f) return true; // Right next to it, it fills your view anyway
            float wide = Mathf.Max(25f, Mathf.Atan2(ship.Radius, distance) * Mathf.Rad2Deg);
            return Vector3.Angle(eye.forward, to) < wide;
        }

        /// <summary>
        /// While it is equipped it charges by itself, inside the ship too. Near your ship its shields recharge faster:
        /// sent once a second.
        /// </summary>
        internal override void Always(LocalPlayer player)
        {
            if (Arsenal.Kind != Kind.Lifeweaver) return;
            if (charge < 1f && player != null && !player.IsDead) Gain(Time.deltaTime / Mathf.Max(1f, Plugin.PassiveCharge.Value * Marks.Cooldown(Arsenal.Mark)));
            if (!Arsenal.Active || Time.time < nextBoost) return;
            nextBoost = Time.time + 1f;
            SpaceCraft ship = Ship;
            if (ship == null || player == null) return;
            if (Vector3.Distance(player.transform.position, ship.CentralPosition) > Plugin.ShieldBoostRange.Value * Marks.Range(Arsenal.Mark) + ship.Radius) return;
            ClawNet.ToHost(ClawOp.ShieldBoost, Arsenal.Mark, 1f);
        }

        private void Begin(LocalPlayer player, LifeMode mode)
        {
            busyUntil = Time.time + LifeweaverPose.Duration(mode) / Speed;
            Arsenal.Animate((byte)mode);
            Relics.PayInBlood(player);
        }

        internal override void Cancel(LocalPlayer player) { mendAt = bulwarkAt = pulseAt = busyUntil = 0f; }

        internal override void Draw(Camera camera, GUIStyle style, float s)
        {
            SpaceCraft ship = Ship;
            if (charge < 1f || Time.time < nextMend || ship == null) return;
            Vector3 p = camera.WorldToScreenPoint(ship.CentralPosition);
            if (p.z <= 0f) return;
            style.normal.textColor = LookingAt(camera.transform, ship) ? new Color(0.45f, 1f, 0.6f) : new Color(0.45f, 1f, 0.6f, 0.45f);
            GUI.Label(new Rect(p.x - 150 * s, Screen.height - p.y - 26 * s, 300 * s, 52 * s), "[ + ]\nmend", style);
        }

        internal override string Status() =>
            $"Lifeweaver Mk {Arsenal.Mark}     Charge: {charge:0%}     Mend: {Wait(nextMend)}" + (Arsenal.Mark == 3 ? $"     Bulwark: {Wait(nextBulwark)}" : "")
            + "\nLeft click: repair pulse";
    }
}
