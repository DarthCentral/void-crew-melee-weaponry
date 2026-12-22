using CG.Game;
using CG.Game.Scenarios;
using CG.Objects;
using CG.Ship.Modules;
using CG.Space;
using Gameplay.Damage;
using Gameplay.NPC.AI;
using Photon.Pun;
using System;
using System.Collections.Generic;
using UnityEngine;
using CrewMember = CG.Game.Player.Player;

namespace VoidMelee.Voidclaw
{
    /// <summary>Runs on the host for every weapon: deals damage, disables ships, makes items and unlocks blueprints.</summary>
    public class ClawHost : MonoBehaviour
    {
        private const float SlashReach = 14f, TearTick = 0.2f, DrainTime = 8f;

        internal static ClawHost Instance;

        private class Stunned { public OrbitObject Ship; public List<NpcAI> Brains; public float Until, NextHold; }
        private class Drained { public float Total, Left; }
        private class Impaled { public OrbitObject Ship; public int Actor; public float Damage, Range, Until, Next; }

        private readonly Dictionary<int, Stunned> stunned = new Dictionary<int, Stunned>();
        private readonly Dictionary<int, Drained> drained = new Dictionary<int, Drained>();
        private readonly Dictionary<int, Impaled> impaled = new Dictionary<int, Impaled>();
        private readonly Dictionary<int, int> servos = new Dictionary<int, int>();
        private readonly HashSet<GUIDUnion> known = new HashSet<GUIDUnion>(), unlocked = new HashSet<GUIDUnion>();
        private ClientGame session;
        private FabricatorModule fabricator;
        private DamageType energy, kinetic;
        private float nextUnlockCheck;
        private bool loggedUnlockError, loggedStockError, stocked;
        private object stockedShip;
        private float stockAt;
        private static readonly System.Reflection.MethodInfo insert = HarmonyLib.AccessTools.Method(typeof(CG.Ship.Hull.CarryablesSocket), "TryInsertCarryable");

        private void Awake() => Instance = this;

        private static CrewMember Crew(int actor) => ClientGame.Current != null ? ClientGame.Current.GetPlayerCharacterByActorNumber(actor) : null;

        private static float Reach(object mark) => Marks.Range((int)mark);
        private static int Index(object mark) => Mathf.Clamp((int)mark, 1, 3) - 1;

        internal void Receive(ClawOp op, object[] a, Photon.Realtime.Player sender)
        {
            int actor = sender.ActorNumber;
            if (op == ClawOp.Return) { MakeItem(actor, (Kind)(byte)a[1], (int)a[2], (Vector3)a[3]); return; }
            if (op == ClawOp.LearnImplant) { known.Add(Items.Guid((Implant)(byte)a[1])); return; }
            CrewMember wielder = Crew(actor);
            if (wielder == null) return;
            float claw = Power(actor, Kind.Voidclaw), sword = Power(actor, Kind.Thunderbringer), hammer = Power(actor, Kind.SiegeHammer);
            switch (op)
            {
                // ---- Voidclaw
                case ClawOp.Latch: Drain(Find((int)a[1])); break;
                case ClawOp.Unlatch: drained.Remove((int)a[1]); break;
                case ClawOp.Tear:
                {
                    int id = (int)a[1];
                    OrbitObject target = Find(id);
                    if (target == null) return;
                    // Climbs from 1x to 3x over 20 seconds
                    float ramp = 1f + 2f * Mathf.Clamp01((float)a[3] / 20f);
                    float damage = Plugin.TearDamage[Index(a[2])].Value * ramp * TearTick;
                    Drain(target); // Shields stay down for as long as you hold on
                    if (drained.TryGetValue(id, out Drained shield) && shield.Left > 0f)
                    {
                        float part = Mathf.Min(shield.Left, shield.Total * TearTick / DrainTime);
                        shield.Left -= part;
                        damage += part;
                    }
                    Hit(target, wielder, damage * claw, target.CentralPosition, Energy());
                    break;
                }
                case ClawOp.Slash:
                    foreach ((OrbitObject o, Vector3 point) in Cone(wielder, (Vector3)a[2], (Vector3)a[3], SlashReach * Reach(a[1]), 60f))
                        Hit(o, wielder, Plugin.TearDamage[Index(a[1])].Value * 0.8f * claw, point, Energy());
                    break;
                case ClawOp.Blast: Blast(wielder, Index(a[1]), (Vector3)a[2], claw); break;
                case ClawOp.Singularity:
                {
                    OrbitObject target = Find((int)a[1]);
                    if (target == null) return;
                    drained.Remove((int)a[1]);
                    ClawNet.ToAll(ClawOp.SingularityEffect, target.CentralPosition, claw, Relics.Has(Relic.EventHorizon));
                    break;
                }

                // ---- Thunderbringer: always half energy and half kinetic
                case ClawOp.SwordSlash:
                {
                    float damage = Plugin.SlashDamage[Index(a[1])].Value * sword;
                    var struck = new HashSet<int>(); // One slash never chains to the same enemy twice
                    foreach ((OrbitObject o, Vector3 point) in Cone(wielder, (Vector3)a[2], (Vector3)a[3], SlashReach * Reach(a[1]), 60f))
                    {
                        struck.Add(o.ViewID);
                        Shock(o, wielder, damage, point);
                        if (UnityEngine.Random.value < Plugin.ChainChance.Value * (Relics.Has(Relic.ForkedLightning) ? 2f : 1f)) Chain(wielder, point, damage * Plugin.ChainShare.Value, Plugin.ChainRange.Value * Reach(a[1]), struck);
                    }
                    break;
                }
                case ClawOp.Impale:
                {
                    (OrbitObject o, Vector3 point) = Nearest(Cone(wielder, (Vector3)a[2], (Vector3)a[3], (SlashReach + 8f) * Reach(a[1]), 50f), (Vector3)a[2]);
                    if (o == null) return;
                    float slash = Plugin.SlashDamage[Index(a[1])].Value * sword, seconds = Plugin.ImpaleSeconds.Value;
                    bool rod = Relics.Has(Relic.GroundingRod);
                    if (rod) seconds *= 2f / 3f;
                    ClawNet.ToAll(ClawOp.StormEffect, (Vector3)a[2], new[] { point });
                    Shock(o, wielder, slash * 6f, point);
                    if (!Targets.Alive(o)) return;
                    Disable(o, seconds);
                    ClawNet.ToAll(ClawOp.Impaled, o.ViewID, seconds);
                    if (rod || Index(a[1]) == 2) impaled[o.ViewID] = new Impaled { Ship = o, Actor = actor, Damage = slash * Plugin.DischargeShare.Value, Range = Plugin.ChainRange.Value * Reach(a[1]), Until = Time.time + seconds, Next = Time.time + Wait() };
                    break;
                }
                case ClawOp.Storm: Storm(wielder, (Vector3)a[2], sword); break;

                // ---- Lifeweaver
                case ClawOp.MendPulse: Pulse(actor, Index(a[1]), (Vector3)a[2]); break;
                case ClawOp.Mend: StartMend(Index(a[1])); break;
                case ClawOp.ShieldBoost: FillShields(Plugin.ShieldBoost.Value * (1f + 0.25f * Index(a[1])) * Mathf.Clamp((float)a[2], 0f, 2f)); break;
                case ClawOp.Bulwark: if (Index(a[1]) == 2) { FillShields(1f); FullRepair(); } break;

                // ---- Siege Hammer
                case ClawOp.Punch: Punch(wielder, Index(a[1]), (Vector3)a[2], (Vector3)a[3], hammer, Mathf.Clamp((int)a[4], 0, 8)); break;
                case ClawOp.LungeBlast:
                    foreach ((OrbitObject o, Vector3 point) in Cone(wielder, (Vector3)a[2], (Vector3)a[3], 90f * Reach(a[1]), 40f))
                        Hit(o, wielder, Plugin.PunchDamage[Index(a[1])].Value * hammer, point, Kinetic());
                    ClawNet.ToAll(ClawOp.ShockEffect, (Vector3)a[2], (Vector3)a[3], 25f);
                    break;
                case ClawOp.LungeHit:
                {
                    OrbitObject target = Find((int)a[2]);
                    if (target == null) return;
                    Hit(target, wielder, Plugin.PunchDamage[Index(a[1])].Value * 1.2f * hammer, (Vector3)a[3], Kinetic());
                    ClawNet.ToAll(ClawOp.ShockEffect, (Vector3)a[3], (Vector3)a[4], 30f);
                    break;
                }
                case ClawOp.Discharge: Discharge(wielder, Index(a[1]), Mathf.Clamp((int)a[2], 0, 8), (Vector3)a[3], ((Vector3)a[4]).normalized, hammer); break;
            }
        }

        private float Power(int actor, Kind kind) => (1f + 0.15f * (servos.TryGetValue(actor, out int count) ? count : 0)) * Relics.Damage(kind);

        /// <summary>Kept on every computer, so that a new host already knows it.</summary>
        internal void Wields(int actor, Kind kind, int mark, int servoCount)
        {
            servos[actor] = Mathf.Clamp(servoCount, 0, Implants.Most);
            // Finding any mark unlocks it, everything below it and the next one up
            if (kind != Kind.None) for (int m = 1; m <= Mathf.Min(3, mark + 1); m++) known.Add(Items.Guid(kind, m));
        }

        private static OrbitObject Find(int viewId)
        {
            PhotonView view = PhotonView.Find(viewId);
            OrbitObject found = view != null ? view.GetComponent<OrbitObject>() : null;
            return Targets.Alive(found) ? found : null;
        }

        /// <summary>
        /// What the game's SpawnCarryable does. That one fails after making the item when there is no sector yet,
        /// which used to leave a copy behind while you kept the weapon.
        /// </summary>
        internal static OrbitObject Spawn(GUIDUnion guid, Vector3 at, Quaternion turn)
        {
            var made = CG.Network.ObjectFactory.InstantiateSpaceObjectByGUID(guid, at, turn, null) as OrbitObject;
            GameSessionSector sector = GameSessionManager.ActiveSector;
            if (made != null && sector != null) sector.AddOrbitObject(made, true);
            return made;
        }

        private static void MakeItem(int actor, Kind kind, int mark, Vector3 at)
        {
            int made = -1;
            try
            {
                OrbitObject item = Spawn(Items.Guid(kind, Mathf.Clamp(mark, 1, 3)), at, Quaternion.identity);
                if (item != null) made = item.ViewID;
            }
            catch (Exception e) { Plugin.Log.LogError("Could not turn a weapon back into an item: " + e); }
            ClawNet.ToAll(ClawOp.Returned, actor, made);
        }

        // ---- Damage

        private DamageType Type(ref DamageType cached, string name)
        {
            if (cached != null) return cached;
            DamageTypesTable table = DamageTypesTable.Instance;
            cached = table.DamageTypes.Find(d => d != null && d.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) ?? table.defaultDamageType;
            Plugin.Log.LogInfo($"Damage type for {name}: {cached.name}");
            return cached;
        }

        private DamageType Energy() => Type(ref energy, "energy");
        private DamageType Kinetic() => Type(ref kinetic, "kinetic");

        private static OrbitObject Source(OrbitObject target, CrewMember wielder)
        {
            // Credited to the ship, like every other weapon, unless the ship itself is being hit.
            OrbitObject ship = ClientGame.Current != null ? ClientGame.Current.PlayerShip : null;
            return ship == null || ship == target ? wielder : ship;
        }

        private static void Hit(OrbitObject target, CrewMember wielder, float damage, Vector3 point, DamageType type, bool friendly = false) =>
            target.ApplyHitDamage(damage, Source(target, wielder), type, point, Quaternion.identity, friendly);

        private void Shock(OrbitObject target, CrewMember wielder, float damage, Vector3 point)
        {
            Hit(target, wielder, damage * 0.5f, point, Energy());
            if (Targets.Alive(target)) Hit(target, wielder, damage * 0.5f, point, Kinetic());
        }

        private static List<(OrbitObject, Vector3)> Cone(CrewMember wielder, Vector3 eye, Vector3 forward, float reach, float angle)
        {
            var found = new List<(OrbitObject, Vector3)>();
            foreach (OrbitObject o in Targets.All())
            {
                if (!Targets.Hostile(o, wielder)) continue;
                Vector3 point = Targets.Surface(o, eye, out _), to = point - eye;
                if (to.magnitude <= reach && (to.magnitude < 2f || Vector3.Angle(forward, to) < angle || Vector3.Angle(forward, o.CentralPosition - eye) < angle)) found.Add((o, point));
            }
            return found;
        }

        private static (OrbitObject, Vector3) Nearest(List<(OrbitObject, Vector3)> found, Vector3 to)
        {
            (OrbitObject, Vector3) best = (null, Vector3.zero);
            float nearest = float.MaxValue;
            foreach ((OrbitObject o, Vector3 point) in found)
            {
                float distance = Vector3.Distance(point, to);
                if (distance < nearest) { nearest = distance; best = (o, point); }
            }
            return best;
        }

        /// <summary>Empties every shield of a ship and stores the amount, to be dealt as damage while you hold on.</summary>
        private void Drain(OrbitObject target)
        {
            if (target == null) return;
            foreach (CG.Space.Shield shield in target.GetComponentsInChildren<CG.Space.Shield>())
            {
                float left = shield.HitPoints;
                if (shield.IsDestroyed || left <= 0f) continue;
                shield.ApplyRawDamage(left, Source(target, null) ?? target);
                if (!drained.TryGetValue(target.ViewID, out Drained store)) drained[target.ViewID] = store = new Drained();
                store.Total += left;
                store.Left += left;
            }
        }

        private void Blast(CrewMember wielder, int index, Vector3 centre, float power)
        {
            float radius = Plugin.BlastRadius.Value * Marks.Range(index + 1);
            ClawNet.ToAll(ClawOp.BlastEffect, centre, radius);
            foreach (OrbitObject o in Targets.All())
            {
                if (!Targets.Alive(o) || o == wielder || o is CarryableObject) continue;
                bool crew = o is CrewMember, friendly = !Targets.Hostile(o, wielder);
                if (!crew && !(o is SpaceCraft)) continue;
                if (friendly && !Plugin.BlastHurtsCrew.Value) continue;
                float distance = Mathf.Max(0f, Vector3.Distance(centre, o.CentralPosition) - (crew ? 0f : Mathf.Max(0f, o.Radius)));
                if (distance > radius) continue;
                float damage = Plugin.BlastDamage[index].Value * (1f - 0.6f * distance / radius) * (friendly ? 1f : power);
                // People have far less health than ships
                Hit(o, wielder, crew ? damage * 0.25f : damage, o.CentralPosition, Energy(), friendly);
            }
        }

        private void Storm(CrewMember wielder, Vector3 from, float power)
        {
            float range = Plugin.StormRange.Value;
            var ends = new List<Vector3>();
            foreach (OrbitObject o in Targets.All())
            {
                if (!Targets.Hostile(o, wielder)) continue;
                Vector3 at = o.CentralPosition;
                if (Vector3.Distance(from, at) > range) continue;
                if (ends.Count < 60) ends.Add(at);
                if (o is Drone || o is Swarm) o.ApplyRawDamage(o.HitPoints + o.MaxHitPointsValue, Source(o, wielder)); // Swarms are wiped out
                else Shock(o, wielder, Plugin.StormDamage.Value * power, at);
            }
            if (ends.Count > 0) ClawNet.ToAll(ClawOp.StormEffect, from, ends.ToArray());
        }

        /// <summary>Lightning that jumps from enemy to enemy, always to the nearest one that it has not struck yet.</summary>
        private void Chain(CrewMember wielder, Vector3 from, float damage, float range, HashSet<int> struck)
        {
            var path = new List<Vector3> { from };
            int jumps = Plugin.ChainJumps.Value + (Relics.Has(Relic.ForkedLightning) ? 2 : 0);
            for (int jump = 0; jump < jumps; jump++)
            {
                List<(OrbitObject, Vector3)> near = Near(wielder, from, range, struck);
                if (near.Count == 0) break;
                (OrbitObject next, Vector3 point) = Nearest(near, from);
                struck.Add(next.ViewID);
                path.Add(point);
                Shock(next, wielder, damage, point);
                damage *= 0.8f;
                from = point;
            }
            if (path.Count > 1) ClawNet.ToAll(ClawOp.ChainEffect, (object)path.ToArray());
        }

        /// <summary>Enemies that lightning from here can reach, and where it would strike them.</summary>
        private static List<(OrbitObject, Vector3)> Near(CrewMember wielder, Vector3 from, float range, HashSet<int> skip)
        {
            var found = new List<(OrbitObject, Vector3)>();
            foreach (OrbitObject o in Targets.All())
            {
                if (!Targets.Hostile(o, wielder) || skip.Contains(o.ViewID)) continue;
                Vector3 point = Targets.Surface(o, from, out _);
                if (Vector3.Distance(from, point) <= range) found.Add((o, point));
            }
            return found;
        }

        private static float Wait() => Mathf.Max(0.25f, Plugin.DischargeInterval.Value * (Relics.Has(Relic.GroundingRod) ? 0.6f : 1f));

        /// <summary>A ship impaled by a Mk 3 keeps discharging, into itself and into the enemies closest to it.</summary>
        private void Crackle()
        {
            foreach (int id in new List<int>(impaled.Keys))
            {
                Impaled hurt = impaled[id];
                if (!Targets.Alive(hurt.Ship) || Time.time >= hurt.Until) { impaled.Remove(id); continue; }
                if (Time.time < hurt.Next) continue;
                hurt.Next = Time.time + Wait();
                CrewMember wielder = Crew(hurt.Actor);
                if (wielder == null) { impaled.Remove(id); continue; }
                Vector3 centre = hurt.Ship.CentralPosition;
                var ends = new List<Vector3>();
                for (int i = 0; i < 2; i++) ends.Add(centre + UnityEngine.Random.onUnitSphere * Mathf.Clamp(hurt.Ship.Radius * 1.5f, 5f, 80f));
                List<(OrbitObject, Vector3)> near = Near(wielder, centre, hurt.Range, new HashSet<int> { id });
                for (int i = 0; i < 3 && near.Count > 0; i++)
                {
                    (OrbitObject o, Vector3 point) = Nearest(near, centre);
                    near.RemoveAll(n => n.Item1 == o);
                    ends.Add(point);
                    Shock(o, wielder, hurt.Damage * 0.5f, point);
                }
                Shock(hurt.Ship, wielder, hurt.Damage, centre);
                ClawNet.ToAll(ClawOp.StormEffect, centre, ends.ToArray());
            }
        }

        // ---- Siege Hammer

        /// <summary>Shoves a ship. Bigger ones move less.</summary>
        private static void Push(OrbitObject o, Vector3 direction, float speed) =>
            o.SetFixedDurationVelocity(direction.normalized * speed * Mathf.Clamp(15f / Mathf.Max(1f, o.Radius), 0.1f, 1.5f), 0.7f);

        /// <summary>The shockwave is a cone in front of you. Every shell of a charged punch adds damage and makes it longer and stronger.</summary>
        private void Punch(CrewMember wielder, int index, Vector3 eye, Vector3 forward, float power, int shells)
        {
            float damage = Plugin.PunchDamage[index].Value * power * (1f + Plugin.ChargePower.Value * shells), reach = Marks.Range(index + 1), length = Plugin.ShockwaveLength.Value * reach * (1f + 0.75f * shells), angle = Plugin.ConeAngle.Value;
            float share = shells > 0 ? 0.6f : 0.3f;
            (OrbitObject struck, Vector3 point) = Nearest(Cone(wielder, eye, forward, (SlashReach + 4f * shells) * reach, 55f), eye);
            ClawNet.ToAll(ClawOp.ConeEffect, eye + forward, forward, length, angle);
            if (struck != null) { Hit(struck, wielder, damage, point, Kinetic()); }
            foreach ((OrbitObject o, Vector3 at) in Cone(wielder, eye, forward, length, angle))
            {
                if (o != struck) Hit(o, wielder, damage * share * (1f - 0.5f * Vector3.Distance(eye, at) / length), at, Kinetic());
                if (Targets.Alive(o)) Push(o, o.CentralPosition - eye, 60f + 30f * shells);
            }
        }

        private void Discharge(CrewMember wielder, int index, int shells, Vector3 eye, Vector3 forward, float power)
        {
            if (shells == 0 || index < 2) return; // Mk 3 only
            float each = Plugin.DischargeDamage.Value * power, total = each * shells, reach = Marks.Range(index + 1), length = Plugin.ShrapnelRange.Value * reach, angle = Plugin.ConeAngle.Value + 8f; // A little wider than a punch
            (OrbitObject struck, Vector3 point) = Nearest(Cone(wielder, eye, forward, (SlashReach + 16f) * reach, 55f), eye);
            ClawNet.ToAll(ClawOp.ConeEffect, eye + forward, forward, length, angle);
            ClawNet.ToAll(ClawOp.ShrapnelEffect, eye + forward, forward, length, angle);
            if (struck != null)
            {
                float seconds = Plugin.ShatterSeconds.Value;
                Disable(struck, seconds);
                ClawNet.ToAll(ClawOp.Shatter, struck.ViewID, seconds);
                Hit(struck, wielder, total, point, Kinetic());
            }
            foreach ((OrbitObject o, Vector3 at) in Cone(wielder, eye, forward, length, angle))
            {
                if (o == struck) continue;
                Hit(o, wielder, total * 0.6f * (1f - 0.6f * Vector3.Distance(eye, at) / length), at, Kinetic());
                if (Targets.Alive(o)) Push(o, forward, 120f);
            }
        }

        // ---- Shutting ships down

        /// <summary>Stops a ship's movement and weapons. Its brain runs both.</summary>
        private void Disable(OrbitObject ship, float seconds)
        {
            if (stunned.TryGetValue(ship.ViewID, out Stunned old)) { old.Until = Mathf.Max(old.Until, Time.time + seconds); return; }
            var brains = new List<NpcAI>();
            foreach (NpcAI brain in ship.GetComponentsInChildren<NpcAI>())
                if (brain.enabled) { brain.enabled = false; brains.Add(brain); }
            stunned[ship.ViewID] = new Stunned { Ship = ship, Brains = brains, Until = Time.time + seconds };
        }

        private void LateUpdate()
        {
            if (session != ClientGame.Current)
            {
                session = ClientGame.Current;
                stunned.Clear();
                drained.Clear();
                impaled.Clear();
                servos.Clear();
                known.Clear();
                unlocked.Clear();
                fabricator = null;
                stockedShip = null;
            }
            if (!PhotonNetwork.IsMasterClient) { stunned.Clear(); impaled.Clear(); return; }
            if (Time.time < mendUntil)
            {
                try { MendTick(Time.deltaTime); }
                catch (Exception e)
                {
                    mendUntil = 0f;
                    if (!loggedMendError) Plugin.Log.LogError("Could not mend the hull: " + e);
                    loggedMendError = true;
                }
            }
            if (impaled.Count > 0)
            {
                try { Crackle(); }
                catch (Exception e) { impaled.Clear(); Plugin.Log.LogError("An impaled ship could not discharge: " + e); }
            }
            if (stunned.Count > 0)
                foreach (int id in new List<int>(stunned.Keys))
                {
                    Stunned s = stunned[id];
                    bool alive = Targets.Alive(s.Ship);
                    if (alive && Time.time < s.Until)
                    {
                        if (Time.time < s.NextHold) continue;
                        s.NextHold = Time.time + 0.5f;
                        s.Ship.SetFixedDurationVelocity(Vector3.zero, 0.6f);
                        continue;
                    }
                    foreach (NpcAI brain in s.Brains) if (alive && brain != null) brain.enabled = true;
                    stunned.Remove(id);
                }
            if (Time.time < nextUnlockCheck) return;
            nextUnlockCheck = Time.time + 1f;
            try { Stock(); }
            catch (Exception e)
            {
                if (!loggedStockError) Plugin.Log.LogError("Could not put the Mk III weapons in the shelf: " + e);
                loggedStockError = true;
            }
            try { Unlock(); }
            catch (Exception e)
            {
                if (!loggedUnlockError) Plugin.Log.LogError("Could not unlock a blueprint: " + e);
                loggedUnlockError = true;
            }
        }

        // ---- Healing the ship

        private static readonly System.Reflection.MethodInfo repairable = HarmonyLib.AccessTools.Method(typeof(CG.Ship.Repair.HullDamageController), "GetRepairableAmount");
        private static readonly System.Reflection.FieldInfo shieldList = HarmonyLib.AccessTools.Field(typeof(CG.Ship.Shield.ShieldSystem), "_shields");
        private static readonly System.Reflection.MethodInfo shieldState = HarmonyLib.AccessTools.Method(typeof(CG.Ship.Shield.ShieldDamagable), "UpdateShieldState");
        private float mendPerSecond, mendUntil;
        private bool loggedMendError;

        private static SpaceCraft OurShip => ClientGame.Current != null ? ClientGame.Current.PlayerShip : null;

        /// <summary>Spreads one mend over a few seconds. Mends that overlap add up.</summary>
        private void StartMend(int index)
        {
            SpaceCraft ship = OurShip;
            if (ship == null) return;
            float seconds = Mathf.Max(0.5f, Plugin.MendSeconds.Value);
            float left = Time.time < mendUntil ? mendPerSecond * (mendUntil - Time.time) : 0f;
            mendPerSecond = (left + Plugin.MendHeal[index].Value * ship.MaxHitPoints.Value) / seconds;
            mendUntil = Time.time + seconds;
        }

        /// <summary>
        /// Raises the hull, but never into the share that welding breaches gives back. Breaches still need the welder,
        /// so the Lifeweaver heals what the crew could not.
        /// </summary>
        private void MendTick(float dt)
        {
            SpaceCraft ship = OurShip;
            if (ship == null) { mendUntil = 0f; return; }
            float cap = ship.MaxHitPoints.Value;
            var hull = ship.GetComponentInChildren<CG.Ship.Repair.HullDamageController>();
            if (hull != null && repairable != null) cap -= (float)repairable.Invoke(hull, null);
            if (ship.HitPoints < cap) ship.HitPoints = Mathf.Min(cap, ship.HitPoints + mendPerSecond * dt);
        }

        /// <summary>Adds a share of every working shield's strength, the way the game's own recharge does.</summary>
        private static void FillShields(float share)
        {
            SpaceCraft ship = OurShip;
            if (ship == null || share <= 0f) return;
            var system = ship.GetComponentInChildren<CG.Ship.Shield.ShieldSystem>();
            var shields = system != null && shieldList != null ? shieldList.GetValue(system) as List<CG.Ship.Shield.ShieldDamagable> : null;
            if (shields == null) shields = new List<CG.Ship.Shield.ShieldDamagable>(ship.GetComponentsInChildren<CG.Ship.Shield.ShieldDamagable>(true));
            foreach (CG.Ship.Shield.ShieldDamagable s in shields)
            {
                if (s == null || s.IsDisabled) continue;
                float max = s.MaxHitPoints.Value;
                if (max <= 0f || s.HitPoints >= max) continue;
                s.HitPoints = Mathf.Min(max, s.HitPoints + max * share);
                shieldState?.Invoke(s, null);
            }
        }

        // ---- The Lifeweaver's pulse: defects and minor breaches, a bit at a time

        private readonly Dictionary<UnityEngine.Object, float> repairs = new Dictionary<UnityEngine.Object, float>();

        private bool Advance(UnityEngine.Object thing, float step)
        {
            repairs.TryGetValue(thing, out float done);
            done += step;
            if (done >= 0.999f) { repairs.Remove(thing); return true; }
            repairs[thing] = done;
            return false;
        }

        private void Pulse(int actor, int index, Vector3 at)
        {
            SpaceCraft ship = OurShip;
            if (ship == null) return;
            float radius = LifeweaverController.PulseRadius(index + 1), step = Plugin.PulseRepair.Value * (1f + 0.25f * index);
            int near = 0, done = 0;
            var hull = ship.GetComponentInChildren<CG.Ship.Repair.HullDamageController>();
            if (hull != null && hull.Breaches != null)
                foreach (CG.Ship.Repair.HullBreach breach in hull.Breaches.ToArray())
                {
                    if (breach == null || breach.State == null || breach.State.condition != CG.Ship.Repair.BreachCondition.Minor) continue;
                    if (Vector3.Distance(breach.transform.position, at) > radius) continue;
                    near++;
                    if (Advance(breach, step) && Seal(breach)) done++;
                }
            foreach (Gameplay.Defects.Defect defect in ship.GetComponentsInChildren<Gameplay.Defects.Defect>(true))
            {
                if (defect == null || !defect.IsActive || Vector3.Distance(defect.transform.position, at) > radius) continue;
                near++;
                if (!Advance(defect, step)) continue;
                ClawNet.ToAll(ClawOp.FixDefect, defect.transform.position);
                done++;
            }
            ClawNet.ToAll(ClawOp.PulseReport, actor, near, done);
        }

        /// <summary>Closes a breach the way the game's own repair does.</summary>
        private static bool Seal(CG.Ship.Repair.HullBreach breach)
        {
            var pun = breach.GetComponentInParent<CG.Ship.Repair.HullBreachPun>();
            if (pun == null) pun = breach.GetComponentInChildren<CG.Ship.Repair.HullBreachPun>();
            if (pun == null) return false;
            pun.RepairBreach();
            return true;
        }

        /// <summary>Bulwark: every breach closed, minor and major, and the hull back to full.</summary>
        private void FullRepair()
        {
            SpaceCraft ship = OurShip;
            if (ship == null) return;
            var hull = ship.GetComponentInChildren<CG.Ship.Repair.HullDamageController>();
            if (hull != null && hull.Breaches != null)
                foreach (CG.Ship.Repair.HullBreach breach in hull.Breaches.ToArray())
                    if (breach != null && breach.State != null && breach.State.condition != CG.Ship.Repair.BreachCondition.Intact) Seal(breach);
            mendUntil = 0f;
            ship.HitPoints = ship.MaxHitPoints.Value;
            StartCoroutine(FullHullSoon());
        }

        private System.Collections.IEnumerator FullHullSoon()
        {
            // Closing a breach is a network call, which can land a moment later
            yield return new WaitForSeconds(0.5f);
            SpaceCraft ship = OurShip;
            if (ship != null) ship.HitPoints = ship.MaxHitPoints.Value;
        }

        // ---- Weapons in the shelf

        /// <summary>A while after the ship loads, puts one of each Mk III weapon in its storage shelf. The game fills the shelf first.</summary>
        private void Stock()
        {
            ClientGame game = ClientGame.Current;
            if (!Plugin.StartWithMk3.Value || game == null || game.PlayerShip == null) return;
            if (!ReferenceEquals(stockedShip, game.PlayerShip)) { stockedShip = game.PlayerShip; stockAt = Time.time + 8f; stocked = false; }
            if (stocked || Time.time < stockAt) return;
            stocked = true;

            // A saved run, or a new host, may already have them
            var have = new HashSet<Kind>();
            foreach (CarryableObject item in FindObjectsOfType<CarryableObject>())
                if (Items.IsWeapon(item, out Kind found, out int mark) && mark == 3) have.Add(found);

            // The shelf with the most room
            CG.Ship.Hull.CarryablesShelf shelf = null;
            var free = new List<CG.Ship.Hull.CarryablesSocket>();
            foreach (CG.Ship.Hull.CarryablesShelf s in game.PlayerShip.GetComponentsInChildren<CG.Ship.Hull.CarryablesShelf>(true))
            {
                var room = s.CarryablesSockets.FindAll(socket => socket != null && socket.Payload == null);
                if (shelf == null || room.Count > free.Count) { shelf = s; free = room; }
            }
            Vector3 near = shelf != null ? shelf.transform.position + Vector3.up : game.PlayerShip.transform.position;
            for (int k = 1; k <= 4; k++)
                if (!have.Contains((Kind)k)) StartCoroutine(Place((Kind)k, free, near));
            Plugin.Log.LogInfo($"Putting {4 - have.Count} Mk III weapons in {(shelf != null ? shelf.name : "the ship")}, which has room for {free.Count}.");
        }

        private System.Collections.IEnumerator Place(Kind kind, List<CG.Ship.Hull.CarryablesSocket> free, Vector3 near)
        {
            CarryableObject item = null;
            try { item = Spawn(Items.Guid(kind, 3), free.Count > 0 ? free[0].transform.position : near, Quaternion.identity) as CarryableObject; }
            catch (Exception e) { Plugin.Log.LogError($"Could not make a {kind} Mk III: " + e); }
            if (item == null) yield break;
            yield return new WaitForSeconds(0.5f); // Lets the new item start up before it goes in
            if (item == null) yield break;
            while (free.Count > 0)
            {
                CG.Ship.Hull.CarryablesSocket socket = free[0];
                free.RemoveAt(0);
                if (socket == null || socket.Payload != null || !socket.CanInsert(item)) continue;
                try { insert.Invoke(socket, new object[] { item }); yield break; }
                catch (Exception e) { Plugin.Log.LogError($"Could not put the {kind} in the shelf: " + e); }
            }
            // No room: it stays next to the shelf
        }

        // ---- Blueprints

        private void Unlock()
        {
            ClientGame game = ClientGame.Current;
            if (game == null || game.PlayerShip == null || game.Players == null) return;
            if (fabricator == null)
            {
                fabricator = game.PlayerShip.GetModule<FabricatorModule>();
                if (fabricator == null) fabricator = game.PlayerShip.GetComponentInChildren<FabricatorModule>();
                unlocked.Clear();
                if (fabricator == null) return;
            }
            if (Plugin.StartUnlocked.Value)
                for (int k = 1; k <= 4; k++)
                    for (int m = 1; m <= 3; m++) known.Add(Items.Guid((Kind)k, m));
            // Things that are carried but not used yet count as found too
            foreach (CrewMember member in game.Players)
            {
                if (member == null) continue;
                if (Items.IsWeapon(member.Payload, out Kind kind, out int mark))
                    for (int m = 1; m <= Mathf.Min(3, mark + 1); m++) known.Add(Items.Guid(kind, m));
                if (Items.IsImplant(member.Payload, out Implant implant)) known.Add(Items.Guid(implant));
            }
            foreach (GUIDUnion guid in known)
                if (unlocked.Add(guid)) fabricator.TryAddItemToSharedUnlockPool(guid, FabricatorModule.ItemUnlockType.Recycle);
        }
    }
}
