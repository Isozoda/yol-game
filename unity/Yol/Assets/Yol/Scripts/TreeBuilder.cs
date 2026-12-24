using UnityEngine;
using Yol.Core;

namespace Yol.Game
{
    // Low-poly poplars and fruit trees, merged into one mesh per map tile.
    // Their positions come from satellite greenness (see MapBuilder/Trees.cs) — not surveyed trees.
    public static class TreeBuilder
    {
        const int Tiles = 16;

        public static void Build(World world, Transform parent)
        {
            float[] t = world.Map.trees;
            var root = new GameObject("Trees");
            root.transform.SetParent(parent, false);
            if (t.Length < 4) return;
            var near = new MeshBuilder[Tiles * Tiles];
            var far = new MeshBuilder[Tiles * Tiles];
            float half = world.Heights.Half;
            for (int i = 0; i + 3 < t.Length; i += 4)
            {
                float x = t[i], z = t[i + 1];
                int tx = Mathf.Clamp((int)((x + half) / (2 * half) * Tiles), 0, Tiles - 1), tz = Mathf.Clamp((int)((z + half) / (2 * half) * Tiles), 0, Tiles - 1);
                int k = tz * Tiles + tx;
                if (near[k] == null) { near[k] = new MeshBuilder(); far[k] = new MeshBuilder(); }
                Vector3 b = YolSpace.ToUnity(x, z, world.Heights.Sample(x, z) - 0.25f);
                uint h = Rng.Hash((int)(x * 10), (int)(z * 10), 77);
                float turn = (h & 0xFF) / 255f * Mathf.PI * 2f;
                int shade = (int)((h >> 8) & 3);
                bool poplar = t[i + 2] < 0.5f;
                float tall = t[i + 3];
                if (ByParking(world, x, z)) tall = Mathf.Min(tall, 1.3f);      // drawn low so the car stays visible; the trunk is still there
                if (poplar) { Poplar(far[k], b, tall, turn, shade); LushPoplar(near[k], b, tall, turn, shade, h); }
                else { FruitTree(far[k], b, tall, turn, shade); LushFruitTree(near[k], b, tall, turn, shade, h); }
            }
            Material mat = Mats.Palette();
            var lod = root.AddComponent<TreeLod>();
            for (int i = 0; i < near.Length; i++)
            {
                if (near[i] == null) continue;
                GameObject n = near[i].ToObject("trees_near_" + i, mat, root.transform, true);
                GameObject f = far[i].ToObject("trees_far_" + i, mat, root.transform, false);
                lod.Add(n, f);
            }
        }

        static bool ByParking(World world, float x, float z)
        {
            var p = new System.Numerics.Vector2(x, z);
            foreach (ParkingLevel l in world.Levels)
            {
                if (l.Location != 1 || System.Numerics.Vector2.DistanceSquared(p, l.Center) > 60f * 60f) continue;
                foreach (var q in l.Path) if (System.Numerics.Vector2.DistanceSquared(p, q) < 14f * 14f) return true;
            }
            return false;
        }

        static void LushPoplar(MeshBuilder mb, Vector3 b, float height, float turn, int shade, uint seed)
        {
            Quaternion rot = Quaternion.Euler(0, turn * Mathf.Rad2Deg, 0);
            Vector2 trunk = ProcTextures.PaletteUv(shade & 1);
            float r = height * 0.1f;
            mb.Tube(b, rot, 0.17f, 0.08f, height * 0.5f, 6, trunk, false);
            for (int k = 0; k < 5; k++)
            {
                float f = k / 4f, width = r * (k == 4 ? 0.55f : k == 0 ? 0.8f : 1.05f - f * 0.25f);
                Vector3 off = rot * new Vector3(Mathf.Sin(k * 2.4f), 0, Mathf.Cos(k * 2.4f)) * (width * 0.18f);
                mb.Blob(b + off + Vector3.up * (height * (0.30f + f * 0.60f)), new Vector3(width, height * 0.18f, width), 7, 4, ProcTextures.PaletteUv(4 + ((shade + (k & 1)) & 3)), seed + (uint)k * 31u, 0.16f);
            }
        }

        static void LushFruitTree(MeshBuilder mb, Vector3 b, float height, float turn, int shade, uint seed)
        {
            Quaternion rot = Quaternion.Euler(0, turn * Mathf.Rad2Deg, 0);
            Vector2 trunk = ProcTextures.PaletteUv(shade & 1);
            float trunkH = height * 0.40f, r = height * 0.40f;
            mb.Tube(b, rot, 0.19f, 0.12f, trunkH + 0.25f, 6, trunk, false);
            Vector3 fork = b + Vector3.up * trunkH, crown = b + Vector3.up * (trunkH + r * 0.62f);
            for (int k = 0; k < 3; k++)
            {
                Quaternion q = rot * Quaternion.Euler(0, k * 120f, 0);
                Vector3 off = q * new Vector3(r * 0.52f, (k - 1) * r * 0.12f, 0);
                mb.Tube(fork, q * Quaternion.Euler(0, 0, -38f), 0.09f, 0.04f, r * 0.9f, 4, trunk, false);
                mb.Blob(crown + off, new Vector3(r * 0.68f, r * 0.54f, r * 0.68f), 7, 4, ProcTextures.PaletteUv(8 + ((shade + k) & 3)), seed + (uint)k * 53u);
            }
            mb.Blob(crown + Vector3.up * (r * 0.35f), new Vector3(r * 0.66f, r * 0.55f, r * 0.66f), 7, 4, ProcTextures.PaletteUv(8 + ((shade + 1) & 3)), seed + 211u);
        }

        static void Poplar(MeshBuilder mb, Vector3 b, float height, float turn, int shade)
        {
            Quaternion rot = Quaternion.Euler(0, turn * Mathf.Rad2Deg, 0);
            Vector2 trunk = ProcTextures.PaletteUv(shade & 1), leaf = ProcTextures.PaletteUv(4 + shade);
            float r = height * 0.085f;
            mb.Tube(b, rot, 0.16f, 0.11f, height * 0.22f + 0.25f, 5, trunk, false);
            Vector3 c = b + Vector3.up * (height * 0.18f);
            mb.Tube(c, rot, r * 0.55f, r, height * 0.22f, 6, leaf, false);
            mb.Tube(c + Vector3.up * (height * 0.22f), rot, r, r * 0.8f, height * 0.30f, 6, leaf, false);
            mb.Tube(c + Vector3.up * (height * 0.52f), rot, r * 0.8f, 0.03f, height * 0.30f, 6, leaf, false);
        }

        static void FruitTree(MeshBuilder mb, Vector3 b, float height, float turn, int shade)
        {
            Quaternion rot = Quaternion.Euler(0, turn * Mathf.Rad2Deg, 0);
            Vector2 trunk = ProcTextures.PaletteUv(shade & 1), leaf = ProcTextures.PaletteUv(8 + shade);
            float trunkH = height * 0.42f, r = height * 0.42f;
            mb.Tube(b, rot, 0.15f, 0.10f, trunkH + 0.25f, 5, trunk, false);
            mb.Ellipsoid(b + Vector3.up * (trunkH + r * 0.62f), new Vector3(r, r * 0.74f, r * 0.94f), 7, 4, leaf);
        }
    }
}
