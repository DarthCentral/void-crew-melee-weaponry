using CG.Space;
using CG.Space.SpaceObjects.Weapons;
using System.Collections.Generic;
using UnityEngine;

namespace VoidMelee.Voidclaw
{
    internal static class Targets
    {
        /// <summary>Copy of everything in the sector, because dealing damage can change the list.</summary>
        internal static List<OrbitObject> All()
        {
            GameSessionSector sector = GameSessionSectorManager.Instance != null ? GameSessionSectorManager.Instance.ActiveSector : null;
            return sector?.OrbitObjects != null ? new List<OrbitObject>(sector.OrbitObjects) : new List<OrbitObject>();
        }

        internal static bool Alive(OrbitObject o) => o != null && !o.IsBeingDestroyed && !o.DestroyRequested && o.HitPoints > 0f;

        internal static bool Hostile(OrbitObject o, OrbitObject me) => Alive(o) && o is SpaceCraft && !(o is IProjectile) && me.IsObjectFromEnemyFaction(o);

        /// <summary>The enemy closest to the crosshair. Distance only matters for the range limit.</summary>
        internal static OrbitObject MostAligned(OrbitObject me, Vector3 eye, Vector3 forward, float range, float maxAngle)
        {
            OrbitObject best = null;
            float bestAngle = maxAngle;
            foreach (OrbitObject o in All())
            {
                if (!Hostile(o, me)) continue;
                Vector3 to = o.CentralPosition - eye;
                if (to.magnitude > range) continue;
                float angle = Vector3.Angle(forward, to);
                if (angle < bestAngle) { bestAngle = angle; best = o; }
            }
            return best;
        }

        /// <summary>Point on the hull that faces the given position.</summary>
        internal static Vector3 Surface(OrbitObject target, Vector3 from, out Vector3 normal)
        {
            Vector3 centre = target.CentralPosition, to = centre - from;
            float distance = to.magnitude;
            Vector3 dir = distance > 0.01f ? to / distance : Vector3.forward;
            normal = -dir;
            Vector3 point = centre - dir * Mathf.Clamp(target.Radius, 1f, 40f);
            float nearest = float.MaxValue;
            Collider[] hull = target.CollidersArray;
            if (hull == null) return point;
            foreach (Collider c in hull)
                if (c != null && c.enabled && !c.isTrigger && c.Raycast(new Ray(from, dir), out RaycastHit hit, distance + 200f) && hit.distance < nearest)
                {
                    nearest = hit.distance;
                    point = hit.point;
                    normal = hit.normal;
                }
            return point;
        }
    }
}
