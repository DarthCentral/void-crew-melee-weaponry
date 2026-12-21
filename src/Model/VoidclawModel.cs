using System;
using System.Collections.Generic;
using static VoidMelee.Model.Geo;

namespace VoidMelee.Model
{
    /// <summary>
    /// The Voidclaw: a gauntlet of raw void held together by layered armour, ending in metal talons.
    /// Points along +Z, back of the hand facing +Y. Units are metres. Higher marks grow more armour, spikes and shards.
    /// </summary>
    public static class VoidclawModel
    {
        public static readonly string[] Fingers = { "Thumb", "Index", "Middle", "Ring", "Little" };

        public static List<Part> Build(int mark)
        {
            var parts = new List<Part>();
            Part New(string name, Part parent, V3 at, V3 rot = default)
            {
                var p = new Part { Name = name, Parent = parent, Position = at, Rotation = rot };
                parts.Add(p);
                return p;
            }

            // ---- Forearm: void flesh with glowing veins, wrapped in overlapping plates
            Part arm = New("Arm", null, default);
            arm.Add(Mat.VoidFlesh).Tube(t => new V3(0, 0, -0.40f + 0.40f * t),
                (t, a) => (0.066f - 0.018f * t + 0.012f * Sin(t * Pi)) * (1 + 0.07f * Sin(3 * a + 9 * t) + 0.04f * Sin(7 * a - 14 * t)), 40, 40);
            Geo veins = arm.Add(Mat.VoidGlow);
            for (int i = 0; i < 9; i++)
            {
                float start = i * 2 * Pi / 9, twist = i % 2 == 0 ? 1.5f : -1.1f;
                veins.Tube(t =>
                {
                    float a = start + twist * t + 0.22f * Sin(t * 17 + i), r = 0.069f - 0.017f * t + 0.012f * Sin(t * Pi);
                    return new V3(Cos(a) * r, Sin(a) * r, -0.395f + 0.385f * t);
                }, (t, a) => 0.0042f * (0.55f + 0.45f * Sin(t * 21 + i * 2)), 44, 6);
            }

            Geo armor = arm.Add(Mat.DarkArmor), trim = arm.Add(Mat.Trim), metal = arm.Add(Mat.ClawMetal);
            int layers = 3 + mark;
            for (int i = 0; i < layers; i++)
            {
                float f = i / (float)(layers - 1), z = -0.37f + 0.27f * f, r = 0.083f - 0.017f * f;
                armor.Plate(z, z + 0.085f, Pi * 0.17f, Pi * 0.83f, r, r - 0.004f, 0.0075f, 0.042f, 0.014f, 0.013f);
                trim.Plate(z + 0.004f, z + 0.080f, Pi * 0.462f, Pi * 0.538f, r + 0.0165f, r + 0.0125f, 0.005f, 0.036f, 0.014f, 0.004f);
                foreach (float side in new[] { -0.02f, 1.02f })
                    armor.Plate(z + 0.02f, z + 0.088f, Pi * (side - 0.15f), Pi * (side + 0.15f), r - 0.004f, r - 0.007f, 0.006f, 0.026f, 0.009f, 0.005f);
                // Rivets along the plate edges
                foreach (float a in new[] { 0.24f, 0.33f, 0.67f, 0.76f })
                    metal.Sphere(new V3(Cos(a * Pi) * (r + 0.0085f), Sin(a * Pi) * (r + 0.0085f), z + 0.016f), 0.0036f, 6, 8);
            }
            armor.Plate(-0.36f, -0.10f, Pi * 1.28f, Pi * 1.72f, 0.074f, 0.060f, 0.006f, 0.03f, 0f, 0.004f);

            // Swept-back spine of blades
            for (int i = 0; i < 3 + mark * 2; i++)
            {
                float f = i / (float)(2 + mark * 2), size = (0.055f + 0.018f * mark) * (1 - 0.45f * f);
                metal.Tube(t => new V3(0, 0.094f - 0.02f * f + size * (0.95f * t), -0.335f + 0.245f * f - size * 0.95f * t * t),
                    (t, a) => 0.0125f * (1 - t) * (1 - 0.35f * f) * (Math.Abs(Cos(a)) > 0.5f ? 0.42f : 1f) + 0.0004f, 14, 8);
            }
            // Elbow fins
            foreach (float s in new[] { -1f, 1f })
                for (int i = 0; i < 1 + mark; i++)
                    metal.Tube(t => new V3(s * (0.060f + 0.012f * Math.Min(1, i) + 0.062f * t), 0.022f - 0.020f * i, -0.31f + 0.045f * i - (0.13f - 0.02f * i) * t * t),
                        (t, a) => 0.0125f * (1 - t) * (Math.Abs(Sin(a)) > 0.5f ? 1f : 0.45f) + 0.0004f, 14, 8);

            // Cuff and wrist machinery
            trim.Ring(new V3(0, 0, -0.392f), 0.070f, 0.026f, 0.018f, 0, 0);
            metal.Ring(new V3(0, 0, -0.374f), 0.075f, 0.011f, 0.018f, 0, 0);
            trim.Ring(new V3(0, 0, -0.012f), 0.046f, 0.016f, 0.011f, 0, 0);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Pi / 3 + 0.3f;
                trim.Tube(t => new V3(Cos(a + 0.25f * t) * (0.062f - 0.004f * t + 0.012f * Sin(t * Pi)), Sin(a + 0.25f * t) * (0.062f - 0.004f * t + 0.012f * Sin(t * Pi)), -0.105f + 0.10f * t),
                    (t, b) => 0.0042f + 0.0007f * Sin(t * 90), 40, 8);
            }

            Part wrist = New("WristRing", arm, new V3(0, 0, 0.004f));
            wrist.Add(Mat.ClawMetal).Ring(default, 0.052f, 0.015f, 0.008f, 14, 0.006f, 112);
            wrist.Add(Mat.VoidGlow).Ring(default, 0.0505f, 0.019f, 0.0045f, 0, 0);

            // ---- Hand
            Part hand = New("Hand", arm, new V3(0, 0, 0.010f));
            hand.Scale = 1.38f;
            hand.Add(Mat.VoidFlesh).Tube(t => new V3(0, -0.002f, 0.118f * t),
                (t, a) => (0.040f + 0.013f * Sin(Math.Min(1f, t * 1.15f) * Pi * 0.62f)) * (1 + 0.035f * Sin(5 * a + 8 * t)), 20, 32, true, 0.62f);
            Geo handArmor = hand.Add(Mat.DarkArmor), handTrim = hand.Add(Mat.Trim), handMetal = hand.Add(Mat.ClawMetal), handGlow = hand.Add(Mat.VoidGlow);
            handArmor.Plate(0.006f, 0.072f, Pi * 0.16f, Pi * 0.84f, 0.050f, 0.055f, 0.007f, 0.028f, 0.004f, 0.004f, new V3(0, -0.017f, 0));
            handArmor.Plate(0.058f, 0.098f, Pi * 0.18f, Pi * 0.82f, 0.051f, 0.056f, 0.006f, 0.016f, 0.006f, 0.002f, new V3(0, -0.021f, 0));
            handArmor.Plate(0.016f, 0.100f, Pi * 1.25f, Pi * 1.75f, 0.034f, 0.034f, 0.005f, 0.01f, 0f, 0f);
            // Void core held by four prongs
            Part core = New("Core", hand, new V3(0, 0.049f, 0.046f));
            core.Add(Mat.VoidGlow).Sphere(default, 0.0185f, 18, 26, 0.22f);
            handTrim.Tube(t => { float a = 2 * Pi * t; return new V3(Cos(a) * 0.0245f, 0.044f, 0.046f + Sin(a) * 0.0245f); }, (t, a) => 0.0048f, 48, 8, false);
            for (int i = 0; i < 4 + mark; i++)
            {
                float a = 2 * Pi * i / (4 + mark) + 0.4f;
                handMetal.Tube(t => new V3(Cos(a) * (0.027f + 0.006f * Sin(t * Pi) - 0.017f * t * t), 0.040f + 0.036f * t, 0.046f + Sin(a) * (0.027f + 0.006f * Sin(t * Pi) - 0.017f * t * t)),
                    (t, b) => 0.0046f * (1 - t) + 0.0004f, 14, 7);
            }
            // Runes on the palm
            for (int i = 0; i < 5; i++)
                handGlow.Tube(t => { float a = i * 1.257f + t * 0.95f; return new V3(Cos(a) * (0.012f + 0.007f * (i % 2)), -0.0335f - 0.0055f, 0.056f + Sin(a) * (0.012f + 0.007f * (i % 2))); }, (t, b) => 0.0017f, 14, 5);

            // ---- Fingers: three joints each, void inside, plated outside, metal talon at the end
            float[] fx = { 0.043f, 0.0335f, 0.0115f, -0.0115f, -0.0325f };
            float[] fz = { 0.034f, 0.113f, 0.119f, 0.115f, 0.104f };
            float[] len = { 0.88f, 1.0f, 1.12f, 1.03f, 0.84f };
            for (int f = 0; f < 5; f++)
            {
                bool thumb = f == 0;
                Part joint = hand;
                V3 at = new V3(fx[f], thumb ? -0.012f : 0.002f, fz[f]);
                float width = thumb ? 0.0150f : 0.0135f - 0.0010f * Math.Abs(f - 2);
                for (int j = 0; j < 3; j++)
                {
                    float l = len[f] * (j == 0 ? 0.050f : j == 1 ? 0.040f : 0.030f), w = width * (1 - 0.13f * j);
                    joint = New(Fingers[f] + j, joint, at);
                    joint.Add(Mat.VoidFlesh).Tube(t => new V3(0, 0, l * t), (t, a) => w * (0.80f + 0.10f * Sin(t * Pi)) * (1 + 0.05f * Sin(4 * a + 6 * t)), 12, 18);
                    joint.Add(Mat.VoidGlow).Sphere(default, w * 0.90f, 10, 16);
                    Geo plate = joint.Add(Mat.DarkArmor), edge = joint.Add(Mat.Trim), rivet = joint.Add(Mat.ClawMetal);
                    plate.Plate(l * 0.10f, l * 0.78f, Pi * 0.08f, Pi * 0.92f, w * 0.98f, w * 0.93f, 0.0036f, l * 0.30f, 0.0032f, 0.0030f);
                    edge.Plate(l * 0.16f, l * 0.72f, Pi * 0.42f, Pi * 0.58f, w * 1.0f + 0.0055f, w * 0.95f + 0.0050f, 0.0024f, l * 0.26f, 0.0032f, 0.0010f);
                    foreach (float s in new[] { -1f, 1f }) rivet.Sphere(new V3(s * w * 1.02f, 0, 0), w * 0.36f, 8, 10);
                    if (j < 2) rivet.Tube(t => new V3(0, w * 1.0f + 0.004f + (0.012f + 0.004f * mark) * t, l * 0.45f - 0.013f * t * t), (t, a) => 0.0038f * (1 - t) + 0.0003f, 10, 6);
                    at = new V3(0, 0, l);
                    if (j == 2)
                    {
                        float claw = (0.072f + 0.011f * mark) * len[f];
                        edge.Ring(new V3(0, 0, l * 0.92f), w * 0.72f, 0.0085f, w * 0.42f, 0, 0, 24);
                        // Curved blade: sharp underneath, thick on top
                        rivet.Tube(t => new V3(0, 0.0035f * Sin(t * Pi) - claw * 0.42f * t * t, l * 0.9f + claw * (t - 0.17f * t * t)),
                            (t, a) => w * 1.02f * (float)Math.Pow(1 - t, 0.72) * (0.50f + 0.30f * Math.Abs(Sin(a)) + (Sin(a) < 0 ? 0.34f * (float)Math.Pow(-Sin(a), 4) : 0f)) + 0.0003f, 26, 16);
                        joint.Add(Mat.VoidGlow).Tube(t => new V3(0, w * 0.70f * (float)Math.Pow(1 - t * 0.72f, 0.72) + 0.0035f * Sin(t * 0.72f * Pi) - claw * 0.42f * t * t * 0.518f, l * 0.96f + claw * (t * 0.72f - 0.17f * t * t * 0.518f)),
                            (t, a) => 0.0019f * (1 - 0.8f * t), 16, 6);
                    }
                }
            }

            // ---- Void smoke-like tendrils at the elbow, and shards that orbit the arm
            for (int i = 0; i < 5 + mark; i++)
            {
                float a = 2 * Pi * i / (5 + mark);
                Part tendril = New("Tendril" + i, arm, new V3(Cos(a) * 0.052f, Sin(a) * 0.052f, -0.395f));
                float reach = 0.13f + 0.035f * (i % 3) + 0.02f * mark;
                (i % 2 == 0 ? tendril.Add(Mat.VoidGlow) : tendril.Add(Mat.VoidFlesh)).Tube(
                    t => new V3(Cos(a) * 0.035f * t + 0.020f * t * Sin(t * 7 + i), Sin(a) * 0.035f * t + 0.020f * t * Cos(t * 6 + i * 2), -reach * t),
                    (t, b) => 0.0135f * (float)Math.Pow(1 - t, 0.8) * (1 + 0.25f * Sin(t * 16 + i)) + 0.0003f, 30, 9);
            }
            Part orbit = New("Orbit", arm, new V3(0, 0, -0.19f));
            int shards = 4 + 3 * mark;
            for (int i = 0; i < shards; i++)
            {
                float a = 2 * Pi * i / shards, r = 0.142f + 0.017f * Sin(i * 2.4f);
                orbit.Add(i % 3 == 0 ? Mat.VoidFlesh : Mat.VoidGlow).Shard(new V3(Cos(a) * r, Sin(a) * r, 0.065f * Sin(i * 1.9f)),
                    new V3(-Sin(a) * 0.3f, Cos(a) * 0.3f, -1f), 0.030f + 0.012f * (i % 3), 0.0058f);
            }
            return parts;
        }
    }
}
