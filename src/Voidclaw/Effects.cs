using System.Collections.Generic;
using UnityEngine;
using VoidMelee.Model;

namespace VoidMelee.Voidclaw
{
    /// <summary>Void bursts, warp rifts and the banish line, built from glowing geometry.</summary>
    internal static class Effects
    {
        private static Mesh spikes, ball, rings, beam, bolt, shards;

        private static GameObject Make(ref Mesh mesh, Mat material, System.Action<Geo> draw, Vector3 at, Quaternion rotation)
        {
            var piece = new GameObject("VoidMeleeEffect");
            var geo = new Geo(material);
            if (mesh == null) draw(geo); else geo.Tris.AddRange(new V3[3]);
            Look.AddMesh(piece, new List<Geo> { geo }, mesh);
            mesh = piece.GetComponent<MeshFilter>().sharedMesh;
            piece.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            piece.transform.position = at;
            piece.transform.rotation = rotation;
            return piece;
        }

        private static void Animate(GameObject piece, float life, Vector3 from, Vector3 to, Vector3 end, Vector3 spin)
        {
            var a = piece.AddComponent<EffectAnimation>();
            a.Life = life; a.From = from; a.To = to; a.End = end; a.Spin = spin;
            piece.transform.localScale = from;
        }

        private static GameObject Spikes(Vector3 at, Mat material = Mat.VoidGlow) => Make(ref spikes, material, g =>
        {
            // Evenly spread directions, uneven lengths
            for (int i = 0; i < 70; i++)
            {
                float y = 1 - 2 * (i + 0.5f) / 70, r = Mathf.Sqrt(1 - y * y), a = i * 2.39996f;
                var d = new V3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                g.Shard(d * 0.22f, d, 0.35f + 0.43f * Mathf.Abs(Mathf.Sin(i * 7.3f)), 0.035f, 5, 0.25f);
            }
        }, at, Random.rotation);

        internal static GameObject Ball(Vector3 at) => Make(ref ball, Mat.VoidFlesh, g => g.Sphere(default, 0.5f, 24, 36, 0.25f), at, Random.rotation);

        internal static GameObject Rings(Vector3 at, Quaternion rotation, Mat material = Mat.VoidGlow) => Make(ref rings, material, g =>
        {
            g.Ring(default, 0.94f, 0.03f, 0.03f, 18, 0.03f, 108);
            g.Ring(default, 0.70f, 0.015f, 0.015f, 0, 0, 72);
        }, at, rotation);

        internal static void Blast(Vector3 at, float radius)
        {
            Animate(Spikes(at), 0.9f, Vector3.one * radius * 0.05f, Vector3.one * radius, Vector3.zero, new Vector3(25, 60, 10));
            Animate(Ball(at), 0.75f, Vector3.one * radius * 0.1f, Vector3.one * radius * 1.1f, Vector3.zero, new Vector3(-70, 30, 0));
            for (int i = 0; i < 3; i++) Animate(Rings(at, Random.rotation), 0.8f + 0.15f * i, Vector3.zero, Vector3.one * radius * (0.8f + 0.1f * i), new Vector3(1, 1, 0) * radius * 1.1f, new Vector3(0, 0, 160));
        }

        /// <summary>Sparks of void thrown up while tearing.</summary>
        internal static void Rip(Vector3 at) => Animate(Spikes(at + Random.insideUnitSphere * 0.12f), 0.28f, Vector3.one * 0.05f, Vector3.one * Random.Range(0.25f, 0.6f), Vector3.zero, new Vector3(200, 300, 0));

        internal static void Warp(Vector3 from, Vector3 to)
        {
            Vector3 path = to - from;
            Quaternion facing = path.sqrMagnitude > 0.1f ? Quaternion.LookRotation(path) : Quaternion.identity;
            foreach (Vector3 end in new[] { from, to })
            {
                Animate(Rings(end, facing), 0.55f, Vector3.zero, Vector3.one * 3.2f, Vector3.zero, new Vector3(0, 0, 420));
                Animate(Spikes(end), 0.4f, Vector3.one * 0.4f, Vector3.one * 3.5f, Vector3.zero, new Vector3(0, 0, 90));
            }
            Line(from, facing, path.magnitude, 0.25f, 0.45f);
        }

        /// <summary>Red lightning between two points.</summary>
        internal static void Bolt(Vector3 from, Vector3 to)
        {
            Vector3 path = to - from;
            float length = path.magnitude;
            if (length < 0.5f) return;
            float width = Mathf.Clamp(length * 0.05f, 1f, 45f);
            // Two strands at different angles read as a forked bolt
            for (int i = 0; i < 2; i++)
            {
                GameObject piece = Make(ref bolt, Mat.RedLightning, g => g.Bolt(default, new V3(0, 0, 1), 0.035f, 0.6f, 26, 7), from, Quaternion.LookRotation(path) * Quaternion.Euler(0, 0, Random.value * 360f));
                Animate(piece, 0.5f + 0.2f * i, new Vector3(width * 0.5f, width * 0.5f, length), new Vector3(width, width, length), new Vector3(0, 0, length), Vector3.zero);
            }
            Animate(Spikes(to, Mat.RedLightning), 0.5f, Vector3.one, Vector3.one * 14f, Vector3.zero, new Vector3(0, 90, 40));
        }

        /// <summary>A green stream of light from the Lifeweaver into your ship, for as long as the mend lasts.</summary>
        internal static void Mend(Vector3 from, Vector3 to, float seconds)
        {
            Vector3 path = to - from;
            float length = path.magnitude;
            if (length < 0.5f) return;
            Quaternion facing = Quaternion.LookRotation(path);
            float width = Mathf.Clamp(length * 0.01f, 0.15f, 6f);
            Animate(Beam(from, facing, Mat.LifeGlow), seconds, new Vector3(width * 0.2f, width * 0.2f, length), new Vector3(width, width, length), new Vector3(0, 0, length), new Vector3(0, 0, 500));
            Animate(Rings(from, facing, Mat.LifeGlow), 0.7f, Vector3.zero, Vector3.one * 1.2f, Vector3.zero, new Vector3(0, 0, 300));
            float big = Mathf.Clamp(length * 0.04f, 4f, 40f);
            for (int i = 0; i < 3; i++)
                Animate(Rings(to, Random.rotation, Mat.LifeGlow), seconds * (0.5f + 0.25f * i), Vector3.zero, Vector3.one * big, Vector3.zero, new Vector3(0, 0, 120));
            Animate(Spikes(to, Mat.LifeGlow), 0.8f, Vector3.one, Vector3.one * big * 0.6f, Vector3.zero, new Vector3(0, 60, 30));
        }

        /// <summary>A soft green ring that spreads out from the Lifeweaver.</summary>
        internal static void Pulse(Vector3 at, float radius)
        {
            Animate(Rings(at, Quaternion.LookRotation(Vector3.up), Mat.LifeGlow), 1.1f, Vector3.one * 0.3f, Vector3.one * radius, new Vector3(1, 1, 0) * radius * 1.05f, new Vector3(0, 0, 40));
            Animate(Rings(at, Random.rotation, Mat.LifeGlow), 0.9f, Vector3.one * 0.2f, Vector3.one * radius * 0.6f, Vector3.zero, new Vector3(0, 0, 90));
        }

        /// <summary>A green dome that washes over the whole ship when its shields are refilled.</summary>
        internal static void Bulwark(Vector3 at, float radius)
        {
            for (int i = 0; i < 4; i++)
                Animate(Rings(at, Random.rotation, Mat.LifeGlow), 1.1f + 0.15f * i, Vector3.one * radius * 0.2f, Vector3.one * radius * (0.9f + 0.08f * i), Vector3.one * radius * 1.1f, new Vector3(0, 0, 90));
            Animate(Spikes(at, Mat.LifeGlow), 1.0f, Vector3.one * radius * 0.1f, Vector3.one * radius * 0.8f, Vector3.zero, new Vector3(20, 40, 0));
        }

        /// <summary>White-hot shockwave that runs forwards.</summary>
        internal static void Shock(Vector3 at, Vector3 along, float size)
        {
            Quaternion facing = Quaternion.LookRotation(along);
            for (int i = 0; i < 4; i++)
                Animate(Rings(at + along * (size * 0.12f * i), facing, Mat.Plasma), 0.45f + 0.1f * i, Vector3.zero, Vector3.one * size * (0.5f + 0.17f * i), new Vector3(size, size, 0), new Vector3(0, 0, 90));
            Animate(Spikes(at, Mat.Plasma), 0.35f, Vector3.one * size * 0.05f, Vector3.one * size * 0.5f, Vector3.zero, new Vector3(0, 0, 120));
        }

        /// <summary>White-hot waves that run forwards and widen as they go. They fill exactly the cone that gets hit.</summary>
        internal static void Cone(Vector3 at, Vector3 along, float length, float angle)
        {
            Quaternion facing = Quaternion.LookRotation(along);
            float wide = length * Mathf.Tan(angle * Mathf.Deg2Rad) / 0.94f;
            for (int i = 0; i < 5; i++)
            {
                GameObject wave = Rings(at, facing, Mat.Plasma);
                Animate(wave, 0.45f + 0.12f * i, Vector3.one * 0.5f, new Vector3(wide, wide, wide * 0.4f), Vector3.zero, new Vector3(0, 0, i % 2 == 0 ? 90 : -90));
                wave.GetComponent<EffectAnimation>().Travel = along * length;
            }
            Animate(Spikes(at, Mat.Plasma), 0.35f, Vector3.one, Vector3.one * Mathf.Min(length * 0.2f, 40f), Vector3.zero, new Vector3(0, 0, 120));
        }

        /// <summary>Cone of hot metal.</summary>
        internal static void Shrapnel(Vector3 at, Vector3 along, float length, float angle)
        {
            GameObject cone = Make(ref shards, Mat.Plasma, g =>
            {
                for (int i = 0; i < 160; i++)
                {
                    float a = i * 2.39996f, r = 0.6f * Mathf.Sqrt((i + 0.5f) / 160f), far = 0.25f + 0.75f * Mathf.Abs(Mathf.Sin(i * 5.17f));
                    V3 d = new V3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 1f).Unit;
                    g.Shard(d * far, d, 0.035f, 0.0022f, 4, 0.3f);
                }
            }, at, Quaternion.LookRotation(along));
            float wide = length * Mathf.Tan(angle * Mathf.Deg2Rad) / 0.6f; // The mesh is 0.6 wide for every 1 of length
            var size = new Vector3(wide, wide, length);
            Animate(cone, 0.9f, size * 0.04f, size, size * 1.05f, new Vector3(0, 0, 25));
        }
        private static GameObject Beam(Vector3 at, Quaternion facing, Mat material = Mat.VoidGlow) =>
            Make(ref beam, material, g => g.Tube(t => new V3(0, 0, t), (t, a) => 0.5f * (1 + 0.18f * Geo.Sin(5 * a + 40 * t)), 40, 20), at, facing);

        private static void Line(Vector3 at, Quaternion facing, float length, float width, float life) =>
            Animate(Beam(at, facing), life, new Vector3(width * 0.2f, width * 0.2f, length), new Vector3(width, width, length), new Vector3(0, 0, length), new Vector3(0, 0, 700));
    }

    /// <summary>Grows an effect quickly, then collapses it.</summary>
    public class EffectAnimation : MonoBehaviour
    {
        public float Life;
        public Vector3 From, To, End, Spin, Travel;
        private float age;
        private Vector3 start;

        private void Awake() => start = transform.position;

        private void Update()
        {
            age += Time.deltaTime;
            float t = age / Life;
            if (t >= 1f) { Destroy(gameObject); return; }
            if (Travel != Vector3.zero)
            {
                // Moves and widens at the same rate, so it stays inside its cone
                float done = 1f - (1f - t) * (1f - t);
                transform.position = start + Travel * done;
                transform.localScale = Vector3.Lerp(From, To, done);
            }
            else transform.localScale = t < 0.35f
                ? Vector3.Lerp(From, To, 1f - Mathf.Pow(1f - t / 0.35f, 3f))
                : Vector3.Lerp(To, End, Mathf.Pow((t - 0.35f) / 0.65f, 2f));
            transform.Rotate(Spin * Time.deltaTime, Space.Self);
        }
    }
}
