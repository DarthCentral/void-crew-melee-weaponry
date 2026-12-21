using System;
using System.Collections.Generic;
using static VoidMelee.Model.Geo;

namespace VoidMelee.Model
{
    /// <summary>
    /// The Thunderbringer: a split greatsword with red lightning caught between its halves.
    /// The blade points along +Z and is flat in the XZ plane. The grip is at the origin.
    /// </summary>
    public static class ThunderbringerModel
    {
        public const int Arcs = 9;

        public static List<Part> Build(int mark)
        {
            var parts = new List<Part>();
            Part New(string name, Part parent, V3 at)
            {
                var p = new Part { Name = name, Parent = parent, Position = at };
                parts.Add(p);
                return p;
            }
            float length = 0.88f + 0.07f * mark;

            // ---- Hilt
            Part hilt = New("Hilt", null, default);
            Geo gold = hilt.Add(Mat.Gold), red = hilt.Add(Mat.Crimson), silver = hilt.Add(Mat.Silver), dark = hilt.Add(Mat.GunBlack), glow = hilt.Add(Mat.RedLightning);
            dark.Tube(t => new V3(0, 0, -0.15f + 0.27f * t), (t, a) => 0.0155f + 0.0025f * Sin(t * Pi), 20, 18);
            for (int k = 0; k < 2; k++)
                red.Tube(t => { float a = t * 34 * (k == 0 ? 1 : -1) + k * Pi; float r = 0.0172f + 0.0025f * Sin(t * Pi); return new V3(Cos(a) * r, Sin(a) * r, -0.14f + 0.25f * t); }, (t, a) => 0.0036f, 220, 6);
            foreach (float z in new[] { -0.152f, -0.02f, 0.118f })
            {
                gold.Ring(new V3(0, 0, z), 0.0165f, 0.014f, 0.0065f, 0, 0, 32);
                silver.Ring(new V3(0, 0, z + 0.010f), 0.0165f, 0.004f, 0.0045f, 0, 0, 32);
            }
            // Pommel: gold talons round a red crystal
            glow.Shard(new V3(0, 0, -0.165f), new V3(0, 0, -1), 0.062f, 0.0135f, 8, 0.4f);
            for (int i = 0; i < 4 + mark; i++)
            {
                float a = 2 * Pi * i / (4 + mark);
                gold.Tube(t => new V3(Cos(a) * (0.013f + 0.013f * Sin(t * Pi * 0.85f)), Sin(a) * (0.013f + 0.013f * Sin(t * Pi * 0.85f)), -0.155f - 0.072f * t), (t, b) => 0.0052f * (1 - 0.88f * t), 16, 8);
            }

            // ---- Guard: layered wings that sweep towards the blade
            gold.Block(new V3(0, 0, 0.148f), new V3(0.085f, 0.050f, 0.050f), 0.014f, 0.006f);
            red.Block(new V3(0, 0, 0.148f), new V3(0.055f, 0.058f, 0.034f), 0.010f, 0.005f);
            foreach (float s in new[] { -1f, 1f })
            {
                int feathers = 3 + mark;
                for (int i = 0; i < feathers; i++)
                {
                    float f = i / (float)(feathers - 1), reach = 0.215f - 0.095f * f, rise = 0.045f + 0.115f * f;
                    Geo metal = i % 3 == 0 ? gold : i % 3 == 1 ? red : silver;
                    metal.Tube(t => new V3(s * (0.030f + reach * (float)Math.Pow(t, 0.8)), 0, 0.140f + 0.008f * i + rise * t * t + 0.018f * Sin(t * Pi)),
                        (t, a) => (0.0145f - 0.0015f * i) * (float)Math.Pow(1 - t, 0.62) * (Math.Abs(Cos(a)) > 0.55f ? 1f : 0.62f) + 0.0004f, 26, 10);
                }
                // Filigree scroll under each wing
                gold.Tube(t => { float a = t * 5.6f; float r = 0.027f * (1 - 0.78f * t); return new V3(s * (0.074f + Cos(a) * r), 0, 0.112f + Sin(a) * r); }, (t, b) => 0.0042f * (1 - 0.5f * t), 48, 8);
                silver.Sphere(new V3(s * 0.074f, 0, 0.112f), 0.0065f, 10, 12);
            }
            // Storm heart in the middle of the guard, on both faces
            foreach (float s in new[] { -1f, 1f })
            {
                glow.Sphere(new V3(0, s * 0.026f, 0.148f), 0.0165f, 14, 20);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Pi / 4;
                    gold.Tube(t => new V3(Cos(a) * (0.0215f - 0.008f * t), s * (0.026f + 0.0165f * t), 0.148f + Sin(a) * (0.0215f - 0.008f * t)), (t, b) => 0.0032f * (1 - 0.7f * t), 8, 6);
                }
            }
            Part halo = New("Halo", hilt, new V3(0, 0, 0.215f));
            halo.Add(Mat.Gold).Ring(default, 0.074f, 0.008f, 0.0065f, 12, 0.006f, 96);
            halo.Add(Mat.RedLightning).Ring(default, 0.0715f, 0.0045f, 0.003f, 0, 0, 64);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Pi / 3;
                halo.Add(Mat.Silver).Shard(new V3(Cos(a) * 0.080f, Sin(a) * 0.080f, -0.012f), new V3(Cos(a) * 0.35f, Sin(a) * 0.35f, 1), 0.052f, 0.0062f, 4, 0.3f);
            }

            // ---- Blade halves
            foreach (float s in new[] { -1f, 1f })
            {
                Part half = New(s < 0 ? "HalfL" : "HalfR", hilt, new V3(0, 0, 0.175f));
                float gap = 0.0125f, w = 0.046f + 0.004f * mark;
                float shift = s < 0 ? 0 : 0.045f; // One half is a little longer
                float Outer(float t) => gap + w * (0.80f + 0.35f * Sin(t * Pi * 0.9f + 0.3f)) * (float)Math.Pow(Math.Max(0, 1 - Math.Pow(t, 5)), 0.6) + (t > 0.10f && t < 0.86f ? 0.013f * (1 - ((t * (8 + mark)) % 1f)) : 0);
                float Inner(float t) => gap + 0.004f * Sin(t * 30) * (t < 0.9f ? 1 : 0) - (t > 0.86f ? (t - 0.86f) / 0.14f * (gap - 0.002f) : 0);
                half.Add(Mat.Silver).HalfBlade(s, 0, length + shift, 110, Inner, Outer, t => 0.0105f * (1 - 0.55f * t));
                // Crimson inlay and gold line on both faces
                foreach (float side in new[] { -1f, 1f })
                {
                    half.Add(Mat.Crimson).Tube(t => { float u = 0.03f + 0.78f * t; return new V3(s * (gap + w * 0.36f + 0.002f * Sin(u * 18)), side * (0.0100f * (1 - 0.55f * u)), u * (length + shift)); }, (t, a) => 0.0088f * (1 - 0.65f * t), 60, 10, true, 0.42f);
                    half.Add(Mat.Gold).Tube(t => { float u = 0.02f + 0.86f * t; return new V3(s * (gap + w * 0.62f * (1 - 0.35f * u)), side * (0.0088f * (1 - 0.55f * u)), u * (length + shift)); }, (t, a) => 0.0022f, 60, 7);
                    for (int i = 0; i < 6 + mark; i++)
                    {
                        float u = 0.08f + 0.62f * i / (5 + mark);
                        half.Add(Mat.RedLightning).Shard(new V3(s * (gap + w * 0.36f), side * (0.0135f * (1 - 0.5f * u)), u * (length + shift) - 0.013f), new V3(0, 0, 1), 0.027f, 0.0032f, 4, 0.5f);
                    }
                }
                // Gold brackets that hold the halves
                Geo bracket = half.Add(Mat.Gold);
                for (int i = 0; i < 2 + mark; i++)
                    bracket.Block(new V3(s * (gap + w * 0.38f), 0, 0.035f + i * 0.042f), new V3(w * 0.72f, 0.028f - 0.002f * i, 0.013f), 0.005f, 0.003f);
                // Hooked barbs near the hilt
                for (int i = 0; i < 1 + mark; i++)
                    half.Add(Mat.Silver).Tube(t => new V3(s * (gap + w * 0.8f + 0.050f * t), 0, 0.05f + 0.055f * i - 0.052f * t * t), (t, a) => 0.0082f * (1 - t) * (Math.Abs(Cos(a)) > 0.5f ? 1 : 0.5f) + 0.0004f, 14, 8);
            }

            // ---- Lightning
            Part core = New("Core", hilt, new V3(0, 0, 0.17f));
            core.Add(Mat.RedLightning).Bolt(default, new V3(0.01f, 0, length + 0.02f), 0.0062f, 0.0085f, 26, 3);
            for (int i = 0; i < Arcs; i++)
            {
                float z = 0.05f + (length - 0.12f) * i / (Arcs - 1), s = i % 2 == 0 ? 1 : -1;
                Part arc = New("Arc" + i, hilt, new V3(0, 0, 0.175f + z));
                Geo g = arc.Add(Mat.RedLightning);
                g.Bolt(default, new V3(s * (0.10f + 0.03f * mark), 0.045f * Sin(i * 2.2f), 0.07f), 0.0030f, 0.017f, 7, i * 5 + 1);
                g.Bolt(new V3(s * 0.045f, 0.01f, 0.03f), new V3(s * 0.085f, -0.05f, -0.045f), 0.0020f, 0.011f, 4, i * 5 + 2);
            }
            return parts;
        }
    }

    public enum SwordMode { Idle, Equip, Slash, SlashBack, Impale, Storm, Fidget }

    public static class ThunderbringerPose
    {
        public static float Duration(SwordMode m) => m == SwordMode.Idle ? 0 : m == SwordMode.Equip ? 0.9f : m == SwordMode.Impale ? 1.35f : m == SwordMode.Storm ? 2.6f : m == SwordMode.Fidget ? 1.9f : 0.62f;

        public static WeaponFrame Evaluate(SwordMode mode, float t, float life)
        {
            float Ease(float x) => WeaponFrame.Ease(x);
            float Hold(float a, float b, float c, float d) => WeaponFrame.Hold(t, a, b, c, d);
            var f = new WeaponFrame
            {
                Move = new V3(0.0015f * Sin(life * 0.8f), 0.003f * Sin(life * 1.4f), 0),
                Turn = new V3(0.6f * Sin(life * 1.4f + 0.6f), 0.5f * Sin(life * 0.7f), 0.7f * Sin(life * 0.6f)),
                Glow = 1f + 0.25f * Sin(life * 9f) * Sin(life * 2.3f)
            };
            float open = 0.0025f + 0.0025f * Sin(life * 1.9f), wild = 0.25f, haloSpin = life * 60, haloSlide = 0, twist = 0;
            switch (mode)
            {
                case SwordMode.Equip:
                {
                    float k = Ease(t / 0.5f);
                    f.Move += new V3(0.12f, -0.42f, -0.1f) * (1 - k);
                    f.Turn += new V3(75, 30, -40) * (1 - k);
                    open += 0.045f * Hold(0.35f, 0.5f, 0.62f, 0.72f); // Halves snap apart, then shut
                    wild += Hold(0.4f, 0.5f, 0.75f, 0.9f);
                    haloSlide = 0.25f * (1 - Ease((t - 0.35f) / 0.35f));
                    f.Glow += 1.8f * Hold(0.45f, 0.55f, 0.6f, 0.9f);
                    break;
                }
                case SwordMode.Slash:
                {
                    float wind = Ease(t / 0.15f), cut = Ease((t - 0.15f) / 0.13f), back = Ease((t - 0.34f) / 0.28f);
                    f.Move += (new V3(0.12f, 0.10f, -0.06f) * (wind - cut) + new V3(-0.26f, 0.03f, 0.18f) * cut) * (1 - back);
                    f.Turn += (new V3(-18, 34, -30) * (wind - cut) + new V3(17, -50, 40) * cut) * (1 - back);
                    wild += 0.9f * cut * (1 - back);
                    f.Glow += 1.3f * cut * (1 - back);
                    break;
                }
                case SwordMode.SlashBack:
                {
                    float wind = Ease(t / 0.14f), cut = Ease((t - 0.14f) / 0.14f), back = Ease((t - 0.34f) / 0.28f);
                    f.Move += (new V3(-0.32f, -0.05f, 0.03f) * (wind - cut) + new V3(0.05f, 0.09f, 0.10f) * cut) * (1 - back);
                    f.Turn += (new V3(36, -52, -60) * (wind - cut) + new V3(8, 48, -28) * cut) * (1 - back);
                    wild += 0.9f * cut * (1 - back);
                    f.Glow += 1.3f * cut * (1 - back);
                    break;
                }
                case SwordMode.Impale:
                {
                    // Lift, flip point-down, drive it in, twist, and let the lightning loose inside
                    float lift = Ease(t / 0.24f), stab = Ease((t - 0.28f) / 0.09f), back = Ease((t - 0.98f) / 0.35f);
                    twist = 90 * Ease((t - 0.46f) / 0.16f) * (1 - back);
                    f.Move += (new V3(-0.14f, 0.30f, 0.12f) * (lift - stab) + new V3(-0.17f, 0.10f, 0.34f) * stab) * (1 - back);
                    f.Turn += new V3(112 * lift + 14 * stab, 0, 0) * (1 - back) + new V3(Sin(t * 70), Sin(t * 83), 0) * (1.6f * Hold(0.38f, 0.45f, 0.9f, 1f));
                    open += 0.020f * Hold(0.5f, 0.62f, 0.9f, 1.05f);
                    wild += 1.3f * Hold(0.38f, 0.46f, 0.95f, 1.15f);
                    haloSpin += 900 * Ease((t - 0.4f) / 0.6f);
                    f.Glow += 2.2f * Hold(0.36f, 0.42f, 0.9f, 1.15f);
                    break;
                }
                case SwordMode.Storm:
                {
                    // Raise it, let the halves open and the charge build, then swing the storm down
                    float raise = Ease(t / 0.45f), charge = Ease((t - 0.3f) / 1.2f), strike = Ease((t - 1.62f) / 0.11f), back = Ease((t - 2.1f) / 0.45f);
                    f.Move += (new V3(-0.16f, 0.06f, 0.34f) * (raise - strike) + new V3(-0.18f, 0.06f, 0.36f) * strike) * (1 - back);
                    f.Move += new V3(Sin(t * 67), Sin(t * 59 + 1), 0) * (0.007f * (charge - strike));
                    f.Turn += (new V3(-8, 14, 0) * (raise - strike) + new V3(58, 8, 0) * strike) * (1 - back);
                    open += 0.044f * (charge - Ease((t - 1.75f) / 0.25f));
                    wild += 1.7f * charge * (1 - back);
                    haloSpin += 1500 * charge * charge;
                    haloSlide = 0.45f * charge * (1 - Ease((t - 1.62f) / 0.2f));
                    f.Glow += (1.6f * charge + 2.2f * strike) * (1 - back);
                    break;
                }
                case SwordMode.Fidget:
                {
                    // Roll the wrist and inspect both faces
                    float show = Hold(0f, 0.4f, 1.45f, 1.9f);
                    f.Move += new V3(-0.10f, 0.05f, 0.05f) * show;
                    f.Turn += new V3(10, -24, 0) * show;
                    twist = 360 * Ease((t - 0.45f) / 0.85f);
                    open += 0.014f * Hold(0.5f, 0.75f, 1.05f, 1.3f);
                    wild += 0.4f * show;
                    break;
                }
            }
            // Written for the right side, mirrored for the left hand
            f.Move *= new V3(-1, 1, 1);
            f.Turn *= new V3(1, -1, -1);
            f.Parts["HalfL"] = new PartPose(new V3(-open, 0, 0), new V3(0, -open * 110, 0));
            f.Parts["HalfR"] = new PartPose(new V3(open, 0, 0), new V3(0, open * 110, 0));
            f.Parts["Halo"] = new PartPose(new V3(0, 0, haloSlide), new V3(0, 0, haloSpin));
            f.Parts["Hilt"] = new PartPose(default, new V3(0, 0, twist));
            f.Parts["Core"] = new PartPose(default, new V3(0, 0, (float)Math.Floor(life * 24) * 137f), 1f);
            for (int i = 0; i < ThunderbringerModel.Arcs; i++)
            {
                // Each arc jumps to a new angle about 14 times a second and only sometimes shows
                float step = (float)Math.Floor(life * 14 + i * 0.37f);
                double n = Math.Sin(step * 12.9898 + i * 78.233) * 43758.5453;
                float r = (float)(n - Math.Floor(n));
                f.Parts["Arc" + i] = new PartPose(default, new V3(0, 0, r * 720), r < wild ? 0.6f + Math.Min(1.1f, 0.5f * wild) * r : 0.001f);
            }
            return f;
        }
    }
}
