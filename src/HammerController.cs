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
        private const float PunchHit = 0.31f, SmashHit = 0.12f, Tap = 0.25f, SlamHit = 2.46f, LungeSpeed = 600f, ShellsPerCrate = 32f;

        internal int Shells;
        private float nextPunch, busyUntil, punchAt, slamAt, lungeLeft, nextLunge;
        private Vector3 lungeDirection, lungePosition;
        private int discharging, punchShells;
        private bool charging, windUp;
        private float chargeStart;
        private static float Speed => Marks.Speed(Arsenal.Mark);

        internal static int Capacity(int mark) => Mathf.Max(1, (Relics.Has(Relic.OverpackedShells) ? 6 + mark : 10 + 2 * mark) - (Relics.Has(Relic.BreachingCharge) ? 4 : 0));

        internal override byte EquipAnimation => (byte)HammerMode.Equip;
        internal override bool Moving => lungeLeft > 0f;

        internal override void Tick(LocalPlayer player, Camera camera, Buttons buttons)
        {
            Transform eye = camera.transform;
            if (punchAt > 0f && Time.time >= punchAt)
            {
                punchAt = 0f;
                ClawNet.ToHost(ClawOp.Punch, Arsenal.Mark, eye.position, eye.forward, punchShells);
            }
            if (slamAt > 0f && Time.time >= slamAt)
            {
                slamAt = 0f;
                ClawNet.ToHost(ClawOp.Discharge, Arsenal.Mark, discharging, eye.position, eye.forward);
            }
            // The lunge cuts through anything else the hammer is doing: a punch, a charge, a reload or a discharge
            if (buttons.Right && lungeLeft <= 0f && Time.time >= nextLunge) { TryLunge(player, eye); return; }
            if (charging) { Charge(player, buttons); return; }
            if (Time.time < busyUntil || lungeLeft > 0f) return;

            if (buttons.Middle)
            {
                if (Arsenal.Mark < 3) { Arsenal.Notice("Only a Mk 3 can discharge."); return; }
                if (Shells == 0) { Arsenal.Notice("No shells. Reload at an ammo crate."); return; }
                discharging = Shells;
                Shells = 0;
                slamAt = Time.time + SlamHit / Speed;
                Begin(player, HammerMode.Discharge);
            }
            else if (buttons.LeftHeld && Time.time >= nextPunch)
            {
                // With shells left, the punch waits until you let go: a tap is a normal one, holding on charges it
                if (Shells == 0 || Plugin.ChargeShells.Value < 1) { Punch(player); return; }
                charging = true;
                windUp = false;
                chargeStart = Time.time;
            }
        }

        private void TryLunge(LocalPlayer player, Transform eye)
        {
            bool free = Relics.Has(Relic.BreachingCharge);
            if (Shells == 0 && !free) { Arsenal.Notice("No shells. Reload at an ammo crate."); return; }
            charging = windUp = false; // A charge that was building keeps its shells
            if (!free) Shells--;
            nextLunge = Time.time + SiegeHammerPose.Duration(HammerMode.Launch) / Speed;
            Begin(player, HammerMode.Launch);
            Lunge(player, eye.forward);
        }

        private void Punch(LocalPlayer player)
        {
            punchShells = 0;
            nextPunch = Time.time + Plugin.PunchInterval.Value / Speed;
            punchAt = Time.time + PunchHit / Speed;
            Arsenal.Animate((byte)HammerMode.Punch);
            Relics.PayInBlood(player);
        }

        // ---- Charged punch

        private int Most => Mathf.Min(Shells, Plugin.ChargeShells.Value);
        private int Charged => Mathf.Clamp(Mathf.FloorToInt((Time.time - chargeStart - Tap) * Speed / Mathf.Max(0.05f, Plugin.ChargeSeconds.Value)), 0, Most);

        private void Charge(LocalPlayer player, Buttons buttons)
        {
            if (buttons.Blocked) { StopCharge(); return; } // A menu opened. The shells are kept.
            if (buttons.LeftDown)
            {
                if (windUp || Time.time < chargeStart + Tap) return;
                windUp = true;
                Arsenal.Animate((byte)HammerMode.Charge);
                return;
            }
            int shells = Charged;
            charging = false;
            if (shells == 0) { Punch(player); return; }
            Shells -= shells;
            punchShells = shells;
            punchAt = Time.time + SmashHit / Speed;
            Begin(player, HammerMode.Smash);
            nextPunch = Time.time + Plugin.PunchInterval.Value / Speed;
        }

        private void StopCharge()
        {
            if (!charging) return;
            charging = false;
            if (windUp) Arsenal.Animate((byte)HammerMode.Idle);
        }

        private void Begin(LocalPlayer player, HammerMode mode)
        {
            busyUntil = Time.time + SiegeHammerPose.Duration(mode) / Speed;
            Arsenal.Animate((byte)mode);
            Relics.PayInBlood(player);
        }

        internal override void Cancel(LocalPlayer player)
        {
            StopCharge();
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
            lungeLeft = Plugin.LungeDistance.Value * Marks.Range(Arsenal.Mark) * (Relics.Has(Relic.BreachingCharge) ? 1.5f : 1f);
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
            if (Arsenal.Kind != Kind.SiegeHammer || player == null || charging || Time.time < busyUntil) return false;
            int need = Capacity(Arsenal.Mark) - Shells;
            if (need <= 0) return false;
            var seen = player.RaycastHandler != null ? player.RaycastHandler.Current : null;
            ResourceContainer crate = seen != null ? seen.GetComponentInParent<ResourceContainer>() : null;
            if (crate == null && carriedToo) crate = player.Payload as ResourceContainer;
            if (crate == null || !IsAmmo(crate))
            {
                if (carriedToo) Arsenal.Notice("Look at an ammo crate, or carry one");
                return false;
            }
            float each = Mathf.Max(0.01f, crate.MaxAmount.Value / ShellsPerCrate);
            int loaded = Mathf.Min(need, Mathf.FloorToInt(crate.Amount / each + 0.001f));
            if (loaded <= 0) { Arsenal.Notice("That crate is empty"); return false; }
            Shells += loaded;
            busyUntil = Time.time + SiegeHammerPose.Duration(HammerMode.Reload) / Speed;
            ClawNet.ToAll(ClawOp.TakeAmmo, crate.ViewID, loaded * each);
            Arsenal.Animate((byte)HammerMode.Reload);
            Arsenal.Notice($"Loaded {loaded}. Shells: {Shells}/{Capacity(Arsenal.Mark)}");
            return true;
        }

        /// <summary>Every kind of ammo crate: heavy caliber, the Mk 1 to 3 crates, the other calibers and missiles. Not oxygen, fuel and the like.</summary>
        private static bool IsAmmo(ResourceContainer crate)
        {
            if (crate is AmmoContainer) return true;
            ResourceType type = crate.ResourceType;
            return type == ResourceType.SmallAmmo || type == ResourceType.MediumAmmo || type == ResourceType.BigAmmo || type == ResourceType.Missiles;
        }

        internal override string Status() => charging && windUp
            ? $"Siege Hammer Mk {Arsenal.Mark}     Charging: {Charged}/{Most} shells" + (Charged == Most ? "\nFull charge. Let go to punch!" : "") :
            $"Siege Hammer Mk {Arsenal.Mark}     Shells: {Shells}/{Capacity(Arsenal.Mark)}" + (Shells == 0 ? $"\nReload at an ammo crate ({Plugin.ReloadKey.Value} if you carry one)" : "");
    }
}
