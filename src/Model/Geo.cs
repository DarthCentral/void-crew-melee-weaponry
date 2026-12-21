using System;
using System.Collections.Generic;

namespace VoidMelee.Model
{
    /// <summary>Small vector type, so the models can be built and previewed without Unity.</summary>
    public struct V3
    {
        public float x, y, z;
        public V3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static V3 operator +(V3 a, V3 b) => new V3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static V3 operator -(V3 a, V3 b) => new V3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static V3 operator *(V3 a, float s) => new V3(a.x * s, a.y * s, a.z * s);
        public static V3 operator *(V3 a, V3 b) => new V3(a.x * b.x, a.y * b.y, a.z * b.z);
        public float Length => (float)Math.Sqrt(x * x + y * y + z * z);
        public V3 Unit { get { float l = Length; return l < 1e-9f ? new V3(0, 1, 0) : this * (1f / l); } }
        public static float Dot(V3 a, V3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static V3 Cross(V3 a, V3 b) => new V3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static V3 Lerp(V3 a, V3 b, float t) => a + (b - a) * t;
    }

    public enum Mat { DarkArmor, ClawMetal, Trim, VoidFlesh, VoidGlow, Crimson, Gold, Silver, RedLightning, GunBlack, GunGrey, BareSteel, Plasma, LifeGlow }

    /// <summary>Triangle soup for one material. Faces are wound clockwise seen from outside, as Unity expects.</summary>
    public class Geo
    {
        public readonly Mat Material;
        public readonly List<V3> Tris = new List<V3>();
        public Geo(Mat material) { Material = material; }

        public static float Sin(float a) => (float)Math.Sin(a);
        public static float Cos(float a) => (float)Math.Cos(a);
        public const float Pi = (float)Math.PI;

        /// <summary>Adds a triangle that faces away from the given inside point.</summary>
        public void Tri(V3 a, V3 b, V3 c, V3 inside)
        {
            V3 n = V3.Cross(b - a, c - a);
            if (n.Length < 1e-12f) return;
            V3 mid = (a + b + c) * (1f / 3f);
            // In Unity's left-handed space, clockwise winding makes cross(b-a, c-a) point outwards.
            if (V3.Dot(n, mid - inside) < 0) { V3 t = b; b = c; c = t; }
            Tris.Add(a); Tris.Add(b); Tris.Add(c);
        }

        public void Quad(V3 a, V3 b, V3 c, V3 d, V3 inside) { Tri(a, b, c, inside); Tri(a, c, d, inside); }

        /// <summary>Tube along a path. The radius function receives (position 0-1, angle).</summary>
        public Geo Tube(Func<float, V3> path, Func<float, float, float> radius, int steps, int sides, bool caps = true, float squash = 1f)
        {
            var rings = new V3[steps + 1][];
            var centres = new V3[steps + 1];
            V3 up = new V3(0, 1, 0);
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                V3 p = path(t);
                V3 dir = (path(Math.Min(1f, t + 0.01f)) - path(Math.Max(0f, t - 0.01f))).Unit;
                if (Math.Abs(V3.Dot(dir, up)) > 0.98f) up = new V3(1, 0, 0);
                V3 side = V3.Cross(up, dir).Unit;
                V3 top = V3.Cross(dir, side).Unit;
                up = top;
                centres[i] = p;
                rings[i] = new V3[sides];
                for (int k = 0; k < sides; k++)
                {
                    float a = 2 * Pi * k / sides, r = radius(t, a);
                    rings[i][k] = p + side * (Cos(a) * r) + top * (Sin(a) * r * squash);
                }
            }
            for (int i = 0; i < steps; i++)
                for (int k = 0; k < sides; k++)
                {
                    int n = (k + 1) % sides;
                    Quad(rings[i][k], rings[i][n], rings[i + 1][n], rings[i + 1][k], (centres[i] + centres[i + 1]) * 0.5f);
                }
            if (caps)
                for (int k = 0; k < sides; k++)
                {
                    int n = (k + 1) % sides;
                    Tri(centres[0], rings[0][k], rings[0][n], centres[1]);
                    Tri(centres[steps], rings[steps][k], rings[steps][n], centres[steps - 1]);
                }
            return this;
        }

        /// <summary>
        /// Curved armour plate wrapped round the Z axis. "peak" stretches the middle of the front edge into a point,
        /// "lift" raises the front edge, and "ridge" raises a crease down the middle.
        /// </summary>
        public Geo Plate(float z0, float z1, float a0, float a1, float r0, float r1, float thick, float peak, float lift, float ridge, V3 at = default)
        {
            const int nu = 14, nv = 8;
            var top = new V3[nu + 1, nv + 1];
            var bottom = new V3[nu + 1, nv + 1];
            for (int i = 0; i <= nu; i++)
                for (int j = 0; j <= nv; j++)
                {
                    float u = i / (float)nu, v = j / (float)nv, mid = 1 - Math.Abs(2 * u - 1);
                    float a = a0 + (a1 - a0) * (0.5f + (u - 0.5f) * (1 - 0.35f * v));
                    float z = z0 + (z1 - z0) * v + peak * mid * mid * v;
                    float r = r0 + (r1 - r0) * v + lift * v * v + ridge * (float)Math.Pow(mid, 3);
                    float bevel = Math.Min(1f, Math.Min(Math.Min(u, 1 - u) * nu, Math.Min(v, 1 - v) * nv));
                    float outer = r + thick * (0.35f + 0.65f * bevel);
                    top[i, j] = at + new V3(Cos(a) * outer, Sin(a) * outer, z);
                    bottom[i, j] = at + new V3(Cos(a) * r, Sin(a) * r, z);
                }
            for (int i = 0; i < nu; i++)
                for (int j = 0; j < nv; j++)
                {
                    V3 centre = (top[i, j] + top[i + 1, j + 1] + bottom[i, j] + bottom[i + 1, j + 1]) * 0.25f;
                    Quad(top[i, j], top[i + 1, j], top[i + 1, j + 1], top[i, j + 1], centre);
                    Quad(bottom[i, j], bottom[i + 1, j], bottom[i + 1, j + 1], bottom[i, j + 1], centre);
                    if (i == 0) Quad(top[0, j], top[0, j + 1], bottom[0, j + 1], bottom[0, j], centre);
                    if (i == nu - 1) Quad(top[nu, j], top[nu, j + 1], bottom[nu, j + 1], bottom[nu, j], centre);
                    if (j == 0) Quad(top[i, 0], top[i + 1, 0], bottom[i + 1, 0], bottom[i, 0], centre);
                    if (j == nv - 1) Quad(top[i, nv], top[i + 1, nv], bottom[i + 1, nv], bottom[i, nv], centre);
                }
            return this;
        }

        /// <summary>Ring round the Z axis with optional gear teeth.</summary>
        public Geo Ring(V3 at, float radius, float width, float height, int teeth, float toothHeight, int sides = 64)
        {
            for (int k = 0; k < sides; k++)
            {
                float a = 2 * Pi * k / sides, b = 2 * Pi * (k + 1) / sides;
                float outer = radius + height + (teeth > 0 && (k * teeth * 2 / sides) % 2 == 0 ? toothHeight : 0);
                V3 da = new V3(Cos(a), Sin(a), 0), db = new V3(Cos(b), Sin(b), 0), w = new V3(0, 0, width / 2), c = new V3(0, 0, width * 0.32f);
                V3 centre = at + (da + db) * 0.5f * (radius + height * 0.5f);
                V3 ia = at + da * radius, ib = at + db * radius, oa = at + da * outer, ob = at + db * outer;
                V3 sa = at + da * (radius + height * 0.6f), sb = at + db * (radius + height * 0.6f);
                Quad(oa - c, ob - c, ob + c, oa + c, centre);
                Quad(sa - w, sb - w, ob - c, oa - c, centre);
                Quad(sa + w, sb + w, ob + c, oa + c, centre);
                Quad(ia - w, ib - w, sb - w, sa - w, centre);
                Quad(ia + w, ib + w, sb + w, sa + w, centre);
                Quad(ia - w, ib - w, ib + w, ia + w, centre);
                if (teeth > 0)
                {
                    Quad(sa - c, oa - c, oa + c, sa + c, centre);
                    Quad(sb - c, ob - c, ob + c, sb + c, centre);
                }
            }
            return this;
        }

        /// <summary>Solid between two copies of an outline, with chamfered ends. The outline is in the XY plane.</summary>
        public Geo Prism(V3[] outline, float z0, float z1, float bevel, float taper = 1f)
        {
            int n = outline.Length;
            V3 mid = default;
            foreach (V3 p in outline) mid += p * (1f / n);
            float size = 0;
            foreach (V3 p in outline) size = Math.Max(size, (p - mid).Length);
            float shrink = 1 - bevel / size, dir = Math.Sign(z1 - z0);
            V3 At(int i, float scale, float z) { V3 p = mid + (outline[i % n] - mid) * scale; return new V3(p.x, p.y, z); }
            var levels = new (float scale, float z)[] { (shrink, z0), (1, z0 + dir * bevel), (taper, z1 - dir * bevel), (taper * shrink, z1) };
            V3 centre = new V3(mid.x, mid.y, (z0 + z1) / 2);
            for (int i = 0; i < n; i++)
            {
                for (int l = 0; l < 3; l++)
                    Quad(At(i, levels[l].scale, levels[l].z), At(i + 1, levels[l].scale, levels[l].z), At(i + 1, levels[l + 1].scale, levels[l + 1].z), At(i, levels[l + 1].scale, levels[l + 1].z), centre);
                Tri(new V3(mid.x, mid.y, z0), At(i, shrink, z0), At(i + 1, shrink, z0), centre);
                Tri(new V3(mid.x, mid.y, z1), At(i, taper * shrink, z1), At(i + 1, taper * shrink, z1), centre);
            }
            return this;
        }

        /// <summary>Chamfered box, drawn as a prism along Z.</summary>
        public Geo Block(V3 at, V3 size, float corner, float bevel, float taper = 1f)
        {
            float w = size.x / 2, h = size.y / 2, c = corner;
            var o = new[] { new V3(-w + c, -h, 0), new V3(w - c, -h, 0), new V3(w, -h + c, 0), new V3(w, h - c, 0), new V3(w - c, h, 0), new V3(-w + c, h, 0), new V3(-w, h - c, 0), new V3(-w, -h + c, 0) };
            for (int i = 0; i < 8; i++) o[i] = o[i] + new V3(at.x, at.y, 0);
            return Prism(o, at.z - size.z / 2, at.z + size.z / 2, bevel, taper);
        }

        /// <summary>Straight rod.</summary>
        public Geo Rod(V3 from, V3 to, float radius, int sides = 16) => Tube(t => V3.Lerp(from, to, t), (t, a) => radius, 1, sides);

        /// <summary>One side of a blade. The functions give the inner edge, outer edge and thickness along the length.</summary>
        public Geo HalfBlade(float side, float z0, float z1, int steps, Func<float, float> inner, Func<float, float> outer, Func<float, float> thick)
        {
            V3[] Slice(int i)
            {
                float t = i / (float)steps, z = z0 + (z1 - z0) * t, a = inner(t), b = Math.Max(a + 0.0004f, outer(t)), h = thick(t), ridge = a + (b - a) * 0.38f;
                return new[] { new V3(side * a, h * 0.55f, z), new V3(side * ridge, h, z), new V3(side * b, 0, z), new V3(side * ridge, -h, z), new V3(side * a, -h * 0.55f, z) };
            }
            for (int i = 0; i < steps; i++)
            {
                V3[] p = Slice(i), q = Slice(i + 1);
                V3 centre = (p[1] + p[3] + q[1] + q[3]) * 0.25f;
                for (int k = 0; k < 5; k++) Quad(p[k], p[(k + 1) % 5], q[(k + 1) % 5], q[k], centre);
                if (i == 0) for (int k = 1; k < 4; k++) Tri(p[0], p[k], p[k + 1], q[1] + (q[3] - q[1]) * 0.5f);
                if (i == steps - 1) for (int k = 1; k < 4; k++) Tri(q[0], q[k], q[k + 1], p[1] + (p[3] - p[1]) * 0.5f);
            }
            return this;
        }

        /// <summary>Jagged bolt between two points.</summary>
        public Geo Bolt(V3 from, V3 to, float width, float jag, int kinks, int seed)
        {
            float Noise(int i, int k) { double v = Math.Sin(i * 127.1 + k * 311.7 + seed * 74.7) * 43758.5453; return (float)(v - Math.Floor(v)) * 2 - 1; }
            var points = new V3[kinks + 1];
            for (int i = 0; i <= kinks; i++)
            {
                float t = i / (float)kinks, loose = i == 0 || i == kinks ? 0 : jag;
                points[i] = V3.Lerp(from, to, t) + new V3(Noise(i, 0), Noise(i, 1), Noise(i, 2) * 0.4f) * loose;
            }
            for (int i = 0; i < kinks; i++)
            {
                int n = i;
                Tube(t => V3.Lerp(points[n], points[n + 1], t), (t, a) => width * (1 - 0.6f * (n + t) / kinks), 1, 5);
            }
            return this;
        }

        /// <summary>Long faceted crystal.</summary>
        public Geo Shard(V3 at, V3 dir, float length, float width, int sides = 6, float waist = 0.3f)
        {
            dir = dir.Unit;
            V3 s = V3.Cross(Math.Abs(dir.y) > 0.9f ? new V3(1, 0, 0) : new V3(0, 1, 0), dir).Unit, t = V3.Cross(dir, s);
            V3 centre = at + dir * (length * waist), tip = at + dir * length;
            for (int k = 0; k < sides; k++)
            {
                float a = 2 * Pi * k / sides, b = 2 * Pi * (k + 1) / sides;
                V3 p = centre + (s * Cos(a) + t * Sin(a)) * (width * (k % 2 == 0 ? 1f : 0.78f));
                V3 q = centre + (s * Cos(b) + t * Sin(b)) * (width * (k % 2 == 1 ? 1f : 0.78f));
                Tri(p, q, tip, centre);
                Tri(p, q, at, centre);
            }
            return this;
        }

        public Geo Sphere(V3 at, float radius, int rings = 14, int sides = 20, float bumps = 0f)
        {
            V3 P(int i, int k)
            {
                float th = Pi * i / rings, ph = 2 * Pi * (k % sides) / sides;
                float r = radius * (1 + bumps * Sin(5 * th + 3 * ph) * Sin(4 * ph) * Sin(th));
                return at + new V3(Sin(th) * Cos(ph), Cos(th), Sin(th) * Sin(ph)) * r;
            }
            for (int i = 0; i < rings; i++)
                for (int k = 0; k < sides; k++) Quad(P(i, k), P(i, k + 1), P(i + 1, k + 1), P(i + 1, k), at);
            return this;
        }

        /// <summary>Normals that are smooth across gentle bends and hard across sharp edges.</summary>
        public V3[] Normals(float smoothAngle = 38f)
        {
            float limit = Cos(smoothAngle * Pi / 180f);
            int faces = Tris.Count / 3;
            var face = new V3[faces];
            var shared = new Dictionary<(int, int, int), List<int>>();
            (int, int, int) Key(V3 p) => ((int)Math.Round(p.x * 20000), (int)Math.Round(p.y * 20000), (int)Math.Round(p.z * 20000));
            for (int f = 0; f < faces; f++)
            {
                face[f] = V3.Cross(Tris[f * 3 + 1] - Tris[f * 3], Tris[f * 3 + 2] - Tris[f * 3]);
                for (int c = 0; c < 3; c++)
                {
                    var key = Key(Tris[f * 3 + c]);
                    if (!shared.TryGetValue(key, out var list)) shared[key] = list = new List<int>();
                    list.Add(f);
                }
            }
            var result = new V3[Tris.Count];
            for (int i = 0; i < Tris.Count; i++)
            {
                V3 own = face[i / 3].Unit, sum = default;
                foreach (int f in shared[Key(Tris[i])]) if (V3.Dot(face[f].Unit, own) > limit) sum += face[f];
                result[i] = sum.Unit;
            }
            return result;
        }
    }

    /// <summary>A moving piece of a model.</summary>
    public class Part
    {
        public string Name;
        public Part Parent;
        public V3 Position, Rotation; // degrees, in Unity's order
        public float Scale = 1f;
        public readonly List<Geo> Geometry = new List<Geo>();
        public Geo Add(Mat m) { var g = new Geo(m); Geometry.Add(g); return g; }
    }
}
