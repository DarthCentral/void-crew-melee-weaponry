using System;
using System.Collections.Generic;
using static VoidMelee.Model.Geo;

namespace VoidMelee.Model
{
    /// <summary>
    /// The Lifeweaver: a short scepter with a living green heart held in a silver cage, and petals that open when it heals.
    /// It points along +Z. The grip is at the origin.
    /// </summary>
    public static class LifeweaverModel
    {
        public const int Petals = 3;

        public static List<Part> Build(int mark)
        {
            var parts = new List<Part>();
            Part New(string name, Part parent, V3 at, V3 rot = default)
            {
                var p = new Part { Name = name, Parent = parent, Position = at, Rotation = rot };
                parts.Add(p);
                return p;
            }
            float top = 0.40f + 0.02f * mark;

            // ---- Grip and shaft
            Part shaft = New("Shaft", null, default);
            Geo dark = shaft.Add(Mat.GunBlack), silver = shaft.Add(Mat.Silver), gold = shaft.Add(Mat.Gold), glow = shaft.Add(Mat.LifeGlow);
            dark.Tube(t => new V3(0, 0, -0.13f + 0.30f * t), (t, a) => 0.0150f + 0.0020f * Sin(t * Pi), 20, 18);
            // A green vine wound round the grip
            glow.Tube(t => { float a = t * 26; float r = 0.0168f + 0.002f * Sin(t * Pi); return new V3(Cos(a) * r, Sin(a) * r, -0.12f + 0.27f * t); }, (t, a) => 0.0022f, 180, 6);
            foreach (float z in new[] { -0.125f, 0.02f, 0.16f })
                silver.Ring(new V3(0, 0, z), 0.0170f, 0.010f, 0.006f, 0, 0, 32);
            // Pommel: a small green bud between gold leaves
            glow.Sphere(new V3(0, 0, -0.148f), 0.013f, 10, 14);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Pi / 2 + Pi / 4;
                gold.Shard(new V3(Cos(a) * 0.006f, Sin(a) * 0.006f, -0.135f), new V3(Cos(a) * 0.5f, Sin(a) * 0.5f, -1), 0.042f, 0.007f, 4, 0.35f);
            }
            // Collar where the cage begins
            gold.Ring(new V3(0, 0, 0.175f), 0.026f, 0.014f, 0.010f, 6 + mark, 0.004f, 48);
            silver.Tube(t => new V3(0, 0, 0.17f + 0.04f * t), (t, a) => 0.020f - 0.006f * t, 6, 18);

            // ---- Cage that holds the heart
            Part cage = New("Lantern", shaft, new V3(0, 0, 0.21f));
            int ribs = 4 + mark;
            float height = top - 0.21f;
            for (int i = 0; i < ribs; i++)
            {
                float a = 2 * Pi * i / ribs;
                Geo metal = i % 2 == 0 ? cage.Add(Mat.Silver) : cage.Add(Mat.Gold);
                metal.Tube(t => { float r = 0.012f + 0.050f * Sin(t * Pi) * (1 - 0.25f * t); return new V3(Cos(a + 0.6f * t) * r, Sin(a + 0.6f * t) * r, height * t); },
                    (t, b) => 0.0042f * (1 - 0.35f * t), 26, 6);
            }
            cage.Add(Mat.Silver).Ring(new V3(0, 0, height * 0.5f), 0.056f, 0.004f, 0.004f, 0, 0, 48);
            cage.Add(Mat.Gold).Ring(new V3(0, 0, height), 0.013f, 0.006f, 0.008f, 0, 0, 24);

            Part heart = New("Heart", cage, new V3(0, 0, height * 0.5f));
            heart.Add(Mat.LifeGlow).Sphere(default, 0.030f, 14, 20, 0.15f);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Pi / 3;
                heart.Add(Mat.LifeGlow).Shard(new V3(Cos(a) * 0.012f, Sin(a) * 0.012f, 0), new V3(Cos(a), Sin(a), (i % 2 == 0 ? 0.6f : -0.6f)), 0.030f, 0.006f, 4, 0.4f);
            }

            // A ring of light that circles the heart
            Part orbit = New("Orbit", cage, new V3(0, 0, height * 0.5f));
            orbit.Add(Mat.LifeGlow).Ring(default, 0.075f, 0.0035f, 0.0025f, 0, 0, 64);
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2 * Pi / 3;
                orbit.Add(Mat.LifeGlow).Sphere(new V3(Cos(a) * 0.075f, Sin(a) * 0.075f, 0), 0.006f, 8, 10);
            }

            // ---- Petals at the tip. They open outwards when it heals.
            for (int i = 0; i < Petals; i++)
            {
                float a = 2 * Pi * i / Petals;
                Part petal = New("Petal" + i, cage, new V3(Cos(a) * 0.012f, Sin(a) * 0.012f, height), new V3(0, 0, a * 180f / Pi));
                petal.Add(Mat.Silver).Shard(default, new V3(0.30f, 0, 1), 0.085f + 0.02f * mark, 0.020f, 5, 0.55f);
                petal.Add(Mat.LifeGlow).Shard(new V3(0.004f, 0, 0.01f), new V3(0.32f, 0, 1), 0.060f + 0.015f * mark, 0.007f, 4, 0.5f);
            }
            if (mark == 3)
                cage.Add(Mat.LifeGlow).Shard(new V3(0, 0, height + 0.01f), new V3(0, 0, 1), 0.07f, 0.010f, 6, 0.4f);
            return parts;
        }
    }

    public enum LifeMode { Idle, Equip, Strike, StrikeBack, Mend, Bulwark, Fidget, Pulse }

    public static class LifeweaverPose
    {
        public static float Duration(LifeMode m) =>
            m == LifeMode.Idle ? 0 : m == LifeMode.Equip ? 0.8f : m == LifeMode.Mend ? 1.3f : m == LifeMode.Bulwark ? 1.6f : m == LifeMode.Fidget ? 2.0f : m == LifeMode.Pulse ? 0.6f : 0.55f;

        public static WeaponFrame Evaluate(LifeMode mode, float t, float life)
        {
            float Ease(float x) => WeaponFrame.Ease(x);
            float Hold(float a, float b, float c, float d) => WeaponFrame.Hold(t, a, b, c, d);
            var f = new WeaponFrame
            {
                Move = new V3(0.0015f * Sin(life * 0.8f), 0.003f * Sin(life * 1.3f), 0),
                Turn = new V3(0.6f * Sin(life * 1.3f + 0.6f), 0.5f * Sin(life * 0.7f), 0.7f * Sin(life * 0.6f)),
                Glow = 1f + 0.18f * Sin(life * 2.2f)
            };
            float open = 8f + 4f * Sin(life * 1.1f), heart = 1f + 0.08f * Sin(life * 2.2f), spin = life * 45f, cageSpin = 0f;
            switch (mode)
            {
                case LifeMode.Equip:
                {
                    float k = Ease(t / 0.5f);
                    f.Move += new V3(0.10f, -0.40f, -0.10f) * (1 - k);
                    f.Turn += new V3(70, 25, -35) * (1 - k);
                    open += 45f * Hold(0.35f, 0.5f, 0.6f, 0.78f); // Blooms once
                    f.Glow += 1.6f * Hold(0.4f, 0.5f, 0.55f, 0.8f);
                    break;
                }
                case LifeMode.Strike:
                {
                    float wind = Ease(t / 0.12f), cut = Ease((t - 0.12f) / 0.12f), back = Ease((t - 0.30f) / 0.25f);
                    f.Move += (new V3(0.10f, 0.08f, -0.05f) * (wind - cut) + new V3(-0.22f, 0.02f, 0.16f) * cut) * (1 - back);
                    f.Turn += (new V3(-15, 30, -25) * (wind - cut) + new V3(20, -40, 30) * cut) * (1 - back);
                    open += 20f * cut * (1 - back);
                    f.Glow += 1.1f * cut * (1 - back);
                    break;
                }
                case LifeMode.StrikeBack:
                {
                    float wind = Ease(t / 0.12f), cut = Ease((t - 0.12f) / 0.12f), back = Ease((t - 0.30f) / 0.25f);
                    f.Move += (new V3(-0.26f, -0.04f, 0.03f) * (wind - cut) + new V3(0.05f, 0.08f, 0.10f) * cut) * (1 - back);
                    f.Turn += (new V3(30, -45, -45) * (wind - cut) + new V3(6, 40, -20) * cut) * (1 - back);
                    open += 20f * cut * (1 - back);
                    f.Glow += 1.1f * cut * (1 - back);
                    break;
                }
                case LifeMode.Mend:
                {
                    // Raise it towards the ship, open the petals and pour light out
                    float lift = Ease(t / 0.25f), back = Ease((t - 0.95f) / 0.35f);
                    f.Move += new V3(-0.06f, 0.12f, 0.18f) * lift * (1 - back);
                    f.Turn += new V3(-28, 6, 0) * lift * (1 - back) + new V3(Sin(t * 40), Sin(t * 47), 0) * (0.8f * Hold(0.25f, 0.35f, 0.85f, 1f));
                    open += 55f * Hold(0.15f, 0.32f, 0.85f, 1.15f);
                    heart += 0.6f * Hold(0.2f, 0.35f, 0.85f, 1.1f);
                    spin += 600f * Ease((t - 0.2f) / 0.8f);
                    f.Glow += 2.6f * Hold(0.2f, 0.35f, 0.85f, 1.15f);
                    break;
                }
                case LifeMode.Bulwark:
                {
                    // Lift it high, gather light, then bring it down and let the shield wash out
                    float raise = Ease(t / 0.4f), slam = Ease((t - 0.7f) / 0.12f), back = Ease((t - 1.15f) / 0.45f);
                    f.Move += (new V3(-0.10f, 0.26f, 0.10f) * (raise - slam) + new V3(-0.08f, 0.04f, 0.26f) * slam) * (1 - back);
                    f.Turn += (new V3(-62, 8, 0) * (raise - slam) + new V3(18, 4, 0) * slam) * (1 - back);
                    open += 80f * Hold(0.3f, 0.6f, 1.0f, 1.4f);
                    heart += 0.4f * raise * (1 - slam) + 1.0f * Hold(0.7f, 0.78f, 0.9f, 1.2f);
                    spin += 1500f * Ease((t - 0.1f) / 1.0f);
                    f.Glow += (1.4f * raise + 2.6f * slam) * (1 - back);
                    break;
                }
                case LifeMode.Pulse:
                {
                    // Push the heart forwards and let a ring of light out
                    float push = Ease(t / 0.15f), back = Ease((t - 0.25f) / 0.35f);
                    f.Move += new V3(-0.04f, 0.05f, 0.12f) * push * (1 - back);
                    f.Turn += new V3(-18, 4, 0) * push * (1 - back);
                    open += 35f * push * (1 - back);
                    heart += 0.5f * push * (1 - back);
                    f.Glow += 2.0f * push * (1 - back);
                    break;
                }
                case LifeMode.Fidget:
                {
                    // Turn it over and let the cage spin once, petals fluttering
                    float show = Hold(0f, 0.4f, 1.5f, 2.0f);
                    f.Move += new V3(-0.09f, 0.05f, 0.05f) * show;
                    f.Turn += new V3(12, -22, 0) * show;
                    cageSpin = 360f * Ease((t - 0.45f) / 0.9f);
                    open += 18f * Hold(0.5f, 0.7f, 1.2f, 1.5f) * (1 + 0.3f * Sin(t * 30));
                    break;
                }
            }
            // Written for the right side, mirrored for the left hand
            f.Move *= new V3(-1, 1, 1);
            f.Turn *= new V3(1, -1, -1);
            f.Parts["Lantern"] = new PartPose(default, new V3(0, 0, cageSpin));
            f.Parts["Heart"] = new PartPose(default, new V3(life * 30f, life * 50f, 0), heart);
            f.Parts["Orbit"] = new PartPose(default, new V3(10f * Sin(life * 0.7f), 10f * Cos(life * 0.9f), spin));
            for (int i = 0; i < LifeweaverModel.Petals; i++)
                f.Parts["Petal" + i] = new PartPose(default, new V3(0, open + 3f * Sin(life * 2f + i * 2.1f), 0));
            return f;
        }
    }
}
