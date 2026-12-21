using System;
using static VoidMelee.Model.Geo;

namespace VoidMelee.Model
{
    public enum ClawMode { Idle, Slash, Warp, Tear, Banish, Equip, SlashBack, Release, Kill, BanishFire, Fidget }

    /// <summary>Every Voidclaw animation, as angles and offsets over time.</summary>
    public struct ClawFrame
    {
        public V3 HandMove, HandTurn;            // whole weapon
        public V3 WristTurn;
        public float[] Curl;                     // 5 fingers, 0 open to 1 fist
        public float Spread, CoreScale, OrbitSpeed, Glow;

        public static ClawFrame Evaluate(ClawMode mode, float t, float life)
        {
            // Idle: slow breathing, a ripple through the fingers, and a twitch every few seconds
            var f = new ClawFrame { Curl = new float[5], Spread = 0.35f, OrbitSpeed = 55f, Glow = 1f + 0.22f * Sin(life * 2.1f) };
            f.HandMove = new V3(0.0015f * Sin(life * 0.9f), 0.003f * Sin(life * 1.55f), 0.0015f * Sin(life * 1.1f));
            f.HandTurn = new V3(0.6f * Sin(life * 1.55f + 0.7f), 0.5f * Sin(life * 0.8f), 0.8f * Sin(life * 0.65f));
            f.WristTurn = new V3(1.2f * Sin(life * 1.2f), 0, 1.2f * Sin(life * 0.7f));
            f.CoreScale = 1f + 0.10f * Sin(life * 2.1f);
            float twitch = Math.Max(0f, Sin(life * 0.62f) - 0.93f) / 0.07f;
            for (int i = 0; i < 5; i++) f.Curl[i] = 0.30f + 0.06f * Sin(life * 1.7f - i * 0.75f) + 0.05f * twitch * Sin(life * 26 + i);

            switch (mode)
            {
                case ClawMode.Equip:
                {
                    float k = Ease(t / 0.75f);
                    f.HandMove += new V3(0.06f, -0.34f, -0.18f) * (1 - k);
                    f.HandTurn += new V3(48, 0, -70) * (1 - k);
                    for (int i = 0; i < 5; i++) f.Curl[i] = Mix(1f, f.Curl[i], Ease((t - 0.25f - i * 0.07f) / 0.35f));
                    f.Glow += 2.5f * (1 - k);
                    break;
                }
                case ClawMode.Slash:
                {
                    float wind = Ease(t / 0.13f), cut = Ease((t - 0.13f) / 0.13f), back = Ease((t - 0.32f) / 0.28f);
                    f.HandMove += (new V3(0.15f, 0.13f, -0.09f) * (wind - cut) + new V3(-0.27f, -0.12f, 0.13f) * cut) * (1 - back);
                    f.HandTurn += (new V3(-30, 30, -48) * (wind - cut) + new V3(20, -20, 34) * cut) * (1 - back);
                    for (int i = 0; i < 5; i++) f.Curl[i] = Mix(Mix(0.02f, 0.48f, cut), f.Curl[i], back);
                    f.Spread = Mix(1f, f.Spread, back);
                    f.Glow += 1.8f * (1 - back);
                    break;
                }
                case ClawMode.SlashBack:
                {
                    // Backhand that answers the first slash
                    float wind = Ease(t / 0.12f), cut = Ease((t - 0.12f) / 0.13f), back = Ease((t - 0.31f) / 0.29f);
                    f.HandMove += (new V3(-0.24f, -0.05f, 0.02f) * (wind - cut) + new V3(0.07f, 0.11f, 0.16f) * cut) * (1 - back);
                    f.HandTurn += (new V3(12, -26, 62) * (wind - cut) + new V3(-24, 14, -58) * cut) * (1 - back);
                    for (int i = 0; i < 5; i++) f.Curl[i] = Mix(Mix(0.42f, 0.05f, cut), f.Curl[i], back);
                    f.Spread = Mix(1.1f, f.Spread, back);
                    f.Glow += 1.8f * (1 - back);
                    break;
                }
                case ClawMode.Release:
                {
                    // Fingers peel off one by one, then the arm recoils
                    float pull = Ease((t - 0.10f) / 0.14f), back = Ease((t - 0.30f) / 0.30f);
                    f.HandMove += new V3(0.03f, 0.06f, 0.12f - 0.27f * pull) * (1 - back);
                    f.HandTurn += new V3(-26 * pull, 6, -16 * pull) * (1 - back);
                    for (int i = 0; i < 5; i++) f.Curl[i] = Mix(Mix(0.7f, 0f, Ease((t - i * 0.035f) / 0.10f)), f.Curl[i], back);
                    f.Spread = Mix(1.2f, f.Spread, back);
                    f.OrbitSpeed = Mix(420f, 55f, back);
                    break;
                }
                case ClawMode.Kill:
                {
                    // Rip the heart out, hold it up, crush it
                    float rip = Ease(t / 0.16f), crush = Ease((t - 0.42f) / 0.10f), back = Ease((t - 0.75f) / 0.35f);
                    f.HandMove += new V3(-0.09f, 0.10f * rip, 0.16f - 0.20f * rip) * (1 - back) + new V3(Sin(t * 61), Sin(t * 57), 0) * (0.006f * crush * (1 - back));
                    f.HandTurn += new V3(-34 * rip, -8, 118 * rip) * (1 - back);
                    for (int i = 0; i < 5; i++) f.Curl[i] = Mix(Mix(0.42f, 1f, crush), f.Curl[i], Ease((t - 0.75f - i * 0.03f) / 0.25f));
                    f.Spread = Mix(1.1f, f.Spread, back);
                    f.CoreScale += 0.4f * crush * (1 - back);
                    f.OrbitSpeed = Mix(1100f, 55f, back);
                    f.Glow += (1.2f + 2.6f * crush) * (1 - back);
                    break;
                }
                case ClawMode.BanishFire:
                {
                    // Clench, then throw the palm open towards the beam and get knocked back
                    float clench = Ease(t / 0.14f), fire = Ease((t - 0.16f) / 0.07f), kick = Ease((t - 0.26f) / 0.16f), back = Ease((t - 0.75f) / 0.45f);
                    f.HandMove += new V3(-0.09f, 0.07f, 0.12f - 0.16f * clench + 0.32f * fire - 0.24f * kick) * (1 - back);
                    f.HandTurn += new V3(-38 + 10 * fire - 20 * kick, -14, 96 - 60 * fire) * (1 - back);
                    for (int i = 0; i < 5; i++) f.Curl[i] = Mix(clench * (1 - fire), f.Curl[i], back);
                    f.Spread = Mix(1.5f, f.Spread, back);
                    f.CoreScale += 0.6f * (1 - back);
                    f.OrbitSpeed = Mix(1500f, 55f, back);
                    f.Glow += (2.2f + 2.8f * fire) * (1 - back);
                    break;
                }
                case ClawMode.Fidget:
                {
                    // Turn the hand over, roll the claws, flick them clean
                    float turn = Ease(t / 0.45f) - Ease((t - 2.0f) / 0.45f), flick = Ease((t - 1.62f) / 0.10f) - Ease((t - 1.80f) / 0.25f);
                    f.HandMove += new V3(-0.05f, 0.045f, -0.02f) * turn;
                    f.HandTurn += new V3(-20, -10, 128) * turn;
                    for (int i = 0; i < 5; i++)
                        f.Curl[i] = Mix(Mix(f.Curl[i], 0.42f + 0.42f * Sin(t * 7.5f - i * 0.95f), turn), 0f, flick);
                    f.Spread = Mix(f.Spread, 0.8f, turn);
                    f.Glow += 0.7f * turn + 2.5f * flick;
                    break;
                }
                case ClawMode.Warp:
                {
                    // Reach out, crush the air, and get dragged through
                    float reach = Ease(t / 0.16f), grab = Ease((t - 0.18f) / 0.09f), back = Ease((t - 0.42f) / 0.3f);
                    f.HandMove += new V3(-0.10f, 0.05f, 0.26f) * (reach - 0.4f * grab) * (1 - back);
                    f.HandTurn += new V3(-14, -9, 72 * reach) * (1 - back);
                    for (int i = 0; i < 5; i++) f.Curl[i] = Mix(Mix(0f, 0.95f, grab), f.Curl[i], back);
                    f.Spread = Mix(1.3f, f.Spread, back);
                    f.CoreScale += 0.35f * reach * (1 - back);
                    f.OrbitSpeed = Mix(900f, 55f, back);
                    f.Glow += 4f * reach * (1 - back);
                    break;
                }
                case ClawMode.Tear:
                {
                    // Buried in the hull, digging deeper and faster over time
                    float rate = 11f + 9f * Math.Min(1f, t / 12f), dig = Sin(t * rate), sway = Sin(t * rate * 0.5f);
                    f.HandMove += new V3(-0.05f + 0.035f * sway, -0.05f + 0.04f * dig, 0.10f + 0.055f * Cos(t * rate));
                    f.HandTurn += new V3(5 + 13 * dig, 6 * sway, 20 * sway);
                    for (int i = 0; i < 5; i++) f.Curl[i] = 0.52f + 0.26f * Sin(t * rate - i * 0.7f);
                    f.Spread = 0.9f;
                    f.CoreScale += 0.15f + 0.12f * Sin(t * 19f);
                    f.OrbitSpeed = 320f + 40f * Math.Min(12f, t);
                    f.Glow += 1.6f + 0.25f * Math.Min(12f, t) + 0.7f * Sin(t * 23f);
                    break;
                }
                case ClawMode.Banish:
                {
                    // Palm turned out, fingers pulling strings, shaking harder until release
                    float k = Ease(t / 0.35f), strain = Math.Min(1f, t / 10f);
                    f.HandMove += new V3(-0.09f, 0.07f, 0.12f) * k + new V3(Sin(t * 47), Sin(t * 53 + 1), Sin(t * 41 + 2)) * (0.002f + 0.006f * strain);
                    f.HandTurn += new V3(-38, -14, 96) * k;
                    for (int i = 0; i < 5; i++) f.Curl[i] = Mix(f.Curl[i], 0.16f + 0.20f * Sin(t * 5.2f + i * 1.3f) + 0.14f * strain, k);
                    f.Spread = Mix(f.Spread, 1.45f, k);
                    f.CoreScale += (0.2f + 0.4f * strain) * k + 0.08f * Sin(t * 13f);
                    f.OrbitSpeed = 260f + 1100f * strain;
                    f.Glow += (1.2f + 2.2f * strain) * k;
                    break;
                }
            }
            // The moves above are written for the right side. The weapon is on the left hand, so they are mirrored.
            // When the palm turns up, the roll stays: a left wrist only turns that far in this direction.
            bool palmUp = mode == ClawMode.Warp || mode == ClawMode.Kill || mode == ClawMode.Banish || mode == ClawMode.BanishFire || mode == ClawMode.Fidget;
            f.HandMove *= new V3(-1, 1, 1);
            f.HandTurn *= new V3(1, -1, palmUp ? 1 : -1);
            return f;
        }

        /// <summary>Turn of a finger joint, in degrees.</summary>
        public V3 Joint(int finger, int joint)
        {
            float c = Curl[finger];
            if (finger == 0)
                return joint == 0 ? new V3(14 + 24 * c, 44 + 10 * Spread - 34 * c, -34) : new V3(8 + 42 * c, 0, 0);
            float side = (2.4f - finger) * 7f * Spread;
            return joint == 0 ? new V3(-9 + 62 * c, side, 0) : new V3(joint == 1 ? 8 + 66 * c : 6 + 48 * c, 0, 0);
        }

        /// <summary>How long a one-shot animation lasts. Zero means that it loops.</summary>
        public static float Duration(ClawMode mode) =>
            mode == ClawMode.Slash || mode == ClawMode.SlashBack || mode == ClawMode.Release ? 0.60f : mode == ClawMode.Kill ? 1.10f : mode == ClawMode.BanishFire ? 1.20f : mode == ClawMode.Fidget ? 2.45f : mode == ClawMode.Warp ? 0.72f : mode == ClawMode.Equip ? 0.80f : 0f;

        private static float Ease(float t) { t = t < 0 ? 0 : t > 1 ? 1 : t; return t * t * (3 - 2 * t); }
        private static float Mix(float a, float b, float t) => a + (b - a) * t;
    }
}
