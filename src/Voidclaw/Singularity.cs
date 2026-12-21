using CG.Game;
using CG.Game.Player;
using CG.Objects;
using CG.Space;
using Photon.Pun;
using UnityEngine;

namespace VoidMelee.Voidclaw
{
    /// <summary>
    /// A slow singularity. It grows, drags in friend and foe, and collapses. Every computer shows it and pulls its own player.
    /// The host moves and hurts ships.
    /// </summary>
    public class Singularity : MonoBehaviour
    {
        private const float Step = 0.1f;

        private float age, life, power, scale, nextStep, pendingHurt;
        private bool hungry;
        private Transform core, inner, outer;

        internal static void Open(Vector3 at, float power, bool eventHorizon)
        {
            var root = new GameObject("VoidMeleeSingularity");
            root.transform.position = at;
            var s = root.AddComponent<Singularity>();
            s.power = power;
            s.hungry = eventHorizon;
            s.scale = eventHorizon ? 1.5f : 1f;
            s.life = Plugin.SingularitySeconds.Value;
            s.core = Effects.Ball(at).transform;
            s.inner = Effects.Rings(at, Random.rotation).transform;
            s.outer = Effects.Rings(at, Random.rotation).transform;
            foreach (Transform part in new[] { s.core, s.inner, s.outer }) { part.SetParent(root.transform, true); part.localScale = Vector3.zero; }
        }

        private float Radius => Mathf.Lerp(4f, Plugin.SingularityRadius.Value * scale, age / life);
        private float Reach => Mathf.Lerp(200f, Plugin.SingularityReach.Value * scale, age / life);

        private void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            float radius = Radius;
            if (age >= life)
            {
                Effects.Blast(transform.position, radius * 2.5f);
                Destroy(gameObject);
                return;
            }
            core.localScale = Vector3.one * radius * 2f * (1f + 0.03f * Mathf.Sin(age * 9f));
            core.Rotate(new Vector3(20f, 45f, 0f) * dt, Space.Self);
            inner.localScale = Vector3.one * radius * 1.7f;
            inner.Rotate(new Vector3(10f, 0f, 160f) * dt, Space.Self);
            outer.localScale = Vector3.one * radius * 2.6f;
            outer.Rotate(new Vector3(0f, 14f, -90f) * dt, Space.Self);

            PullMe(dt, radius);
            if (!PhotonNetwork.IsMasterClient || Time.time < nextStep) return;
            nextStep = Time.time + Step;
            PullShips(radius);
        }

        private void PullMe(float dt, float radius)
        {
            LocalPlayer me = LocalPlayer.Instance;
            if (!Arsenal.InSpace(me)) return;
            Vector3 to = transform.position - me.transform.position;
            float distance = to.magnitude;
            if (distance > Reach || distance < 0.5f) return;
            me.AddForce(to / distance * (Mathf.Lerp(9f, 1.5f, distance / Reach) * dt), ForceMode.VelocityChange);
            if (distance > radius) return;
            pendingHurt += Plugin.SingularityCrewDamage.Value * dt;
            if (pendingHurt < 2f) return;
            me.ApplyRawDamage(pendingHurt, me);
            pendingHurt = 0f;
        }

        private void PullShips(float radius)
        {
            SpaceCraft ours = ClientGame.Current != null ? ClientGame.Current.PlayerShip : null;
            foreach (OrbitObject o in Targets.All())
            {
                if (!Targets.Alive(o) || !(o is SpaceCraft) || o is CarryableObject) continue;
                Vector3 to = transform.position - o.CentralPosition;
                float distance = to.magnitude;
                if (distance > Reach) continue;
                Vector3 direction = distance > 0.5f ? to / distance : Vector3.zero;
                float close = 1f - distance / Reach;
                bool inside = distance - Mathf.Max(0f, o.Radius) < radius;
                if (o == ours)
                {
                    // Your engines stay in charge. It only drags at them.
                    ours.Velocity += direction * (Mathf.Lerp(1f, 7f, close) * Step);
                    if (inside) ours.ApplyRawDamage(Plugin.SingularityShipDamage.Value * (hungry ? 4f : 1f) * Step, ours);
                    continue;
                }
                if (distance > radius * 0.5f) o.SetFixedDurationVelocity(direction * Mathf.Lerp(8f, 70f, close), Step * 3f);
                if (inside) o.ApplyRawDamage(Plugin.SingularityDamage.Value * power * Step, ours != null ? (OrbitObject)ours : o);
            }
        }
    }
}
