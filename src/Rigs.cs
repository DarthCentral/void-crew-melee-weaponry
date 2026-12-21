using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VoidMelee.Model;

namespace VoidMelee
{
    /// <summary>A weapon model that can play animations.</summary>
    internal interface IRig
    {
        bool FirstPerson { get; set; }
        /// <summary>How fast the animations play. Higher marks attack faster.</summary>
        float Speed { get; set; }
        void Play(byte mode);
    }

    internal static class Rigs
    {
        /// <summary>Weapons only fidget while they lie around. In someone's hand it is distracting.</summary>
        internal static bool Held(Component rig)
        {
            var item = rig.GetComponentInParent<CG.Objects.CarryableObject>();
            return item == null || item.IsBeingCarried;
        }

        internal static List<Part> Parts(Kind kind, int mark) =>
            kind == Kind.Voidclaw ? VoidclawModel.Build(mark) : kind == Kind.Thunderbringer ? ThunderbringerModel.Build(mark) : SiegeHammerModel.Build(mark);

        internal static GameObject Build(Kind kind, int mark)
        {
            if (kind == Kind.Voidclaw) return Voidclaw.ClawRig.Build(mark);
            GameObject root = Assemble(Parts(kind, mark));
            // Only the kind is stored. Copies made by the game would lose anything more complicated.
            root.AddComponent<PoseRig>().Weapon = kind;
            return root;
        }

        /// <summary>Turns a list of parts into objects, inside one empty parent.</summary>
        internal static GameObject Assemble(List<Part> parts)
        {
            var root = new GameObject("Model");
            var made = new Dictionary<Part, GameObject>();
            foreach (Part part in parts)
            {
                var piece = new GameObject(part.Name);
                piece.transform.SetParent(part.Parent == null ? root.transform : made[part.Parent].transform, false);
                piece.transform.localPosition = Look.U(part.Position);
                piece.transform.localRotation = Quaternion.Euler(Look.U(part.Rotation));
                piece.transform.localScale = Vector3.one * part.Scale;
                List<Geo> merged = part.Geometry.GroupBy(g => g.Material).Select(group =>
                {
                    var all = new Geo(group.Key);
                    foreach (Geo g in group) all.Tris.AddRange(g.Tris);
                    return all;
                }).ToList();
                Look.AddMesh(piece, merged);
                made[part] = piece;
            }
            return root;
        }
    }

    /// <summary>Animates the Thunderbringer and the Siege Hammer.</summary>
    public class PoseRig : MonoBehaviour, IRig
    {
        private class Joint { public Transform Transform; public Vector3 Position; public Quaternion Rotation; public float Scale; }

        public Kind Weapon;
        public bool FirstPerson { get; set; }
        public float Speed { get; set; } = 1f;

        private readonly Dictionary<string, Joint> joints = new Dictionary<string, Joint>();
        private readonly List<(Renderer renderer, int slot)> glows = new List<(Renderer, int)>();
        private MaterialPropertyBlock block;
        private Vector3 restPosition, move, turn;
        private Quaternion restRotation;
        private float modeStart, life, nextFidget, glow = 1f;
        private byte mode;
        private bool ready;

        private float Duration(byte m) => Weapon == Kind.Thunderbringer ? ThunderbringerPose.Duration((SwordMode)m) : SiegeHammerPose.Duration((HammerMode)m);
        private byte Fidget => Weapon == Kind.Thunderbringer ? (byte)SwordMode.Fidget : (byte)HammerMode.Fidget;

        public void Play(byte next)
        {
            if (mode == next && Duration(next) == 0f) return;
            mode = next;
            modeStart = Time.time;
        }

        private void Setup()
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
                if (t != transform && !joints.ContainsKey(t.name))
                    joints[t.name] = new Joint { Transform = t, Position = t.localPosition, Rotation = t.localRotation, Scale = t.name.StartsWith("Flame") || t.name == "Shock" ? 1f : t.localScale.x }; // Flames and the shockwave are built switched off
            Weapon = joints.ContainsKey("Drum") ? Kind.SiegeHammer : Kind.Thunderbringer; // Copies may lose it
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                Material[] slots = r.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    if (slots[i] != null && (slots[i].name.Contains("RedLightning") || slots[i].name.Contains("Plasma"))) glows.Add((r, i));
            }
            block = new MaterialPropertyBlock();
            life = UnityEngine.Random.value * 20f;
            nextFidget = life + UnityEngine.Random.Range(8f, 16f);
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            ready = true;
        }

        private void LateUpdate()
        {
            if (!ready) Setup();
            float dt = Time.deltaTime, t = (Time.time - modeStart) * Speed, length = Duration(mode);
            life += dt;
            if (length > 0f && t > length) { mode = 0; modeStart = Time.time; t = 0f; length = 0f; }
            if (mode != 0) nextFidget = life + UnityEngine.Random.Range(10f, 20f);
            else if (life > nextFidget && !Rigs.Held(this)) { Play(Fidget); t = 0f; length = Duration(mode); }

            WeaponFrame frame = Weapon == Kind.Thunderbringer ? ThunderbringerPose.Evaluate((SwordMode)mode, t, life) : SiegeHammerPose.Evaluate((HammerMode)mode, t, life);
            float blend = 1f - Mathf.Exp(-(length > 0f ? 45f : 16f) * dt);
            move = Vector3.Lerp(move, Look.U(frame.Move), blend);
            turn = Vector3.Lerp(turn, Look.U(frame.Turn), blend);
            glow = Mathf.Lerp(glow, frame.Glow, blend);

            if (FirstPerson)
            {
                transform.localPosition = move;
                transform.localRotation = Quaternion.Euler(turn);
            }
            else
            {
                transform.localPosition = restPosition + restRotation * (move * 0.6f);
                transform.localRotation = restRotation * Quaternion.Euler(turn * 0.7f);
            }
            foreach (KeyValuePair<string, PartPose> part in frame.Parts)
                if (joints.TryGetValue(part.Key, out Joint joint) && joint.Transform != null)
                {
                    joint.Transform.localPosition = joint.Position + Look.U(part.Value.Move);
                    joint.Transform.localRotation = joint.Rotation * Quaternion.Euler(Look.U(part.Value.Turn));
                    // A pose made without a size has a scale of 1. Zero only comes from an unset value.
                    joint.Transform.localScale = Vector3.one * (joint.Scale * (part.Value.Scale > 0f ? part.Value.Scale : 1f));
                }
            foreach (var g in glows)
                if (g.renderer != null) Look.SetGlow(g.renderer, g.slot, glow, block);
        }
    }
}
