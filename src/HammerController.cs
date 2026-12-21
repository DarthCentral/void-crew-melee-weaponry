using CG.Game.Player;
using CG.Ship.Object;
using CG.Space;
using UnityEngine;
using VoidMelee.Model;
using VoidMelee.Voidclaw;

namespace VoidMelee
{
    /// <summary>Your own Siege Hammer: the punch, the lunge, the discharge and its shells.</summary>
    internal class HammerController : Weapon
    {
        private const float PunchHit = 0.31f, SlamHit = 2.46f, LungeSpeed = 450f, ShellsPerCrate = 16f;

        internal int Shells;
        private float nextPunch, busyUntil, punchAt, slamAt, lungeLeft;
        private Vector3 lungeDirection, lungePosition;
        private int discharging;

        internal static int Capacity(int mark) => Mathf.Max(1, (Relics.Has(Relic.OverpackedShells) ? (6 + mark) / 2 : 5 + mark) - (Relics.Has(Relic.BreachingCharge) ? 2 : 0));

        internal override byte EquipAnimation => (byte)HammerMode.Equip;
        internal override bool Moving => lungeLeft > 0f;

        internal override void Tick(LocalPlayer player, Camera camera, Buttons buttons)
        {
            Transform eye = camera.transform;
            if (punchAt > 0f && Time.time >= punchAt)
            {
                punchAt = 0f;
                ClawNet.ToHost(ClawOp.Punch, Arsenal.Mark, eye.position, eye.forward);
            }
            if (slamAt > 0f && Time.time >= slamAt)
            {
                slamAt = 0f;
                ClawNet.ToHost(ClawOp.Discharge, Arsenal.Mark, discharging, eye.position, eye.forward);
            }
            if (Time.time < busyUntil || lungeLeft > 0f) return;

            if (buttons.Middle)
            {
                if (Shells == 0) { Arsenal.Notice("No shells. Reload at a crate of heavy caliber."); return; }
                discharging = Shells;
                Shells = 0;
                slamAt = Time.time + SlamHit;
                Begin(player, HammerMode.Discharge);
            }
            else if (buttons.Right)
            {
                bool free = Relics.Has(Relic.BreachingCharge);
                if (Shells == 0 && !free) { Arsenal.Notice("No shells. Reload at a crate of heavy caliber."); return; }
                if (!free) Shells--;
                Begin(player, HammerMode.Launch);
                Lunge(player, eye.forward);
            }
            else if (buttons.LeftHeld && Time.time >= nextPunch)
            {
                nextPunch = Time.time + Plugin.PunchInterval.Value;
                punchAt = Time.time + PunchHit;
                Arsenal.Animate((byte)HammerMode.Punch);
                Relics.PayInBlood(player);
            }
        }

        private void Begin(LocalPlayer player, HammerMode mode)
        {
            busyUntil = Time.time + SiegeHammerPose.Duration(mode);
            Arsenal.Animate((byte)mode);
            Relics.PayInBlood(player);
        }

        internal override void Cancel(LocalPlayer player)
        {
            // A discharge that never landed gives its shells back
            if (slamAt > 0f) Shells = discharging;
            punchAt = slamAt = busyUntil = 0f;
            if (lungeLeft > 0f) EndLunge(player, false);
        }

        // ---- Lunge

        private void Lunge(LocalPlayer player, Vector3 direction)
        {
            lungeDirection = direction.normalized;
            lungePosition = player.transform.position;
            lungeLeft = Plugin.LungeDistance.Value * (Relics.Has(Relic.BreachingCharge) ? 1.5f : 1f);
            Body.Hold(player);
            ClawNet.ToHost(ClawOp.LungeBlast, Arsenal.Mark, lungePosition, -lungeDirection);
        }

        internal override void Late(LocalPlayer player)
        {
            if (lungeLeft <= 0f) return;
            float step = Mathf.Min(lungeLeft, LungeSpeed * Time.deltaTime);

            // Enemies first, so that hitting one counts as a hit and not as a wall
            foreach (OrbitObject o in Targets.All())
            {
                if (!Targets.Hostile(o, player)) continue;
                Vector3 to = Targets.Surface(o, lungePosition, out _) - lungePosition;
                if (to.magnitude > step + 6f || Vector3.Dot(to.normalized, lungeDirection) < 0.5f) continue;
                ClawNet.ToHost(ClawOp.LungeHit, Arsenal.Mark, o.ViewID, lungePosition, lungeDirection);
                EndLunge(player, false);
                return;
            }
            foreach (RaycastHit hit in Physics.RaycastAll(lungePosition, lungeDirection, step + 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!hit.collider.transform.IsChildOf(player.transform)) { EndLunge(player, false); return; }

            lungePosition += lungeDirection * step;
            lungeLeft -= step;
            player.Locomotion.SetPosition(lungePosition);
            if (lungeLeft <= 0.01f) EndLunge(player, true);
        }

        private void EndLunge(LocalPlayer player, bool drift)
        {
            lungeLeft = 0f;
            Body.LetGo(player);
            if (drift && player != null) player.AddForce(lungeDirection * 12f, ForceMode.VelocityChange);
        }

        // ---- Shells

        /// <summary>Loads from the crate you look at, or from the one you carry. False when there was nothing to do.</summary>
        internal bool Reload(LocalPlayer player, bool carriedToo)
        {
            if (Arsenal.Kind != Kind.SiegeHammer || player == null || Time.time < busyUntil) return false;
            int need = Capacity(Arsenal.Mark) - Shells;
            if (need <= 0) return false;
            var seen = player.RaycastHandler != null ? player.RaycastHandler.Current : null;
            AmmoContainer crate = seen != null ? seen.GetComponentInParent<AmmoContainer>() : null;
            if (crate == null && carriedToo) crate = player.Payload as AmmoContainer;
            if (crate == null || crate.ResourceType != ResourceType.BigAmmo)
            {
                if (carriedToo) Arsenal.Notice("Look at a crate of heavy caliber, or carry one");
                return false;
            }
            float each = Mathf.Max(0.01f, crate.MaxAmount.Value / ShellsPerCrate);
            int loaded = Mathf.Min(need, Mathf.FloorToInt(crate.Amount / each + 0.001f));
            if (loaded <= 0) { Arsenal.Notice("That crate is empty"); return false; }
            Shells += loaded;
            busyUntil = Time.time + SiegeHammerPose.Duration(HammerMode.Reload);
            ClawNet.ToAll(ClawOp.TakeAmmo, crate.ViewID, loaded * each);
            Arsenal.Animate((byte)HammerMode.Reload);
            Arsenal.Notice($"Loaded {loaded}. Shells: {Shells}/{Capacity(Arsenal.Mark)}");
            return true;
        }

        internal override string Status() =>
            $"Siege Hammer Mk {Arsenal.Mark}     Shells: {Shells}/{Capacity(Arsenal.Mark)}" + (Shells == 0 ? $"\nReload at a crate of heavy caliber ({Plugin.ReloadKey.Value} if you carry one)" : "");
    }
}
