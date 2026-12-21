using System;
using System.Collections.Generic;
using static VoidMelee.Model.Geo;

namespace VoidMelee.Model
{
    /// <summary>The Siege Hammer: an arm-mounted hydraulic ram fed by a drum of shells. The head points along +Z.</summary>
    public static class SiegeHammerModel
    {
        public static List<Part> Build(int mark)
        {
            var parts = new List<Part>();
            Part New(string name, Part parent, V3 at)
            {
                var p = new Part { Name = name, Parent = parent, Position = at };
                parts.Add(p);
                return p;
            }

            // ---- Arm housing
            Part arm = New("Arm", null, default);
            Geo black = arm.Add(Mat.GunBlack), grey = arm.Add(Mat.GunGrey), steel = arm.Add(Mat.BareSteel), hot = arm.Add(Mat.Plasma);
            black.Block(new V3(0, 0, -0.17f), new V3(0.135f, 0.125f, 0.42f), 0.030f, 0.012f);
            grey.Block(new V3(0, 0.052f, -0.19f), new V3(0.095f, 0.052f, 0.33f), 0.014f, 0.010f);
            black.Block(new V3(0, 0.078f, -0.21f), new V3(0.058f, 0.024f, 0.25f), 0.008f, 0.006f);
            for (int i = 0; i < 5; i++) // Cooling ribs, with heat showing between them
            {
                grey.Block(new V3(0, 0.088f, -0.30f + i * 0.042f), new V3(0.074f, 0.020f, 0.020f), 0.005f, 0.003f);
                if (i < 4) hot.Block(new V3(0, 0.0895f, -0.279f + i * 0.042f), new V3(0.050f, 0.004f, 0.011f), 0.001f, 0.001f);
            }
            foreach (float s in new[] { -1f, 1f })
            {
                // Side armour: stacked slabs with bolts
                for (int i = 0; i < 3; i++)
                {
                    float z = -0.30f + i * 0.115f;
                    grey.Block(new V3(s * 0.073f, -0.002f, z), new V3(0.018f, 0.088f - 0.008f * i, 0.098f), 0.006f, 0.005f);
                    black.Block(new V3(s * 0.082f, -0.002f, z), new V3(0.010f, 0.050f, 0.066f), 0.003f, 0.003f);
                    foreach (float y in new[] { -0.034f, 0.030f })
                        foreach (float dz in new[] { -0.038f, 0.038f })
                            steel.Rod(new V3(s * 0.080f, y, z + dz), new V3(s * 0.087f, y, z + dz), 0.0052f, 6);
                }
                // Hydraulic cylinders. Their rods are on the moving head.
                float x = s * 0.089f;
                black.Rod(new V3(x, 0.052f, -0.30f), new V3(x, 0.052f, -0.02f), 0.0195f, 20);
                foreach (float z in new[] { -0.30f, -0.16f, -0.025f }) grey.Ring(new V3(x, 0.052f, z), 0.0185f, 0.020f, 0.0065f, 0, 0, 24);
                steel.Ring(new V3(x, 0.052f, -0.012f), 0.0125f, 0.010f, 0.0050f, 0, 0, 24);
                // Hoses
                for (int k = 0; k < 2; k++)
                    black.Tube(t => new V3(s * (0.055f + 0.055f * Sin(t * Pi)), -0.045f - 0.024f * Sin(t * Pi) - 0.012f * k, -0.35f + 0.018f * k + 0.33f * t), (t, a) => 0.0070f + 0.0011f * Sin(t * 130), 90, 9);
            }
            // Rear plate and grip bar
            grey.Block(new V3(0, 0, -0.385f), new V3(0.150f, 0.140f, 0.030f), 0.032f, 0.007f);
            steel.Rod(new V3(-0.048f, -0.080f, -0.10f), new V3(0.048f, -0.080f, -0.10f), 0.0125f, 14);
            foreach (float s in new[] { -1f, 1f }) grey.Block(new V3(s * 0.052f, -0.072f, -0.10f), new V3(0.014f, 0.040f, 0.034f), 0.004f, 0.003f);

            // ---- Exhaust nozzles that push you forward
            int nozzles = 2 + mark * 2;
            for (int i = 0; i < nozzles; i++)
            {
                float a = 2 * Pi * i / nozzles + Pi / 4;
                Part nozzle = New("Nozzle" + i, arm, new V3(Cos(a) * 0.045f, Sin(a) * 0.042f, -0.395f));
                nozzle.Add(Mat.GunBlack).Tube(t => new V3(0, 0, -0.068f * t), (t, b) => 0.0125f + 0.0095f * t * t, 10, 18, false);
                nozzle.Add(Mat.GunGrey).Ring(new V3(0, 0, -0.066f), 0.0205f, 0.007f, 0.0045f, 0, 0, 24);
                nozzle.Add(Mat.GunGrey).Ring(new V3(0, 0, -0.012f), 0.0125f, 0.010f, 0.0045f, 0, 0, 24);
                nozzle.Add(Mat.GunBlack).Rod(new V3(0, 0, -0.052f), new V3(0, 0, -0.056f), 0.0155f, 18); // Dark inside until it fires
                Part flame = New("Flame" + i, nozzle, new V3(0, 0, -0.062f));
                flame.Scale = 0.001f; // Off unless an attack lights it
                flame.Add(Mat.Plasma).Tube(t => new V3(0, 0, -0.20f * t), (t, b) => 0.0165f * (float)Math.Pow(1 - t, 0.7) * (1 + 0.16f * Sin(4 * b + t * 9)) + 0.0004f, 16, 14);
            }

            // ---- Shell drum
            int shells = 5 + mark;
            Part drum = New("Drum", arm, new V3(0, -0.098f, -0.225f));
            Geo d = drum.Add(Mat.GunGrey), db = drum.Add(Mat.GunBlack), ds = drum.Add(Mat.BareSteel);
            d.Rod(new V3(0, 0, -0.070f), new V3(0, 0, 0.070f), 0.0300f, 28);
            foreach (float z in new[] { -0.066f, 0.066f }) db.Ring(new V3(0, 0, z), 0.030f, 0.016f, 0.0320f, shells, 0.0045f, shells * 12);
            ds.Rod(new V3(0, 0, -0.084f), new V3(0, 0, 0.086f), 0.0105f, 12);
            for (int i = 0; i < shells; i++)
            {
                float a = 2 * Pi * i / shells;
                V3 c = new V3(Cos(a) * 0.0455f, Sin(a) * 0.0455f, 0);
                ds.Tube(t => c + new V3(0, 0, -0.058f + 0.116f * t), (t, b) => 0.0128f * (t < 0.62f ? 1 : 0.90f) * (t > 0.8f ? (float)Math.Sqrt(Math.Max(0, 1 - Math.Pow((t - 0.8f) / 0.205f, 2))) : 1), 24, 14);
                db.Ring(c + new V3(0, 0, -0.054f), 0.0126f, 0.006f, 0.0018f, 0, 0, 16);
            }
            grey.Block(new V3(0, -0.066f, -0.325f), new V3(0.070f, 0.060f, 0.026f), 0.012f, 0.004f);
            Part shell = New("Shell", arm, new V3(0.075f, -0.05f, -0.13f));
            shell.Add(Mat.BareSteel).Tube(t => new V3(0, 0, -0.030f + 0.060f * t), (t, b) => 0.0128f, 8, 14);
            shell.Add(Mat.GunBlack).Ring(new V3(0, 0, -0.026f), 0.0128f, 0.006f, 0.0022f, 0, 0, 16);

            // ---- The ram
            Part head = New("Head", arm, new V3(0, 0, 0.045f));
            Geo hb = head.Add(Mat.GunBlack), hg = head.Add(Mat.GunGrey), hs = head.Add(Mat.BareSteel), hh = head.Add(Mat.Plasma);
            hs.Rod(new V3(0, 0.004f, -0.29f), new V3(0, 0.004f, 0.03f), 0.036f, 28);
            for (int i = 0; i < 4; i++) hg.Ring(new V3(0, 0.004f, -0.035f + i * 0.014f), 0.036f, 0.008f, 0.0075f, 0, 0, 32);
            foreach (float s in new[] { -1f, 1f }) hs.Rod(new V3(s * 0.089f, 0.052f, -0.28f), new V3(s * 0.089f, 0.052f, 0.03f), 0.0105f, 16);
            float w = 0.215f + 0.015f * mark, h = 0.185f + 0.010f * mark;
            hg.Block(new V3(0, 0.004f, 0.032f), new V3(w * 0.96f, h * 0.88f, 0.034f), 0.034f, 0.008f);
            hb.Block(new V3(0, 0.004f, 0.108f), new V3(w, h, 0.130f), 0.040f, 0.014f);
            hg.Block(new V3(0, 0.004f, 0.182f), new V3(w * 1.07f, h * 1.07f, 0.034f), 0.044f, 0.010f);
            // Striking face: a grid of breaker teeth
            hs.Block(new V3(0, 0.004f, 0.203f), new V3(w * 0.90f, h * 0.90f, 0.020f), 0.036f, 0.006f);
            for (int i = -2; i <= 2; i++)
                for (int k = -1; k <= 1; k++)
                {
                    float px = i * w * 0.165f, py = 0.004f + k * h * 0.255f, tooth = 0.022f + 0.005f * mark;
                    var o = new V3[4];
                    for (int c = 0; c < 4; c++) o[c] = new V3(px + Cos(c * Pi / 2 + Pi / 4) * 0.019f, py + Sin(c * Pi / 2 + Pi / 4) * 0.023f, 0);
                    hs.Prism(o, 0.208f, 0.208f + tooth, 0.002f, 0.25f);
                }
            // Side cheeks, straps, bolts and heat slots
            foreach (float s in new[] { -1f, 1f })
            {
                hg.Block(new V3(s * (w * 0.5f + 0.004f), 0.004f, 0.105f), new V3(0.022f, h * 0.60f, 0.100f), 0.007f, 0.006f);
                for (int i = 0; i < 3; i++) hh.Block(new V3(s * (w * 0.5f + 0.0148f), 0.004f, 0.075f + i * 0.030f), new V3(0.0035f, h * 0.40f, 0.010f), 0.001f, 0.001f);
                foreach (float y in new[] { -1f, 1f })
                {
                    hb.Block(new V3(s * w * 0.27f, 0.004f + y * (h * 0.5f + 0.004f), 0.108f), new V3(0.048f, 0.022f, 0.115f), 0.007f, 0.006f);
                    foreach (float z in new[] { 0.070f, 0.108f, 0.146f })
                        hs.Rod(new V3(s * w * 0.27f, 0.004f + y * (h * 0.5f + 0.012f), z), new V3(s * w * 0.27f, 0.004f + y * (h * 0.5f + 0.021f), z), 0.0078f, 6);
                }
            }
            for (int i = 0; i < 4; i++) hh.Block(new V3(0, 0.004f + h * 0.5f + 0.0005f, 0.066f + i * 0.027f), new V3(w * 0.22f, 0.005f, 0.011f), 0.001f, 0.001f);
            // Mk 2 and 3 add siege spikes to the corners
            if (mark > 1)
                for (int i = 0; i < 4 * (mark - 1); i++)
                {
                    float a = 2 * Pi * i / (4 * (mark - 1)) + Pi / 4;
                    hs.Shard(new V3(Cos(a) * w * 0.52f, 0.004f + Sin(a) * h * 0.52f, 0.160f), new V3(Cos(a) * 0.55f, Sin(a) * 0.55f, 1), 0.095f, 0.0125f, 4, 0.25f);
                }
            Part shock = New("Shock", head, new V3(0, 0.004f, 0.25f));
            shock.Scale = 0.001f; // Only shows during a punch
            shock.Add(Mat.Plasma).Ring(default, 0.92f, 0.03f, 0.05f, 20, 0.05f, 120);
            shock.Add(Mat.Plasma).Ring(default, 0.62f, 0.02f, 0.03f, 0, 0, 72);

            // ---- Armour flaps that open to dump heat
            foreach (float s in new[] { -1f, 1f })
            {
                Part flap = New(s < 0 ? "FlapL" : "FlapR", arm, new V3(s * 0.050f, 0.066f, -0.085f));
                flap.Add(Mat.GunBlack).Block(new V3(s * 0.010f, 0.010f, 0.045f), new V3(0.052f, 0.013f, 0.110f), 0.004f, 0.004f);
                flap.Add(Mat.GunGrey).Block(new V3(s * 0.010f, 0.019f, 0.045f), new V3(0.030f, 0.008f, 0.080f), 0.002f, 0.003f);
            }
            hot.Block(new V3(0, 0.070f, -0.040f), new V3(0.088f, 0.012f, 0.090f), 0.002f, 0.002f);
            return parts;
        }
    }

    public enum HammerMode { Idle, Equip, Punch, Launch, Reload, Discharge, Fidget, Charge, Smash }

    public static class SiegeHammerPose
    {
        public static float Duration(HammerMode m) => m == HammerMode.Idle || m == HammerMode.Charge ? 0 : m == HammerMode.Smash ? 1.25f : m == HammerMode.Equip ? 1f : m == HammerMode.Punch ? 0.85f : m == HammerMode.Launch ? 0.9f : m == HammerMode.Reload ? 1.5f : m == HammerMode.Discharge ? 3.2f : 1.7f;

        public static WeaponFrame Evaluate(HammerMode mode, float t, float life)
        {
            float Ease(float x) => WeaponFrame.Ease(x);
            float Hold(float a, float b, float c, float d) => WeaponFrame.Hold(t, a, b, c, d);
            // Idle: heavy, slow, with the ram creeping and the drum ticking round now and then
            var f = new WeaponFrame
            {
                Move = new V3(0.0012f * Sin(life * 0.7f), 0.0025f * Sin(life * 1.25f), 0),
                Turn = new V3(0.5f * Sin(life * 1.25f + 0.5f), 0.3f * Sin(life * 0.6f), 0.4f * Sin(life * 0.5f)),
                Glow = 0.35f + 0.08f * Sin(life * 1.7f)
            };
            float ram = 0.006f * Sin(life * 1.25f + 1f), flaps = 6 + 4 * Sin(life * 1.25f), flame = 0.001f, shock = 0.001f, eject = -1;
            float drum = ((float)Math.Floor(life / 3.5f) + Ease((life % 3.5f - 3.2f) / 0.3f)) * 45f;
            switch (mode)
            {
                case HammerMode.Equip:
                {
                    float k = Ease(t / 0.45f);
                    f.Move += new V3(0.10f, -0.40f, -0.2f) * (1 - k);
                    f.Turn += new V3(50, 0, 60) * (1 - k);
                    ram -= 0.10f * (1 - Ease((t - 0.5f) / 0.12f)); // Ram slams into place
                    drum += 360 * Ease((t - 0.35f) / 0.6f);
                    flaps += 45 * Hold(0.55f, 0.65f, 0.75f, 0.95f);
                    f.Glow += 0.8f * Hold(0.5f, 0.6f, 0.7f, 1f);
                    break;
                }
                case HammerMode.Punch:
                {
                    // Load the ram, throw the arm, then the ram fires a beat later
                    float load = Ease(t / 0.22f), swing = Ease((t - 0.22f) / 0.10f), fire = Ease((t - 0.29f) / 0.05f), back = Ease((t - 0.45f) / 0.38f);
                    f.Move += (new V3(0.05f, 0.02f, -0.17f) * (load - swing) + new V3(-0.13f, 0.05f, 0.16f) * swing) * (1 - back);
                    f.Move += new V3(Sin(t * 90), Sin(t * 77), 0) * (0.008f * Hold(0.29f, 0.32f, 0.36f, 0.5f));
                    f.Turn += (new V3(-7, 9, 14) * (load - swing) + new V3(4, -10, -16) * swing) * (1 - back);
                    ram += (-0.09f * (load - fire) + 0.15f * fire) * (1 - back);
                    shock = Hold(0.30f, 0.52f, 0.52f, 0.60f) * 0.55f + 0.001f;
                    eject = (t - 0.36f) / 0.45f;
                    drum += 45 * Ease((t - 0.5f) / 0.15f);
                    flaps += 40 * Hold(0.32f, 0.38f, 0.5f, 0.8f);
                    f.Glow += 2.6f * Hold(0.27f, 0.31f, 0.36f, 0.75f);
                    break;
                }
                case HammerMode.Charge:
                {
                    // Arm drawn back, pressure building, a kick for every shell that goes in. Lasts until you let go.
                    float load = Ease(t / 0.3f), build = Ease(t / 2.2f), beat = t % 0.55f;
                    float kick = t > 0.5f && t < 2.4f ? Math.Max(0, 1 - beat / 0.16f) : 0;
                    f.Move += new V3(0.05f, 0.02f, -0.15f) * load + new V3(0, 0, -0.03f) * kick;
                    f.Move += new V3(Sin(t * 83), Sin(t * 69 + 1), 0) * (0.007f * build);
                    f.Turn += new V3(-7, 9, 14) * load;
                    ram += -0.08f * load - 0.03f * build + 0.03f * kick;
                    drum += 45 * t + 260 * t * build;
                    flaps += 12 * load + 45 * build + 15 * kick;
                    flame = 0.001f + 0.35f * build * (1 + 0.3f * Sin(t * 100));
                    f.Glow += 2.4f * build + 1.2f * kick;
                    break;
                }
                case HammerMode.Smash:
                {
                    // Starts where the charge left off
                    float swing = Ease(t / 0.10f), fire = Ease((t - 0.08f) / 0.05f), back = Ease((t - 0.70f) / 0.5f), blast = Hold(0.06f, 0.10f, 0.30f, 0.60f);
                    f.Move += (new V3(0.05f, 0.02f, -0.15f) * (1 - swing) + new V3(-0.15f, 0.06f, 0.24f) * swing) * (1 - back);
                    f.Move += new V3(Sin(t * 90), Sin(t * 77), 0) * (0.016f * Hold(0.08f, 0.12f, 0.3f, 0.7f));
                    f.Turn += (new V3(-7, 9, 14) * (1 - swing) + new V3(5, -12, -20) * swing) * (1 - back);
                    ram += (-0.11f * (1 - fire) + 0.19f * fire) * (1 - back);
                    shock = 0.001f + 0.9f * Hold(0.10f, 0.50f, 0.50f, 0.60f);
                    flame = 0.001f + 1.1f * blast * (1 + 0.25f * Sin(t * 110));
                    eject = t > 0.15f && t < 1.15f ? ((t - 0.15f) * 3) % 1f : -1;
                    drum += 540 * Ease((t - 0.1f) / 0.8f);
                    flaps += 72 * Hold(0.08f, 0.14f, 0.7f, 1.1f);
                    f.Glow += 4f * blast;
                    break;
                }
                case HammerMode.Launch:
                {
                    // Tuck in, blow the shells out of the back
                    float tuck = Ease(t / 0.14f), blast = Hold(0.14f, 0.18f, 0.50f, 0.72f), back = Ease((t - 0.55f) / 0.35f);
                    f.Move += (new V3(-0.05f, 0.03f, -0.07f) * tuck + new V3(0, 0, 0.15f) * Ease((t - 0.14f) / 0.12f)) * (1 - back);
                    f.Move += new V3(Sin(t * 83), Sin(t * 71), 0) * (0.007f * blast);
                    f.Turn += new V3(-9, -5, -14) * (tuck * (1 - back));
                    flame = 0.001f + blast * (1f + 0.25f * Sin(t * 120));
                    eject = (t - 0.2f) / 0.5f;
                    drum += 90 * Ease((t - 0.45f) / 0.3f);
                    ram -= 0.05f * tuck * (1 - back);
                    f.Glow += 2.4f * blast;
                    break;
                }
                case HammerMode.Reload:
                {
                    // Tip the drum up, spin fresh shells in, rack the ram
                    float tip = Hold(0f, 0.3f, 1.1f, 1.45f);
                    f.Move += new V3(-0.09f, 0.10f, -0.02f) * tip;
                    f.Turn += new V3(-14, -12, 68) * tip;
                    drum += 720 * Ease((t - 0.35f) / 0.55f);
                    ram -= 0.10f * Hold(0.92f, 1.02f, 1.08f, 1.14f);
                    flaps += 35 * tip;
                    break;
                }
                case HammerMode.Discharge:
                {
                    // Everything opens, plasma builds, every shell fires, then one last slam
                    float brace = Ease(t / 0.35f), build = Ease((t - 0.2f) / 0.9f), burst = Hold(0.75f, 0.95f, 2.2f, 2.35f), slam = Ease((t - 2.42f) / 0.08f), back = Ease((t - 2.75f) / 0.45f);
                    float beat = Math.Max(0, Sin(t * 38)) * burst;
                    f.Move += (new V3(-0.11f, 0.06f, -0.09f * (1 - slam) + 0.22f * slam) * brace + new V3(Sin(t * 91), Sin(t * 73 + 1), 0) * (0.004f * build + 0.010f * burst)) * (1 - back);
                    f.Turn += new V3(-5, -8, -10) * (brace * (1 - back));
                    ram += (-0.05f * brace + 0.12f * beat + 0.19f * slam) * (1 - back);
                    flaps += 72 * brace * (1 - back);
                    drum += 1600 * Ease((t - 0.4f) / 2f);
                    flame = 0.001f + burst * (0.8f + 0.4f * Sin(t * 95));
                    shock = 0.001f + (((t * 6.05f) % 1f) * 0.34f * burst) + 0.75f * Hold(2.44f, 2.85f, 2.85f, 2.95f);
                    eject = burst > 0.3f ? (t * 6.05f) % 1f : -1;
                    f.Glow += (1.2f * build + 1.8f * burst + 2.5f * slam) * (1 - back);
                    break;
                }
                case HammerMode.Fidget:
                {
                    // Pump the ram twice and vent
                    float show = Hold(0f, 0.35f, 1.3f, 1.7f);
                    f.Move += new V3(-0.06f, 0.05f, 0) * show;
                    f.Turn += new V3(-10, -18, 24) * show;
                    ram += 0.06f * (Hold(0.4f, 0.47f, 0.55f, 0.65f) + Hold(0.72f, 0.79f, 0.87f, 0.97f));
                    flaps += 60 * Hold(0.98f, 1.05f, 1.2f, 1.5f);
                    drum += 180 * Ease((t - 0.5f) / 0.7f);
                    f.Glow += 0.9f * Hold(0.98f, 1.05f, 1.2f, 1.5f);
                    break;
                }
            }
            // Written for the right side, mirrored for the left hand
            f.Move *= new V3(-1, 1, 1);
            f.Turn *= new V3(1, -1, -1);
            f.Parts["Head"] = new PartPose(new V3(0, 0, ram), default);
            f.Parts["Drum"] = new PartPose(default, new V3(0, 0, drum));
            f.Parts["FlapL"] = new PartPose(default, new V3(0, 0, flaps));
            f.Parts["FlapR"] = new PartPose(default, new V3(0, 0, -flaps));
            f.Parts["Shock"] = new PartPose(default, new V3(0, 0, t * 90), shock);
            for (int i = 0; i < 8; i++) f.Parts["Flame" + i] = new PartPose(default, new V3(0, 0, life * 700 + i * 50), flame * (0.85f + 0.15f * Sin(life * 60 + i * 2)));
            f.Parts["Shell"] = eject > 0 && eject < 1
                ? new PartPose(new V3(0.10f + 0.50f * eject, 0.25f * eject - 0.65f * eject * eject, -0.12f * eject), new V3(eject * 900, eject * 340, 0))
                : new PartPose(default, default, 0.001f);
            return f;
        }
    }
}
