using System.Collections.Generic;
using static VoidMelee.Model.Geo;

namespace VoidMelee.Model
{
    /// <summary>Suit implants and relics.</summary>
    public static class TrinketModel
    {
        /// <summary>A sealed canister with a glowing window and a badge that tells the types apart.</summary>
        public static List<Part> Implant(int type)
        {
            var body = new Part { Name = "Implant" };
            Mat glow = type == 0 ? Mat.RedLightning : type == 1 ? Mat.VoidGlow : Mat.Plasma, badge = type == 3 ? Mat.Gold : Mat.Silver;
            body.Add(Mat.GunGrey).Block(default, new V3(0.13f, 0.13f, 0.20f), 0.030f, 0.012f);
            Geo black = body.Add(Mat.GunBlack), steel = body.Add(Mat.BareSteel), hot = body.Add(glow), trim = body.Add(badge);
            foreach (float s in new[] { -1f, 1f })
            {
                black.Block(new V3(0, 0, s * 0.105f), new V3(0.16f, 0.16f, 0.035f), 0.036f, 0.010f);
                steel.Ring(new V3(0, 0, s * 0.128f), 0.034f, 0.014f, 0.012f, 8, 0.004f);
                hot.Block(new V3(s * 0.066f, 0, 0), new V3(0.008f, 0.050f, 0.115f), 0.003f, 0.003f);
                for (int i = 0; i < type + 1; i++)
                    trim.Rod(new V3(-0.045f + 0.03f * i, s * 0.063f, 0.055f), new V3(-0.045f + 0.03f * i, s * 0.072f, 0.055f), 0.009f, 6);
                hot.Block(new V3(0, s * 0.066f, -0.02f), new V3(0.050f, 0.008f, 0.070f), 0.003f, 0.003f);
            }
            return new List<Part> { body };
        }

        /// <summary>A crystal held in a clawed cage.</summary>
        public static List<Part> Relic(int type)
        {
            var body = new Part { Name = "Relic" };
            Mat heart = type == 1 || type == 2 || type == 6 || type == 7 || type == 8 ? Mat.RedLightning : type == 3 || type == 9 || type == 10 ? Mat.Plasma : Mat.VoidGlow;
            Mat cage = type == 2 || type == 7 || type == 10 ? Mat.Gold : type == 3 || type == 9 ? Mat.GunGrey : type == 1 || type == 6 ? Mat.Crimson : type == 8 ? Mat.BareSteel : type == 5 ? Mat.Silver : Mat.ClawMetal;
            if (type == 4) body.Add(Mat.VoidFlesh).Sphere(default, 0.062f, 18, 26, 0.12f);
            else if (type >= 9) body.Add(heart).Sphere(default, 0.034f, 14, 20, 0.10f);
            else if (type >= 5)
            {
                body.Add(heart).Shard(new V3(0, 0, -0.095f), new V3(0, 0, 1), 0.19f, 0.030f, type - 1, 0.45f);
                body.Add(heart).Shard(new V3(-0.055f, 0, 0), new V3(1, 0, 0), 0.11f, 0.022f, type - 1, 0.50f);
            }
            else body.Add(heart).Shard(new V3(0, 0, -0.10f), new V3(0, 0, 1), 0.20f, 0.045f, 5 + type, 0.45f);
            Geo claws = body.Add(cage), dark = body.Add(Mat.DarkArmor), light = body.Add(heart);
            int count = type > 4 ? type - 2 : 4 + type;
            for (int i = 0; i < count; i++)
            {
                float a = 2 * Pi * i / count;
                claws.Tube(t => { float r = 0.030f + 0.055f * Sin(t * Pi * 0.86f), b = a + t * 0.9f; return new V3(Cos(b) * r, Sin(b) * r, -0.135f + 0.27f * t); }, (t, b) => 0.0095f * (1 - 0.85f * t), 30, 8);
            }
            dark.Ring(new V3(0, 0, -0.128f), 0.030f, 0.030f, 0.022f, count, 0.008f, count * 12);
            light.Ring(new V3(0, 0, -0.108f), 0.036f, 0.006f, 0.010f, 0, 0, 40);
            if (type >= 9) dark.Ring(default, 0.058f, 0.010f, 0.014f, 9, 0.006f, 108);
            if (type == 10) light.Ring(new V3(0, 0, 0.045f), 0.050f, 0.005f, 0.007f, 0, 0, 40);
            if (type == 4) light.Ring(default, 0.098f, 0.006f, 0.008f, 14, 0.006f, 112);
            return new List<Part> { body };
        }
    }
}
