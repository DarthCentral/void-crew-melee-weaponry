using System;
using System.Collections.Generic;

namespace VoidMelee.Model
{
    /// <summary>Where one moving part is, compared with where it rests.</summary>
    public struct PartPose
    {
        public V3 Move, Turn;
        public float Scale;
        public PartPose(V3 move, V3 turn, float scale = 1f) { Move = move; Turn = turn; Scale = scale; }
    }

    /// <summary>One moment of an animation: the whole weapon, its moving parts and how brightly it glows.</summary>
    public class WeaponFrame
    {
        public V3 Move, Turn;
        public float Glow = 1f;
        public readonly Dictionary<string, PartPose> Parts = new Dictionary<string, PartPose>();

        internal static float Ease(float t) { t = t < 0 ? 0 : t > 1 ? 1 : t; return t * t * (3 - 2 * t); }
        internal static float Mix(float a, float b, float t) => a + (b - a) * t;
        /// <summary>Rises from 0 to 1 between a and b, then falls back between c and d.</summary>
        internal static float Hold(float t, float a, float b, float c, float d) => Ease((t - a) / (b - a)) - Ease((t - c) / (d - c));
    }
}
