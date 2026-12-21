using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VoidMelee.Model;

namespace VoidMelee.Voidclaw
{
    /// <summary>Animates a Voidclaw model. Works on dropped, carried and first-person copies.</summary>
    public class ClawRig : MonoBehaviour, IRig
    {
        public bool FirstPerson { get; set; }
        public float Speed { get; set; } = 1f;

        private readonly Transform[,] joints = new Transform[5, 3];
        private readonly List<Transform> tendrils = new List<Transform>();
        private readonly List<(Renderer renderer, int slot)> glows = new List<(Renderer, int)>();
        private Transform wristRing, hand, core, orbit;
        private MaterialPropertyBlock block;
        private ClawMode mode = ClawMode.Idle;
        private float modeStart, orbitAngle, life;
        private bool ready;
        private float nextFidget, nextRip;
        private Vector3 restPosition;
        private Quaternion restRotation;
        private ClawFrame shown;
        private Vector3 handMove, handTurn, wrist, handMoveSpeed, handTurnSpeed, wristSpeed;
        private readonly float[] curlSpeed = new float[5];
        private float spreadSpeed;
        private bool primed;

        internal static GameObject Build(int mark)
        {
            var made = new Dictionary<Part, GameObject>();
            GameObject root = null;
            foreach (Part part in VoidclawModel.Build(mark))
            {
                var piece = new GameObject(part.Name);
                if (part.Parent == null) root = piece;
                else piece.transform.SetParent(made[part.Parent].transform, false);
                piece.transform.localPosition = Look.U(part.Position);
                piece.transform.localScale = Vector3.one * part.Scale;
                // One material slot per material keeps the number of draw calls down.
                var merged = part.Geometry.GroupBy(g => g.Material).Select(group =>
                {
                    var all = new Geo(group.Key);
                    foreach (Geo g in group) all.Tris.AddRange(g.Tris);
                    return all;
                }).ToList();
                Look.AddMesh(piece, merged);
                made[part] = piece;
            }
            root.AddComponent<ClawRig>();
            return root;
        }

        void IRig.Play(byte next) => Play((ClawMode)next);

        internal void Play(ClawMode next)
        {
            if (mode == next && ClawFrame.Duration(next) == 0f) return;
            mode = next;
            modeStart = Time.time;
            if (next == ClawMode.Equip) primed = false; // Starts where the animation starts
        }

        private void Setup()
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("Tendril"))
                {
                    tendrils.Add(t);
                    if (FirstPerson) t.gameObject.SetActive(false); // They would fill the screen
                }
                else if (t.name == "WristRing") wristRing = t;
                else if (t.name == "Hand") hand = t;
                else if (t.name == "Core") core = t;
                else if (t.name == "Orbit") orbit = t;
                else
                    for (int f = 0; f < 5; f++)
                        for (int j = 0; j < 3; j++)
                            if (t.name == VoidclawModel.Fingers[f] + j) joints[f, j] = t;
            }
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                Material[] slots = r.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    if (slots[i] != null && slots[i].name.Contains("VoidGlow")) glows.Add((r, i));
            }
            block = new MaterialPropertyBlock();
            life = Random.value * 20f;
            nextFidget = life + Random.Range(7f, 14f);
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            ready = true;
        }

        private void LateUpdate()
        {
            if (!ready) Setup();
            float dt = Time.deltaTime, t = (Time.time - modeStart) * Speed, length = ClawFrame.Duration(mode);
            life += dt;
            if (length > 0f && t > length)
            {
                mode = ClawMode.Idle;
                modeStart = Time.time;
                t = 0f;
                length = 0f;
            }
            if (mode != ClawMode.Idle) nextFidget = life + Random.Range(9f, 18f);
            else if (life > nextFidget && !Rigs.Held(this)) { Play(ClawMode.Fidget); t = 0f; length = ClawFrame.Duration(mode); }
            if (mode == ClawMode.Tear && hand != null && Time.time > nextRip)
            {
                nextRip = Time.time + 0.14f;
                Effects.Rip(hand.position + hand.forward * 0.3f);
            }

            ClawFrame target = ClawFrame.Evaluate(mode, t, life);
            // Springs instead of plain blends: the arm carries a swing a little past its end and settles,
            // and each finger follows the one before it a moment later.
            float blend = length > 0f ? 1f - Mathf.Exp(-45f * dt) : 1f - Mathf.Exp(-16f * dt);
            float omega = mode != ClawMode.Idle ? 30f : 14f;
            Vector3 breathMove = new Vector3(0.002f * Mathf.Sin(life * 0.75f), 0.005f * Mathf.Sin(life * 1.5f), 0.003f * Mathf.Sin(life * 0.85f + 1f));
            Vector3 breathTurn = new Vector3(1.2f * Mathf.Sin(life * 1.5f + 0.5f), 0.7f * Mathf.Sin(life * 0.6f), 0.9f * Mathf.Sin(life * 0.75f));
            Vector3 aimMove = Look.U(target.HandMove) + breathMove, aimTurn = Look.U(target.HandTurn) + breathTurn, aimWrist = Look.U(target.WristTurn);
            if (shown.Curl == null || !primed)
            {
                shown = target;
                shown.Curl = (float[])target.Curl.Clone();
                handMove = aimMove; handTurn = aimTurn; wrist = aimWrist;
                handMoveSpeed = handTurnSpeed = wristSpeed = Vector3.zero;
                for (int i = 0; i < 5; i++) curlSpeed[i] = 0f;
                spreadSpeed = 0f;
                primed = true;
            }
            else
            {
                Spring.Step(ref handMove, ref handMoveSpeed, aimMove, omega, 0.62f, dt);
                Spring.Step(ref handTurn, ref handTurnSpeed, aimTurn, omega * 0.9f, 0.55f, dt);
                Spring.Step(ref wrist, ref wristSpeed, aimWrist, omega * 0.8f, 0.5f, dt); // The wrist trails the arm
                for (int i = 0; i < 5; i++) Spring.Step(ref shown.Curl[i], ref curlSpeed[i], target.Curl[i], omega * (1.05f - 0.07f * i), 0.5f, dt);
                Spring.Step(ref shown.Spread, ref spreadSpeed, target.Spread, omega * 0.8f, 0.6f, dt);
                shown.CoreScale = Mathf.Lerp(shown.CoreScale, target.CoreScale, blend);
                shown.OrbitSpeed = Mathf.Lerp(shown.OrbitSpeed, target.OrbitSpeed, blend);
                shown.Glow = Mathf.Lerp(shown.Glow, target.Glow, blend);
            }

            if (FirstPerson)
            {
                transform.localPosition = handMove;
                transform.localRotation = Quaternion.Euler(handTurn);
            }
            else
            {
                // Held or dropped: the same moves, toned down so that it stays in the hand
                transform.localPosition = restPosition + restRotation * (handMove * 0.6f);
                transform.localRotation = restRotation * Quaternion.Euler(handTurn * 0.7f);
            }
            if (hand != null) hand.localRotation = Quaternion.Euler(wrist);
            if (core != null)
            {
                core.localScale = Vector3.one * shown.CoreScale;
                core.localRotation = Quaternion.Euler(life * 47f, life * 71f, 0f);
            }
            orbitAngle += shown.OrbitSpeed * dt;
            if (orbit != null) orbit.localRotation = Quaternion.Euler(6f * Mathf.Sin(life * 0.8f), 6f * Mathf.Cos(life * 0.7f), orbitAngle);
            if (wristRing != null) wristRing.localRotation = Quaternion.Euler(0f, 0f, -orbitAngle * 0.4f);
            for (int f = 0; f < 5; f++)
                for (int j = 0; j < 3; j++)
                    if (joints[f, j] != null) joints[f, j].localRotation = Quaternion.Euler(Look.U(shown.Joint(f, j)));
            for (int i = 0; i < tendrils.Count; i++)
                if (tendrils[i] != null) tendrils[i].localRotation = Quaternion.Euler(13f * Mathf.Sin(life * 2.3f + i * 1.7f), 13f * Mathf.Cos(life * 1.9f + i * 2.3f), 9f * Mathf.Sin(life * 1.3f + i));
            foreach (var glow in glows)
                if (glow.renderer != null) Look.SetGlow(glow.renderer, glow.slot, shown.Glow, block);
        }
    }
}
