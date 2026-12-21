using RuntimeAssets;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using VoidMelee.Model;

namespace VoidMelee
{
    /// <summary>Turns model data into Unity meshes and materials.</summary>
    internal static class Look
    {
        private static readonly Dictionary<Mat, Material> materials = new Dictionary<Mat, Material>();
        internal static readonly Color VoidColor = new Color(0.015f, 0.17f, 1f);
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Metallic = Shader.PropertyToID("_Metallic"),
            Smoothness = Shader.PropertyToID("_Smoothness"), Emissive = Shader.PropertyToID("_EmissiveColor");

        internal static Material Get(Mat kind)
        {
            if (materials.TryGetValue(kind, out Material found) && found != null) return found;
            Shader shader = Shader.Find("HDRP/Lit");
            Material m = shader != null ? new Material(shader) : new Material(RuntimeAssetTable.Instance.CosmeticDefaultMaterial);
            m.name = "VoidMelee " + kind;
            switch (kind)
            {
                case Mat.DarkArmor: Set(m, new Color(0.012f, 0.014f, 0.022f), 0.85f, 0.62f, Color.black); break;
                case Mat.ClawMetal: Set(m, new Color(0.50f, 0.57f, 0.68f), 1f, 0.84f, Color.black); break;
                case Mat.Trim: Set(m, new Color(0.10f, 0.15f, 0.26f), 1f, 0.72f, Color.black); break;
                case Mat.VoidFlesh: Set(m, new Color(0.003f, 0.006f, 0.018f), 0.1f, 0.8f, VoidColor * 0.02f * Plugin.Glow.Value); break;
                case Mat.Crimson: Set(m, new Color(0.38f, 0.012f, 0.02f), 0.75f, 0.8f, Color.black); break;
                case Mat.Gold: Set(m, new Color(0.95f, 0.62f, 0.20f), 1f, 0.82f, Color.black); break;
                case Mat.Silver: Set(m, new Color(0.80f, 0.81f, 0.84f), 1f, 0.90f, Color.black); break;
                case Mat.RedLightning: Set(m, new Color(1f, 0.03f, 0.02f), 0f, 0.5f, new Color(1f, 0.035f, 0.02f) * Plugin.Glow.Value); break;
                case Mat.GunBlack: Set(m, new Color(0.018f, 0.018f, 0.02f), 0.8f, 0.45f, Color.black); break;
                case Mat.GunGrey: Set(m, new Color(0.17f, 0.17f, 0.18f), 0.9f, 0.5f, Color.black); break;
                case Mat.BareSteel: Set(m, new Color(0.48f, 0.48f, 0.50f), 1f, 0.78f, Color.black); break;
                case Mat.LifeGlow: Set(m, new Color(0.30f, 1f, 0.55f), 0f, 0.5f, new Color(0.22f, 1f, 0.45f) * Plugin.Glow.Value); break;
                case Mat.Plasma: Set(m, Color.white, 0f, 0.5f, new Color(0.85f, 0.92f, 1f) * Plugin.Glow.Value); break;
                default: Set(m, VoidColor, 0f, 0.5f, VoidColor * Plugin.Glow.Value); break;
            }
            // Only remember it once the real shader was there.
            if (shader != null) materials[kind] = m;
            return m;
        }

        private static void Set(Material m, Color color, float metallic, float smooth, Color glow)
        {
            m.SetColor(BaseColor, color);
            m.color = color;
            m.SetFloat(Metallic, metallic);
            m.SetFloat(Smoothness, smooth);
            m.SetColor(Emissive, glow);
        }

        internal static void SetGlow(Renderer renderer, int slot, float strength, MaterialPropertyBlock block)
        {
            block.SetColor(Emissive, renderer.sharedMaterials[slot].GetColor(Emissive) * strength);
            renderer.SetPropertyBlock(block, slot);
        }

        internal static Vector3 U(V3 v) => new Vector3(v.x, v.y, v.z);

        internal static void AddMesh(GameObject target, List<Geo> pieces, Mesh cached = null)
        {
            Geo[] used = pieces.Where(g => g.Tris.Count > 0).ToArray();
            if (used.Length == 0) return;
            Mesh mesh = cached;
            if (mesh == null)
            {
                mesh = new Mesh { name = target.name, indexFormat = IndexFormat.UInt32, subMeshCount = used.Length };
                var points = new List<Vector3>();
                var normals = new List<Vector3>();
                var starts = new int[used.Length];
                for (int i = 0; i < used.Length; i++)
                {
                    starts[i] = points.Count;
                    points.AddRange(used[i].Tris.Select(U));
                    normals.AddRange(used[i].Normals().Select(U));
                }
                mesh.SetVertices(points);
                mesh.SetNormals(normals);
                for (int i = 0; i < used.Length; i++)
                    mesh.SetTriangles(Enumerable.Range(starts[i], used[i].Tris.Count).ToArray(), i);
                mesh.RecalculateBounds();
            }
            target.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = target.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = used.Select(g => Get(g.Material)).ToArray();
        }
    }
}
