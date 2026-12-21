using System;
using System.Collections.Generic;
using UnityEngine;
using VoidMelee.Model;

namespace VoidMelee
{
    /// <summary>Draws item icons from the models themselves, so they always match what you hold.</summary>
    internal static class Icons
    {
        private const int Size = 160;

        internal static Sprite Draw(List<Part> parts)
        {
            // Seen from the side and slightly above, running from bottom left to top right
            Quaternion view = Quaternion.Euler(0f, 0f, 42f) * Quaternion.Euler(-38f, -90f, 0f) * Quaternion.Euler(0f, 0f, 35f);
            var points = new List<Vector3>();
            var colors = new List<Color>();
            Vector3 light = new Vector3(-0.45f, 0.75f, -0.5f).normalized;
            foreach (Part part in parts)
            {
                // Flames and shockwaves only show during attacks
                if (part.Name == "Shock" || part.Name == "Shell" || part.Name.StartsWith("Flame") || part.Name.StartsWith("Arc")) continue;
                Vector3 at = Vector3.zero;
                for (Part p = part; p != null; p = p.Parent) at += Look.U(p.Position);
                foreach (Geo geo in part.Geometry)
                    for (int i = 0; i + 2 < geo.Tris.Count; i += 3)
                    {
                        Vector3 a = view * (at + Look.U(geo.Tris[i])), b = view * (at + Look.U(geo.Tris[i + 1])), c = view * (at + Look.U(geo.Tris[i + 2]));
                        Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                        if (normal.z > 0f) continue; // Faces away
                        points.Add(a); points.Add(b); points.Add(c);
                        colors.Add(Shade(geo.Material, Mathf.Clamp01(Vector3.Dot(normal, light)), Mathf.Clamp01(-normal.z)));
                    }
            }
            var pixels = new Color[Size * Size];
            if (points.Count > 0) Fill(points, colors, pixels);
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true);
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f));
        }

        private static void Fill(List<Vector3> points, List<Color> colors, Color[] pixels)
        {
            Vector3 low = points[0], high = points[0];
            foreach (Vector3 p in points) { low = Vector3.Min(low, p); high = Vector3.Max(high, p); }
            float scale = Size * 0.9f / Mathf.Max(0.001f, Mathf.Max(high.x - low.x, high.y - low.y));
            Vector3 middle = (low + high) * 0.5f;
            var depth = new float[Size * Size];
            for (int i = 0; i < depth.Length; i++) depth[i] = float.MaxValue;
            for (int t = 0; t < colors.Count; t++)
            {
                Vector3 a = (points[t * 3] - middle) * scale, b = (points[t * 3 + 1] - middle) * scale, c = (points[t * 3 + 2] - middle) * scale;
                float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                if (Mathf.Abs(area) < 1e-6f) continue;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) + Size / 2f)), x1 = Mathf.Min(Size - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + Size / 2f));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)) + Size / 2f)), y1 = Mathf.Min(Size - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y)) + Size / 2f));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = x + 0.5f - Size / 2f, py = y + 0.5f - Size / 2f;
                        float u = ((b.x - px) * (c.y - py) - (b.y - py) * (c.x - px)) / area;
                        float v = ((c.x - px) * (a.y - py) - (c.y - py) * (a.x - px)) / area;
                        float w = 1f - u - v;
                        if (u < 0f || v < 0f || w < 0f) continue;
                        float z = u * a.z + v * b.z + w * c.z;
                        int at = y * Size + x;
                        if (z >= depth[at]) continue;
                        depth[at] = z;
                        pixels[at] = colors[t];
                    }
            }
        }

        private static Color Shade(Mat kind, float light, float facing)
        {
            Color c;
            switch (kind)
            {
                case Mat.VoidGlow: return new Color(0.10f, 0.42f, 1f);
                case Mat.RedLightning: return new Color(1f, 0.20f, 0.15f);
                case Mat.Plasma: return new Color(0.88f, 0.95f, 1f);
                case Mat.Crimson: c = new Color(0.62f, 0.07f, 0.09f); break;
                case Mat.Gold: c = new Color(0.95f, 0.68f, 0.28f); break;
                case Mat.Silver: c = new Color(0.84f, 0.86f, 0.90f); break;
                case Mat.BareSteel: c = new Color(0.66f, 0.67f, 0.70f); break;
                case Mat.ClawMetal: c = new Color(0.60f, 0.67f, 0.78f); break;
                case Mat.GunGrey: c = new Color(0.36f, 0.36f, 0.39f); break;
                case Mat.Trim: c = new Color(0.25f, 0.32f, 0.48f); break;
                default: c = new Color(0.16f, 0.17f, 0.21f); break;
            }
            float shine = Mathf.Pow(light, 14f) * 0.45f;
            Color lit = c * (0.30f + 0.75f * light + 0.15f * facing) + new Color(shine, shine, shine);
            lit.a = 1f;
            return lit;
        }
    }
}
